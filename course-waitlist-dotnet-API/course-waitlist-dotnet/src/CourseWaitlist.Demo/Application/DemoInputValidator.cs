using CourseWaitlist;

namespace CourseWaitlist.Demo.Application;

public sealed class DemoInputValidator : IDemoInputValidator
{
    public bool IsValidCandidateName(string? name) => IsValidText(name);

    public bool IsValidFullCandidateName(string? name) =>
        IsValidText(name)
        && name!.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).Length >= 2;

    public bool IsValidCourseName(string? courseName, string configuredCourseName) =>
        IsValidText(courseName)
        && string.Equals(courseName, configuredCourseName, StringComparison.OrdinalIgnoreCase);

    public bool TryParseCertificationStatus(string? value, out CertificationStatus status)
    {
        status = default;
        if (value is null || !Enum.GetNames<CertificationStatus>().Contains(value, StringComparer.OrdinalIgnoreCase))
            return false;

        return Enum.TryParse(value, ignoreCase: true, out status) && Enum.IsDefined(status);
    }

    private static bool IsValidText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        string normalized = value.Trim();
        return normalized.Length <= 100
            && normalized.All(character =>
                char.IsLetterOrDigit(character)
                || character is ' ' or '-' or '\'');
    }
}
