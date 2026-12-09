using CourseWaitlist;
using CourseWaitlist.Api.Models;

namespace CourseWaitlist.Api.Services;

public sealed class CandidateQueryService : ICandidateQueryService
{
    private readonly ICandidateWaitlistService _waitlistService;
    private readonly CourseWaitlistOptions _options;

    public CandidateQueryService(ICandidateWaitlistService waitlistService, CourseWaitlistOptions options)
    {
        _waitlistService = waitlistService;
        _options = options;
    }

    public IReadOnlyList<WaitlistedCandidateDetails> GetWaitlistedCandidates()
    {
        CandidateSnapshot snapshot = _waitlistService.Snapshot();
        var candidatesByName = snapshot.Candidates.ToDictionary(
            candidate => candidate.Name,
            StringComparer.OrdinalIgnoreCase);

        return snapshot.Offering.Waitlist
            .Select((candidateName, index) =>
            {
                if (!candidatesByName.TryGetValue(candidateName, out Candidate? candidate))
                    throw new InvalidDataException($"Waitlisted candidate '{candidateName}' has no candidate record.");

                return new WaitlistedCandidateDetails(
                    candidate.Name,
                    _options.CourseName,
                    candidate.Cs101Status,
                    index + 1);
            })
            .ToArray();
    }
}
