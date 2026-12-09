using CourseWaitlist;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace CourseWaitlist.Api.Helpers;

public static class CourseWaitlistOptionsHelper
{
    public static CourseWaitlistOptions LoadAndValidate(IConfiguration configuration, IHostEnvironment environment)
    {
        CourseWaitlistOptions options = configuration
            .GetRequiredSection("CourseWaitlist")
            .Get<CourseWaitlistOptions>() ?? new CourseWaitlistOptions();

        if (string.IsNullOrWhiteSpace(options.CourseName))
            throw new InvalidOperationException("CourseWaitlist:CourseName is required.");
        if (options.Capacity < 1)
            throw new InvalidOperationException("CourseWaitlist:Capacity must be at least 1.");
        if (string.IsNullOrWhiteSpace(options.CertificationCourseId))
            throw new InvalidOperationException("CourseWaitlist:CertificationCourseId is required.");
        if (string.IsNullOrWhiteSpace(options.DataFilePath))
            throw new InvalidOperationException("CourseWaitlist:DataFilePath is required.");

        return options with
        {
            DataFilePath = Path.GetFullPath(options.DataFilePath, environment.ContentRootPath)
        };
    }
}
