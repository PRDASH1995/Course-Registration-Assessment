using Microsoft.Extensions.Logging;

namespace CourseWaitlist;

/// <summary>
/// Enrollment, drop and FIFO waitlist promotion for ONE course offering (in-memory).
/// Policy (details in docs/DESIGN.md):
///  * Eligible iff the learner has completed ALL prerequisite course ids.
///  * Ineligible at request time: waitlisted, never enrolled.
///  * Ineligible in the queue when a seat opens: SKIPPED but RETAINED at original position;
///    reconsidered on the next seat-filling pass.
///  * Every public operation is atomic (single lock) and repeats are idempotent.
/// </summary>
public sealed class CourseOffering
{
    private readonly object _gate = new();
    private readonly HashSet<string> _enrolled = new(StringComparer.Ordinal);
    private readonly List<string> _waitlist = new(); // index 0 = front
    private readonly HashSet<string> _prerequisites;
    private readonly Func<string, IEnumerable<string>?> _completedCourses;
    private readonly ILogger<CourseOffering>? _logger;

    public string OfferingId { get; }
    public int Capacity { get; }

    public CourseOffering(
        string offeringId,
        int capacity,
        IEnumerable<string>? prerequisites = null,
        Func<string, IEnumerable<string>?>? completedCourses = null,
        ILogger<CourseOffering>? logger = null)
    {
        if (string.IsNullOrWhiteSpace(offeringId))
            throw new ArgumentException("offeringId must be a non-empty string", nameof(offeringId));
        if (capacity < 1)
            throw new ArgumentOutOfRangeException(nameof(capacity), "capacity must be >= 1");

        OfferingId = offeringId;
        Capacity = capacity;
        _prerequisites = new HashSet<string>(prerequisites ?? Array.Empty<string>(), StringComparer.Ordinal);
        _completedCourses = completedCourses ?? (_ => Array.Empty<string>());
        _logger = logger;
        _logger?.LogInformation("Course offering {OfferingId} initialized with capacity {Capacity}", offeringId, capacity);
    }

    public EnrollmentResult Enroll(string? learnerId)
    {
        if (string.IsNullOrWhiteSpace(learnerId))
        {
            _logger?.LogWarning("Enrollment rejected: learner id is invalid");
            return new(EnrollmentStatus.InvalidRequest, null, "learnerId must be a non-empty string");
        }

        lock (_gate)
        {
            if (_enrolled.Contains(learnerId))
                return new(EnrollmentStatus.AlreadyEnrolled, learnerId, "Already enrolled");

            int existing = _waitlist.IndexOf(learnerId);
            if (existing >= 0)
                return new(EnrollmentStatus.AlreadyWaitlisted, learnerId, "Already on the waitlist",
                    WaitlistPosition: existing + 1);

            // Fill from the queue first so a newcomer never jumps ahead of an eligible waitlisted learner.
            FillSeats();
            bool eligible = IsEligible(learnerId);

            if (eligible && _enrolled.Count < Capacity)
            {
                _enrolled.Add(learnerId);
                _logger?.LogInformation("{LearnerId} enrolled in {OfferingId}", learnerId, OfferingId);
                return new(EnrollmentStatus.Enrolled, learnerId, "Enrolled");
            }

            _waitlist.Add(learnerId);
            string message = eligible
                ? "Course full; added to waitlist"
                : "CS101 certification is not completed; added to waitlist until eligible";
            _logger?.LogInformation("{LearnerId} joined the waitlist for {OfferingId} at position {Position}; eligible: {Eligible}",
                learnerId, OfferingId, _waitlist.Count, eligible);
            return new(EnrollmentStatus.Waitlisted, learnerId, message,
                WaitlistPosition: _waitlist.Count);
        }
    }

    public EnrollmentResult Drop(string? learnerId)
    {
        if (string.IsNullOrWhiteSpace(learnerId))
        {
            _logger?.LogWarning("Drop rejected: learner id is invalid");
            return new(EnrollmentStatus.InvalidRequest, null, "learnerId must be a non-empty string");
        }

        lock (_gate)
        {
            if (_enrolled.Remove(learnerId))
            {
                var promoted = FillSeats();
                _logger?.LogInformation("{LearnerId} dropped from {OfferingId}; promoted {PromotedLearnerId}", learnerId, OfferingId, promoted.FirstOrDefault());
                return new(EnrollmentStatus.Dropped, learnerId, "Dropped",
                    PromotedLearnerId: promoted.Count > 0 ? promoted[0] : null);
            }

            if (_waitlist.Remove(learnerId))
            {
                _logger?.LogInformation("{LearnerId} withdrew from the waitlist for {OfferingId}", learnerId, OfferingId);
                return new(EnrollmentStatus.WithdrawnFromWaitlist, learnerId, "Removed from waitlist");
            }

            _logger?.LogWarning("Drop rejected: {LearnerId} is not registered in {OfferingId}", learnerId, OfferingId);
            return new(EnrollmentStatus.NotRegistered, learnerId, "Learner is neither enrolled nor waitlisted");
        }
    }

    public OfferingSnapshot Snapshot()
    {
        lock (_gate)
        {
            var enrolled = _enrolled.ToList();
            enrolled.Sort(StringComparer.Ordinal);
            return new OfferingSnapshot(OfferingId, Capacity, enrolled, _waitlist.ToList());
        }
    }

    public void RestoreState(IEnumerable<string> enrolled, IEnumerable<string> waitlist)
    {
        ArgumentNullException.ThrowIfNull(enrolled);
        ArgumentNullException.ThrowIfNull(waitlist);

        string[] enrolledCandidates = enrolled.ToArray();
        string[] waitlistedCandidates = waitlist.ToArray();
        var enrolledSet = new HashSet<string>(enrolledCandidates, StringComparer.Ordinal);
        var waitlistSet = new HashSet<string>(waitlistedCandidates, StringComparer.Ordinal);

        if (enrolledCandidates.Any(string.IsNullOrWhiteSpace)
            || waitlistedCandidates.Any(string.IsNullOrWhiteSpace)
            || enrolledSet.Count != enrolledCandidates.Length
            || waitlistSet.Count != waitlistedCandidates.Length
            || enrolledSet.Overlaps(waitlistSet)
            || enrolledCandidates.Length > Capacity)
        {
            throw new InvalidDataException("Persisted enrollment or waitlist data violates offering invariants.");
        }

        lock (_gate)
        {
            _enrolled.Clear();
            _enrolled.UnionWith(enrolledCandidates);
            _waitlist.Clear();
            _waitlist.AddRange(waitlistedCandidates);
            _logger?.LogInformation("Restored {EnrolledCount} enrolled and {WaitlistCount} waitlisted candidates for {OfferingId}",
                _enrolled.Count, _waitlist.Count, OfferingId);
        }
    }

    public IReadOnlyList<string> ReevaluateEligibility(string learnerId)
    {
        if (string.IsNullOrWhiteSpace(learnerId))
            throw new ArgumentException("learnerId must be non-empty", nameof(learnerId));

        lock (_gate)
        {
            if (_enrolled.Contains(learnerId) && !IsEligible(learnerId))
            {
                _enrolled.Remove(learnerId);
                _waitlist.Add(learnerId);
                _logger?.LogInformation("{LearnerId} moved from enrolled to waitlist after losing eligibility", learnerId);
            }

            return FillSeats();
        }
    }

    /// <summary>Throws InvalidOperationException if internal state is inconsistent (used by tests).</summary>
    public IReadOnlyList<string> RefreshWaitlist()
    {
        lock (_gate)
        {
            var promoted = FillSeats();
            if (promoted.Count > 0)
                _logger?.LogInformation("Refresh promoted {PromotedLearnerId} from {OfferingId}", promoted[0], OfferingId);
            return promoted;
        }
    }

    public void CheckInvariants()
    {
        lock (_gate)
        {
            if (_enrolled.Count > Capacity)
                throw new InvalidOperationException("over capacity");
            if (_waitlist.Distinct(StringComparer.Ordinal).Count() != _waitlist.Count)
                throw new InvalidOperationException("duplicate on waitlist");
            if (_waitlist.Any(_enrolled.Contains))
                throw new InvalidOperationException("learner both enrolled and waitlisted");
        }
    }

    // ---- internals: call only while holding _gate ----

    private bool IsEligible(string learnerId) =>
        _prerequisites.IsSubsetOf(_completedCourses(learnerId) ?? Array.Empty<string>());

    /// <summary>
    /// Promote the earliest ELIGIBLE waitlisted learners into open seats. Ineligible learners are
    /// skipped and keep their position. State changes only after a successful eligibility check, so
    /// if the lookup throws, the exception propagates and state stays consistent.
    /// </summary>
    private List<string> FillSeats()
    {
        var promoted = new List<string>();
        while (_enrolled.Count < Capacity)
        {
            int index = _waitlist.FindIndex(IsEligible);
            if (index < 0) break;
            string learner = _waitlist[index];
            _waitlist.RemoveAt(index);
            _enrolled.Add(learner);
            promoted.Add(learner);
        }
        return promoted;
    }
}
