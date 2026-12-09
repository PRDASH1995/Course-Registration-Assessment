namespace CourseWaitlist;

public static class CandidateResults
{
    public static CandidateActionResult InvalidRequest(string? name, string? course) =>
        new(CandidateActionStatus.InvalidRequest, name?.Trim(), course?.Trim(),
            "Candidate name and course name must be non-empty.");

    public static CandidateActionResult InvalidCertificationStatus(string? name, string? course) =>
        new(CandidateActionStatus.InvalidRequest, name, course,
            "CS101 certification status must be Completed, InProgress, or NotStarted.");

    public static CandidateActionResult AlreadyRegistered(string name, string course) =>
        new(CandidateActionStatus.AlreadyRegisteredForCourse, name, course,
            $"Candidate '{name}' is already registered for course '{course}'.");

    public static CandidateActionResult CourseNotOffered(string name, string course, string configuredCourse) =>
        new(CandidateActionStatus.InvalidRequest, name, course,
            $"Course '{course}' is not offered. The available course is '{configuredCourse}'.");

    public static CandidateActionResult NotEligible(string name, string course) =>
        new(CandidateActionStatus.NotEligible, name, course,
            $"Candidate '{name}' is ineligible; CS101 certification must be Completed.");

    public static CandidateActionResult NotRegistered(string name, string course) =>
        new(CandidateActionStatus.NotRegistered, name, course,
            $"Candidate '{name}' is not registered for course '{course}'.");

    public static CandidateActionResult FromEnrollment(EnrollmentResult result, string name, string course) =>
        result.Status switch
        {
            EnrollmentStatus.Enrolled => new(CandidateActionStatus.Registered, name, course,
                "Candidate registered successfully."),
            EnrollmentStatus.Waitlisted => new(CandidateActionStatus.Waitlisted, name, course,
                result.Message, WaitlistPosition: result.WaitlistPosition),
            EnrollmentStatus.AlreadyEnrolled => AlreadyRegistered(name, course),
            EnrollmentStatus.AlreadyWaitlisted => new(CandidateActionStatus.AlreadyRegisteredForCourse, name, course,
                $"Candidate '{name}' is already on the waitlist for course '{course}'.", WaitlistPosition: result.WaitlistPosition),
            EnrollmentStatus.NotEligible => NotEligible(name, course),
            _ => InvalidRequest(name, course)
        };
}
