namespace CourseWaitlist.Api.Helpers;

public static class ApiInputValidationHelper
{
    private const int MaximumNameLength = 100;

    public static bool IsValidCandidateName(string? value) => IsValidText(value);

    public static bool IsValidFullCandidateName(string? value) =>
        IsValidText(value)
        && value!.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).Length >= 2;

    public static bool IsValidCourseName(string? value) => IsValidText(value);

    public static bool TryParseCertificationStatus(string? value, out CourseWaitlist.CertificationStatus status)
    {
        status = default;
        if (value is null || !Enum.GetNames<CourseWaitlist.CertificationStatus>()
                .Contains(value, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        return Enum.TryParse(value, ignoreCase: true, out status)
            && Enum.IsDefined(status);
    }

    private static bool IsValidText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        string normalized = value.Trim();
        return normalized.Length <= MaximumNameLength
            && normalized.All(character =>
                char.IsLetterOrDigit(character)
                || character is ' ' or '-' or '\'');
    }
}
