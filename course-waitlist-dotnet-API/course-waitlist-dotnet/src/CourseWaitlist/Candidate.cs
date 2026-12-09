namespace CourseWaitlist;

public sealed class Candidate
{
    private readonly HashSet<string> _courses;

    public Candidate(string name, CertificationStatus cs101Status, IEnumerable<string>? courses = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Candidate name must be non-empty", nameof(name));

        Name = name.Trim();
        Cs101Status = cs101Status;
        _courses = new HashSet<string>(
            (courses ?? Array.Empty<string>()).Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim()),
            StringComparer.OrdinalIgnoreCase);
    }

    public string Name { get; }
    public CertificationStatus Cs101Status { get; private set; }
    public IReadOnlyCollection<string> Courses => _courses.ToArray();

    public bool HasCourse(string courseName) => _courses.Contains(courseName);

    public void AddCourse(string courseName)
    {
        if (string.IsNullOrWhiteSpace(courseName))
            throw new ArgumentException("Course name must be non-empty", nameof(courseName));
        _courses.Add(courseName.Trim());
    }

    public void RemoveCourse(string courseName) => _courses.Remove(courseName);

    public void UpdateCs101Status(CertificationStatus status) => Cs101Status = status;
}
