namespace CourseWaitlist;

public sealed class CandidateDropService : ICandidateDropService
{
    private readonly CourseOffering _offering;
    private readonly ICandidateRegistry _registry;

    public CandidateDropService(CourseOffering offering, ICandidateRegistry registry)
    {
        _offering = offering;
        _registry = registry;
    }

    public CandidateActionResult Drop(string? candidateName, string? courseId)
    {
        if (!TryNormalize(candidateName, courseId, out var name, out var course))
            return CandidateResults.InvalidRequest(name, course);

        if (!_registry.TryGet(name, out var candidate) || candidate is null || !candidate.HasCourse(course))
            return CandidateResults.NotRegistered(name, course);

        var result = _offering.Drop(name);
        if (result.Status is EnrollmentStatus.Dropped or EnrollmentStatus.WithdrawnFromWaitlist)
            candidate.RemoveCourse(course);

        return result.Status switch
        {
            EnrollmentStatus.Dropped => new(CandidateActionStatus.Dropped, name, course,
                "Candidate dropped successfully.", result.PromotedLearnerId),
            EnrollmentStatus.WithdrawnFromWaitlist => new(CandidateActionStatus.WithdrawnFromWaitlist, name, course,
                "Candidate left the waitlist."),
            EnrollmentStatus.InvalidRequest => CandidateResults.InvalidRequest(name, course),
            _ => CandidateResults.NotRegistered(name, course)
        };
    }

    private static bool TryNormalize(string? name, string? course, out string nameValue, out string courseValue)
    {
        nameValue = name?.Trim() ?? string.Empty;
        courseValue = course?.Trim() ?? string.Empty;
        return nameValue.Length > 0 && courseValue.Length > 0;
    }
}

public sealed class CandidateStatusService : ICandidateStatusService
{
    private readonly CourseWaitlistOptions _options;
    private readonly CourseOffering _offering;
    private readonly ICandidateRegistry _registry;

    public CandidateStatusService(CourseWaitlistOptions options, CourseOffering offering, ICandidateRegistry registry)
    {
        _options = options;
        _offering = offering;
        _registry = registry;
    }

    public CandidateActionResult UpdateCs101Status(string? candidateName, CertificationStatus status)
    {
        if (string.IsNullOrWhiteSpace(candidateName))
            return CandidateResults.InvalidRequest(candidateName, _options.CourseName);
        if (!Enum.IsDefined(status))
            return CandidateResults.InvalidCertificationStatus(candidateName.Trim(), _options.CourseName);

        var name = candidateName.Trim();
        OfferingSnapshot offeringSnapshot = _offering.Snapshot();
        if (offeringSnapshot.Enrolled.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            return new(CandidateActionStatus.AlreadyRegisteredForCourse, name, _options.CourseName,
                $"CS101 status for '{name}' cannot be changed because the candidate is already enrolled.");
        }

        if (!offeringSnapshot.Waitlist.Contains(name, StringComparer.OrdinalIgnoreCase))
            return CandidateResults.NotRegistered(name, _options.CourseName);

        if (!_registry.TryGet(name, out Candidate? candidate) || candidate is null)
            throw new InvalidDataException($"Waitlisted candidate '{name}' has no candidate record.");

        candidate.UpdateCs101Status(status);
        _offering.ReevaluateEligibility(name);

        return new(CandidateActionStatus.StatusUpdated, name, _options.CourseName,
            $"CS101 status for '{name}' is now '{status}'.");
    }
}

public sealed class CandidateSnapshotService : ICandidateSnapshotService
{
    private readonly CourseOffering _offering;
    private readonly ICandidateRegistry _registry;

    public CandidateSnapshotService(CourseOffering offering, ICandidateRegistry registry)
    {
        _offering = offering;
        _registry = registry;
    }

    public CandidateSnapshot Snapshot() => new(_registry.Snapshot(), _offering.Snapshot());
}

