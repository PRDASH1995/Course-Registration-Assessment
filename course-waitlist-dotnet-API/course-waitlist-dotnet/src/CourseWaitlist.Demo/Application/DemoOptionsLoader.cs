using CourseWaitlist;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace CourseWaitlist.Demo.Application;

internal static class DemoOptionsLoader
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
            DataFilePath = ResolveDataFilePath(options.DataFilePath, environment.ContentRootPath)
        };
    }

    private static string ResolveDataFilePath(string configuredPath, string contentRootPath)
    {
        if (Path.IsPathRooted(configuredPath))
            return Path.GetFullPath(configuredPath);

        DirectoryInfo? directory = new(contentRootPath);
        while (directory is not null)
        {
            if (directory.EnumerateFiles("*.sln").Any() || directory.EnumerateFiles("*.slnx").Any())
                return Path.GetFullPath(configuredPath, directory.FullName);

            directory = directory.Parent;
        }

        return Path.GetFullPath(configuredPath, contentRootPath);
    }
}
