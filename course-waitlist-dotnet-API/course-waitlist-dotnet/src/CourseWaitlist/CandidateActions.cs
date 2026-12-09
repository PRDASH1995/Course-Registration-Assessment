namespace CourseWaitlist;

public interface ICandidateEnrollmentService
{
    CandidateActionResult Enroll(string? candidateName, string? courseName, CertificationStatus? cs101Status);
}

public interface ICandidateDropService
{
    CandidateActionResult Drop(string? candidateName, string? courseId);
}

public interface ICandidateStatusService
{
    CandidateActionResult UpdateCs101Status(string? candidateName, CertificationStatus status);
}

public interface ICandidateSnapshotService
{
    CandidateSnapshot Snapshot();
}

public sealed class CandidateEnrollmentService : ICandidateEnrollmentService
{
    private readonly CourseWaitlistOptions _options;
    private readonly CourseOffering _offering;
    private readonly ICandidateRegistry _registry;

    public CandidateEnrollmentService(
        CourseWaitlistOptions options,
        CourseOffering offering,
        ICandidateRegistry registry)
    {
        _options = options;
        _offering = offering;
        _registry = registry;
    }

    public CandidateActionResult Enroll(string? candidateName, string? courseName, CertificationStatus? cs101Status)
    {
        if (!TryNormalize(candidateName, courseName, out var name, out var course))
            return CandidateResults.InvalidRequest(name, course);
        if (cs101Status is null || !Enum.IsDefined(cs101Status.Value))
            return CandidateResults.InvalidCertificationStatus(name, course);
        if (!IsPrimaryCourse(course))
            return CandidateResults.CourseNotOffered(name, course, _options.CourseName);

        if (_registry.TryGet(name, out var candidate) && candidate is not null)
            return EnrollExistingCandidate(candidate, course, cs101Status.Value);

        return EnrollNewCandidate(name, course, cs101Status.Value);
    }

    private CandidateActionResult EnrollExistingCandidate(Candidate candidate, string course, CertificationStatus status)
    {
        OfferingSnapshot previousSnapshot = _offering.Snapshot();
        if (previousSnapshot.Enrolled.Contains(candidate.Name, StringComparer.OrdinalIgnoreCase))
            return CandidateResults.AlreadyRegistered(candidate.Name, course);

        bool wasWaitlisted = previousSnapshot.Waitlist.Contains(candidate.Name, StringComparer.Ordinal);

        candidate.UpdateCs101Status(status);
        _offering.ReevaluateEligibility(candidate.Name);

        if (candidate.HasCourse(course))
            return ExistingEnrollmentResult(candidate, course, wasWaitlisted);

        var result = _offering.Enroll(candidate.Name);
        if (result.Status is EnrollmentStatus.Enrolled or EnrollmentStatus.Waitlisted)
            candidate.AddCourse(course);

        return CandidateResults.FromEnrollment(result, candidate.Name, course);
    }

    private CandidateActionResult ExistingEnrollmentResult(
        Candidate candidate,
        string course,
        bool wasWaitlisted)
    {
        OfferingSnapshot snapshot = _offering.Snapshot();
        if (snapshot.Enrolled.Contains(candidate.Name, StringComparer.Ordinal))
        {
            return wasWaitlisted
                ? new(CandidateActionStatus.Registered, candidate.Name, course,
                    "Candidate became eligible and was promoted from the waitlist.")
                : CandidateResults.AlreadyRegistered(candidate.Name, course);
        }

        int waitlistPosition = FindWaitlistPosition(snapshot.Waitlist, candidate.Name);
        if (waitlistPosition >= 0)
        {
            return new(CandidateActionStatus.Waitlisted, candidate.Name, course,
                candidate.Cs101Status == CertificationStatus.Completed
                    ? "Candidate is on the waitlist and will be promoted when a seat is available."
                    : "CS101 certification is not completed; candidate remains on the waitlist until eligible.",
                WaitlistPosition: waitlistPosition + 1);
        }

        return CandidateResults.AlreadyRegistered(candidate.Name, course);
    }

    private static int FindWaitlistPosition(IReadOnlyList<string> waitlist, string candidateName)
    {
        for (int index = 0; index < waitlist.Count; index++)
        {
            if (string.Equals(waitlist[index], candidateName, StringComparison.Ordinal))
                return index;
        }

        return -1;
    }

    private CandidateActionResult EnrollNewCandidate(string name, string course, CertificationStatus status)
    {
        var candidate = _registry.GetOrCreate(name, status);
        var result = _offering.Enroll(name);
        if (result.Status is EnrollmentStatus.Enrolled or EnrollmentStatus.Waitlisted)
            candidate.AddCourse(course);

        return CandidateResults.FromEnrollment(result, name, course);
    }

    private bool IsPrimaryCourse(string course) =>
        string.Equals(course, _options.CourseName, StringComparison.OrdinalIgnoreCase);

    private static bool TryNormalize(string? name, string? course, out string nameValue, out string courseValue)
    {
        nameValue = name?.Trim() ?? string.Empty;
        courseValue = course?.Trim() ?? string.Empty;
        return nameValue.Length > 0 && courseValue.Length > 0;
    }
}
