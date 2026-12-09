namespace CourseWaitlist;

public interface IWaitlistDataStore
{
    WaitlistFileData? Load();
    void Save(WaitlistFileData data);
}

public sealed record WaitlistFileData(
    int SchemaVersion,
    string CourseName,
    int Capacity,
    string CertificationCourseId,
    CandidateFileRecord[] Candidates,
    string[] Enrolled,
    string[] Waitlist);

public sealed record CandidateFileRecord(
    string Name,
    CertificationStatus Cs101Status,
    string[] Courses);
