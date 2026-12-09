using CourseWaitlist;
using Microsoft.Extensions.Logging;

namespace CourseWaitlist.Api.Infrastructure;

public static class CourseOfferingFactory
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
                && candidate is not null
                && candidate.Cs101Status == CertificationStatus.Completed
                    ? new[] { options.CertificationCourseId }
                    : Array.Empty<string>(),
            logger);
}
