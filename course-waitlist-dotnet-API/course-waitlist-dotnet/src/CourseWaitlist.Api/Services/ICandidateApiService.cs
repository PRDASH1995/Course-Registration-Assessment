using CourseWaitlist;
using CourseWaitlist.Api.Models;

namespace CourseWaitlist.Api.Services;

public interface ICandidateApiService
{
    CandidateActionResult Enroll(string? candidateName, string? courseName, CertificationStatus status);
    CandidateActionResult Drop(string candidateName, string courseName);
    CandidateActionResult UpdateCs101Status(string candidateName, CertificationStatus status);
    CandidateSnapshot GetAllCandidateDetails();
    IReadOnlyList<WaitlistedCandidateDetails> GetAllWaitlistedCandidates();
    OfferingSnapshot GetOffering();
}
