using CourseWaitlist;

namespace CourseWaitlist.Api.Models;

public sealed record CandidateCourseRequest(
    string? CandidateName,
    string? CourseName,
    string? Cs101Status);

public sealed record CertificationStatusRequest(string? Status);

public sealed record WaitlistedCandidateDetails(
    string CandidateName,
    string CourseName,
    CertificationStatus Cs101Status,
    int WaitlistPosition);
