using CourseWaitlist;
using CourseWaitlist.Api.Models;

namespace CourseWaitlist.Api.Services;

public sealed class CandidateApiService : ICandidateApiService
{
    private readonly ICandidateWaitlistService _waitlistService;
    private readonly ICandidateQueryService _candidateQueryService;

    public CandidateApiService(
        ICandidateWaitlistService waitlistService,
        ICandidateQueryService candidateQueryService)
    {
        _waitlistService = waitlistService;
        _candidateQueryService = candidateQueryService;
    }

    public CandidateActionResult Enroll(
        string? candidateName,
        string? courseName,
        CertificationStatus status) =>
        _waitlistService.Enroll(candidateName, courseName, status);

    public CandidateActionResult Drop(string candidateName, string courseName) =>
        _waitlistService.Drop(candidateName, courseName);

    public CandidateActionResult UpdateCs101Status(string candidateName, CertificationStatus status) =>
        _waitlistService.UpdateCs101Status(candidateName, status);

    public CandidateSnapshot GetAllCandidateDetails() => _waitlistService.Snapshot();

    public IReadOnlyList<WaitlistedCandidateDetails> GetAllWaitlistedCandidates() =>
        _candidateQueryService.GetWaitlistedCandidates();

    public OfferingSnapshot GetOffering() => _waitlistService.Snapshot().Offering;
}
