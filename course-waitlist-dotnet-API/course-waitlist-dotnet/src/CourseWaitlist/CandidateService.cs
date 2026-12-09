using Microsoft.Extensions.Logging;

namespace CourseWaitlist;

public enum CandidateActionStatus
{
    Registered,
    Waitlisted,
    AlreadyRegisteredForCourse,
    CandidateAlreadyExists,
    CourseNotOffered,
    StatusUpdated,
    Dropped,
    WithdrawnFromWaitlist,
    NotRegistered,
    InvalidRequest,
    NotEligible
}

public sealed record CandidateActionResult(
    CandidateActionStatus Status,
    string? CandidateName,
    string? CourseName,
    string Message,
    string? PromotedCandidateName = null,
    int? WaitlistPosition = null);

public sealed record CourseWaitlistOptions
{
    public string CourseName { get; init; } = string.Empty;
    public int Capacity { get; init; }
    public string CertificationCourseId { get; init; } = string.Empty;
    public string DataFilePath { get; init; } = string.Empty;
}

public sealed record CandidateSnapshot(
    IReadOnlyCollection<Candidate> Candidates,
    OfferingSnapshot Offering);

public interface ICandidateWaitlistService
{
    CandidateActionResult Enroll(string? candidateName, string? courseName, CertificationStatus? cs101Status);
    CandidateActionResult Drop(string? candidateName, string? courseId);
    CandidateActionResult UpdateCs101Status(string? candidateName, CertificationStatus status);
    CandidateSnapshot Snapshot();
}

public sealed class CandidateWaitlistService : ICandidateWaitlistService
{
    private readonly ICandidateEnrollmentService _enrollment;
    private readonly ICandidateDropService _drop;
    private readonly ICandidateStatusService _status;
    private readonly ICandidateSnapshotService _snapshots;
    private readonly IWaitlistDataStore? _dataStore;
    private readonly CourseWaitlistOptions _options;
    private readonly CourseOffering _offering;
    private readonly ICandidateRegistry _registry;
    private readonly ILogger<CandidateWaitlistService> _logger;
    private readonly object _gate = new();

    public CandidateWaitlistService(
        CourseWaitlistOptions options,
        CourseOffering offering,
        ICandidateRegistry registry,
        ILogger<CandidateWaitlistService> logger,
        IWaitlistDataStore? dataStore = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(offering);
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(logger);

        _options = options;
        _offering = offering;
        _registry = registry;
        _logger = logger;
        _dataStore = dataStore;

        _enrollment = new CandidateEnrollmentService(options, offering, registry);
        _drop = new CandidateDropService(offering, registry);
        _status = new CandidateStatusService(options, offering, registry);
        _snapshots = new CandidateSnapshotService(offering, registry);

        WaitlistFileData? savedData = _dataStore?.Load();
        if (savedData is null)
        {
            Persist();
        }
        else
        {
            Restore(savedData);
        }

        _logger.LogInformation("Candidate waitlist service initialized for {Course}", options.CourseName);
    }

    public CandidateActionResult Enroll(string? candidateName, string? courseName, CertificationStatus? cs101Status)
    {
        lock (_gate)
        {
            try
            {
                return _enrollment.Enroll(candidateName, courseName, cs101Status);
            }
            finally
            {
                Persist();
            }
        }
    }

    public CandidateActionResult Drop(string? candidateName, string? courseId)
    {
        lock (_gate)
        {
            try
            {
                return _drop.Drop(candidateName, courseId);
            }
            finally
            {
                Persist();
            }
        }
    }

    public CandidateActionResult UpdateCs101Status(string? candidateName, CertificationStatus status)
    {
        lock (_gate)
        {
            try
            {
                return _status.UpdateCs101Status(candidateName, status);
            }
            finally
            {
                Persist();
            }
        }
    }

    public CandidateSnapshot Snapshot()
    {
        lock (_gate)
            return _snapshots.Snapshot();
    }

    private void Restore(WaitlistFileData data)
    {
        if (data.Candidates is null || data.Enrolled is null || data.Waitlist is null)
            throw new InvalidDataException("Persisted waitlist data must include candidate, enrolled, and waitlist arrays.");
        if (data.SchemaVersion != 1)
            throw new InvalidDataException($"Unsupported waitlist data schema version: {data.SchemaVersion}.");
        if (!string.Equals(data.CourseName, _options.CourseName, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(data.CertificationCourseId, _options.CertificationCourseId, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Persisted waitlist settings do not match the configured course, capacity, and certification.");
        }

        var candidatesByName = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (CandidateFileRecord saved in data.Candidates)
        {
            if (saved is null || string.IsNullOrWhiteSpace(saved.Name) || saved.Courses is null
                || saved.Courses.Any(string.IsNullOrWhiteSpace)
                || !candidatesByName.Add(saved.Name.Trim()))
            {
                throw new InvalidDataException("Persisted candidate records contain invalid, incomplete, or duplicate data.");
            }

            Candidate candidate = _registry.GetOrCreate(saved.Name, saved.Cs101Status);
            candidate.UpdateCs101Status(saved.Cs101Status);
            foreach (string course in saved.Courses)
                candidate.AddCourse(course);
        }

        if (data.Enrolled.Concat(data.Waitlist).Any(name => !candidatesByName.Contains(name)))
            throw new InvalidDataException("Persisted enrollment data references an unknown candidate.");

        _offering.RestoreState(data.Enrolled, data.Waitlist);
        _logger.LogInformation("Restored {CandidateCount} candidate records from JSON", data.Candidates.Length);
    }

    private void Persist()
    {
        if (_dataStore is null)
            return;

        CandidateSnapshot snapshot = _snapshots.Snapshot();
        var data = new WaitlistFileData(
            SchemaVersion: 1,
            CourseName: _options.CourseName,
            Capacity: _options.Capacity,
            CertificationCourseId: _options.CertificationCourseId,
            Candidates: snapshot.Candidates.Select(candidate => new CandidateFileRecord(
                candidate.Name,
                candidate.Cs101Status,
                candidate.Courses.ToArray())).ToArray(),
            Enrolled: snapshot.Offering.Enrolled.ToArray(),
            Waitlist: snapshot.Offering.Waitlist.ToArray());

        _dataStore.Save(data);
    }
}
