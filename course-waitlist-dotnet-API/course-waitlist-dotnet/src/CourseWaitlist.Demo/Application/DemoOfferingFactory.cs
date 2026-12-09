using CourseWaitlist;
using Microsoft.Extensions.Logging;

namespace CourseWaitlist.Demo.Application;

internal static class DemoOfferingFactory
{
    public static CourseOffering Create(
        CourseWaitlistOptions options,
        ICandidateRegistry registry,
        ILogger<CourseOffering> logger) =>
        new(
            options.CourseName,
            options.Capacity,
            new[] { options.CertificationCourseId },
            learnerId => registry.TryGet(learnerId, out Candidate? candidate)
                && candidate?.Cs101Status == CertificationStatus.Completed
                    ? new[] { options.CertificationCourseId }
                    : Array.Empty<string>(),
            logger);
}
