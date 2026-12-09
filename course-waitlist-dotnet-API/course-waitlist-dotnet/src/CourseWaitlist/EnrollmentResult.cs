namespace CourseWaitlist;

public enum EnrollmentStatus
{
    Enrolled,
    Waitlisted,
    AlreadyEnrolled,
    AlreadyWaitlisted,
    NotEligible,
    Dropped,
    WithdrawnFromWaitlist,
    NotRegistered,
    InvalidRequest,
}

/// <summary>Outcome of an enroll/drop call. Invalid or repeated requests are results, not exceptions.</summary>
public sealed record EnrollmentResult(
    EnrollmentStatus Status,
    string? LearnerId,
    string Message,
    string? PromotedLearnerId = null,   // set on a drop that triggered a promotion
    int? WaitlistPosition = null)       // 1-based, when waitlisted
{
    /// <summary>True only if this call changed state as requested (repeats are not Ok).</summary>
    public bool Ok => Status is EnrollmentStatus.Enrolled
        or EnrollmentStatus.Waitlisted
        or EnrollmentStatus.Dropped
        or EnrollmentStatus.WithdrawnFromWaitlist;
}

public sealed record OfferingSnapshot(
    string OfferingId,
    int Capacity,
    IReadOnlyList<string> Enrolled,   // sorted ordinally
    IReadOnlyList<string> Waitlist);  // FIFO, front first
