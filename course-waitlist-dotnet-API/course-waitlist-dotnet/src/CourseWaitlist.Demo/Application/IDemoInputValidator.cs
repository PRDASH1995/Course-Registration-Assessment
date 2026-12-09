using CourseWaitlist;

namespace CourseWaitlist.Demo.Application;

public interface IDemoInputValidator
{
    bool IsValidCandidateName(string? name);
    bool IsValidFullCandidateName(string? name);
    bool IsValidCourseName(string? courseName, string configuredCourseName);
    bool TryParseCertificationStatus(string? value, out CertificationStatus status);
}
