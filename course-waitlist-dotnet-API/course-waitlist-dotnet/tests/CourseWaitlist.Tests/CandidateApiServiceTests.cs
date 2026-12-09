using CourseWaitlist;
using CourseWaitlist.Api.Controllers;
using CourseWaitlist.Api.Models;
using CourseWaitlist.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace CourseWaitlist.Tests;

public sealed class CandidateApiServiceTests
{
    [Theory]
    [InlineData("Ann@Home", "AI Governance")]
    [InlineData("Ann", "AI Governance!")]
    [InlineData(" ", "AI Governance")]
    [InlineData("Ann", " ")]
    public void Controller_RejectsInvalidEnrollmentTextBeforeCallingService(string candidateName, string courseName)
    {
        CourseWaitlistController controller = CreateController(out FakeCandidateWaitlistService waitlistService);

        BadRequestObjectResult response = Assert.IsType<BadRequestObjectResult>(controller.Enroll(
            new CandidateCourseRequest(candidateName, courseName, "Completed")));

        CandidateActionResult result = Assert.IsType<CandidateActionResult>(response.Value);
        Assert.Equal(CandidateActionStatus.InvalidRequest, result.Status);
        Assert.Equal(0, waitlistService.EnrollCalls);
    }

    [Fact]
    public void Controller_RejectsSingleNameBeforeCallingService()
    {
        CourseWaitlistController controller = CreateController(out FakeCandidateWaitlistService waitlistService);

        BadRequestObjectResult response = Assert.IsType<BadRequestObjectResult>(controller.Enroll(
            new CandidateCourseRequest("Ann", "AI Governance", "Completed")));

        Assert.Equal(CandidateActionStatus.InvalidRequest,
            Assert.IsType<CandidateActionResult>(response.Value).Status);
        Assert.Equal(0, waitlistService.EnrollCalls);
    }

    [Theory]
    [InlineData("ai Governance", "completed")]
    [InlineData("AI GOVERNANCE", "INPROGRESS")]
    public void Controller_AcceptsCourseAndCertificationStatusRegardlessOfCase(string courseName, string status)
    {
        CourseWaitlistController controller = CreateController(out FakeCandidateWaitlistService waitlistService);

        ObjectResult response = Assert.IsType<ObjectResult>(controller.Enroll(
            new CandidateCourseRequest("Ann Smith", courseName, status)));

        Assert.Equal(201, response.StatusCode);
        Assert.Equal(1, waitlistService.EnrollCalls);
    }

    [Fact]
    public void Controller_RejectsNullEnrollmentRequestBeforeCallingService()
    {
        CourseWaitlistController controller = CreateController(out FakeCandidateWaitlistService waitlistService);

        BadRequestObjectResult response = Assert.IsType<BadRequestObjectResult>(controller.Enroll(null));

        Assert.Equal(CandidateActionStatus.InvalidRequest,
            Assert.IsType<CandidateActionResult>(response.Value).Status);
        Assert.Equal(0, waitlistService.EnrollCalls);
    }

    [Fact]
    public void Controller_RejectsMissingCertificationStatusBeforeCallingService()
    {
        CourseWaitlistController controller = CreateController(out FakeCandidateWaitlistService waitlistService);

        BadRequestObjectResult response = Assert.IsType<BadRequestObjectResult>(controller.Enroll(
            new CandidateCourseRequest("Ann Smith", "AI Governance", null)));

        Assert.Equal(CandidateActionStatus.InvalidRequest,
            Assert.IsType<CandidateActionResult>(response.Value).Status);
        Assert.Equal(0, waitlistService.EnrollCalls);
    }

    [Fact]
    public void Controller_AllowsNamesWithSpacesAndHyphensAndDelegatesValidRequest()
    {
        CourseWaitlistController controller = CreateController(out FakeCandidateWaitlistService waitlistService);

        ObjectResult response = Assert.IsType<ObjectResult>(controller.Enroll(
            new CandidateCourseRequest("Anne-Marie Smith", "AI Governance", "Completed")));

        Assert.Equal(201, response.StatusCode);
        Assert.Equal(1, waitlistService.EnrollCalls);
    }

    private static CourseWaitlistController CreateController(out FakeCandidateWaitlistService waitlistService)
    {
        waitlistService = new FakeCandidateWaitlistService();
        var options = new CourseWaitlistOptions
        {
            CourseName = "AI Governance",
            Capacity = 2,
            CertificationCourseId = "CS101"
        };
        var candidateQueryService = new CandidateQueryService(waitlistService, options);
        ICandidateQueryService queryService = candidateQueryService;
        return new CourseWaitlistController(
            new CandidateApiService(waitlistService, queryService),
            options);
    }

    private sealed class FakeCandidateWaitlistService : ICandidateWaitlistService
    {
        public int EnrollCalls { get; private set; }

        public CandidateActionResult Enroll(string? candidateName, string? courseName, CertificationStatus? cs101Status)
        {
            EnrollCalls++;
            return new CandidateActionResult(CandidateActionStatus.Registered, candidateName, courseName, "Registered");
        }

        public CandidateActionResult Drop(string? candidateName, string? courseId) =>
            new(CandidateActionStatus.Dropped, candidateName, courseId, "Dropped");

        public CandidateActionResult UpdateCs101Status(string? candidateName, CertificationStatus status) =>
            new(CandidateActionStatus.StatusUpdated, candidateName, null, "Updated");

        public CandidateSnapshot Snapshot() => new(
            Array.Empty<Candidate>(),
            new OfferingSnapshot("AI Governance", 2, Array.Empty<string>(), Array.Empty<string>()));
    }
}
