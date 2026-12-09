using CourseWaitlist.Api.Models;

namespace CourseWaitlist.Api.Services;

public interface ICandidateQueryService
{
    IReadOnlyList<WaitlistedCandidateDetails> GetWaitlistedCandidates();
}
