using CourseWaitlist;
using CourseWaitlist.Api.Helpers;
using CourseWaitlist.Api.Models;
using CourseWaitlist.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace CourseWaitlist.Api.Controllers;

[ApiController]
public sealed class CourseWaitlistController : ControllerBase
{
    private readonly ICandidateApiService _candidateApiService;
    private readonly CourseWaitlistOptions _options;

    public CourseWaitlistController(ICandidateApiService candidateApiService, CourseWaitlistOptions options)
    {
        _candidateApiService = candidateApiService;
        _options = options;
    }

    [HttpPost("/candidates/enroll")]
    [ProducesResponseType(typeof(CandidateActionResult), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(CandidateActionResult), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(CandidateActionResult), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(CandidateActionResult), StatusCodes.Status409Conflict)]
    public IActionResult Enroll([FromBody] CandidateCourseRequest? request)
    {
        if (request is null)
            return InvalidRequest(null, null, "Enrollment request is required.");
        if (!ApiInputValidationHelper.IsValidFullCandidateName(request.CandidateName))
            return InvalidRequest(request.CandidateName, request.CourseName,
                "Candidate first and last name are required; use only letters, numbers, spaces, apostrophes, or hyphens.");
        if (!ApiInputValidationHelper.IsValidCourseName(request.CourseName)
            || !string.Equals(request.CourseName, _options.CourseName, StringComparison.OrdinalIgnoreCase))
            return InvalidRequest(request.CandidateName, request.CourseName,
                $"Course name must match '{_options.CourseName}' (case-insensitive).");
        if (!ApiInputValidationHelper.TryParseCertificationStatus(request.Cs101Status, out CertificationStatus status))
            return InvalidRequest(request.CandidateName, request.CourseName,
                "CS101 certification status must be Completed, InProgress, or NotStarted (case-insensitive).");

        CandidateActionResult result = _candidateApiService.Enroll(
            request.CandidateName,
            request.CourseName,
            status);
        return StatusCode(ApiStatusCodeHelper.FromCandidateAction(result.Status), result);
    }

    [HttpDelete("/candidates/{candidateName}/courses/{courseId}")]
    public IActionResult Drop(string candidateName, string courseId)
    {
        if (!ApiInputValidationHelper.IsValidCandidateName(candidateName))
            return InvalidRequest(candidateName, courseId,
                "Candidate name is required and may contain only letters, numbers, spaces, apostrophes, or hyphens.");
        if (!ApiInputValidationHelper.IsValidCourseName(courseId)
            || !string.Equals(courseId, _options.CourseName, StringComparison.OrdinalIgnoreCase))
            return InvalidRequest(candidateName, courseId,
                $"Course name must match '{_options.CourseName}' (case-insensitive).");

        CandidateActionResult result = _candidateApiService.Drop(candidateName, courseId);
        return StatusCode(ApiStatusCodeHelper.FromCandidateAction(result.Status), result);
    }

    [HttpPut("/candidates/{candidateName}/cs101-status")]
    public IActionResult UpdateCs101Status(string candidateName, [FromBody] CertificationStatusRequest? request)
    {
        if (!ApiInputValidationHelper.IsValidCandidateName(candidateName))
            return InvalidRequest(candidateName, null,
                "Candidate name is required and may contain only letters, numbers, spaces, apostrophes, or hyphens.");
        if (request is null
            || !ApiInputValidationHelper.TryParseCertificationStatus(request.Status, out CertificationStatus status))
            return InvalidRequest(candidateName, null,
                "CS101 certification status must be Completed, InProgress, or NotStarted (case-insensitive).");

        CandidateActionResult result = _candidateApiService.UpdateCs101Status(candidateName, status);
        return StatusCode(ApiStatusCodeHelper.FromCandidateAction(result.Status), result);
    }

    [HttpGet("/GetALLCandidateDetails")]
    public ActionResult<CandidateSnapshot> GetAllCandidateDetails() =>
        Ok(_candidateApiService.GetAllCandidateDetails());

    [HttpGet("/GetAllWaitlistedCandidateDetails")]
    public ActionResult<IReadOnlyList<WaitlistedCandidateDetails>> GetAllWaitlistedCandidateDetails() =>
        Ok(_candidateApiService.GetAllWaitlistedCandidates());

    [HttpGet("/offering")]
    public ActionResult<OfferingSnapshot> GetOffering() =>
        Ok(_candidateApiService.GetOffering());

    private BadRequestObjectResult InvalidRequest(string? candidateName, string? courseName, string message) =>
        BadRequest(new CandidateActionResult(
            CandidateActionStatus.InvalidRequest,
            candidateName?.Trim(),
            courseName?.Trim(),
            message));
}
