using CourseWaitlist;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CourseWaitlist.Tests;

public class CourseOfferingTests
{
    private static (CourseOffering Offering, Dictionary<string, HashSet<string>> Done) Make(
        int capacity, params string[] eligible)
    {
        var done = eligible.ToDictionary(n => n, _ => new HashSet<string> { "CS101" });
        var offering = new CourseOffering("CS201", capacity, new[] { "CS101" },
            id => done.TryGetValue(id, out var s) ? (IEnumerable<string>)s : Array.Empty<string>());
        return (offering, done);
    }

    private static void AssertSeq(string[] expected, IReadOnlyList<string> actual) =>
        Assert.Equal(string.Join(",", expected), string.Join(",", actual));

    private static void RunConcurrently(IEnumerable<Action> actions)
    {
        using var gate = new ManualResetEventSlim(false);
        var threads = actions.Select(a => new Thread(() => { gate.Wait(); a(); })).ToList();
        threads.ForEach(t => t.Start());
        gate.Set();
        threads.ForEach(t => t.Join());
    }

    // ---- capacity ----

    [Fact]
    public void Enroll_WithAvailableCapacity_Enrolls()
    {
        var (c, _) = Make(2, "a", "b");
        Assert.Equal(EnrollmentStatus.Enrolled, c.Enroll("a").Status);
        Assert.Equal(EnrollmentStatus.Enrolled, c.Enroll("b").Status);
        AssertSeq(new[] { "a", "b" }, c.Snapshot().Enrolled);
        c.CheckInvariants();
    }

    [Fact]
    public void Enroll_WhenFull_WaitlistsInOrder()
    {
        var (c, _) = Make(1, "a", "b", "c");
        c.Enroll("a");
        var r1 = c.Enroll("b");
        var r2 = c.Enroll("c");
        Assert.Equal(EnrollmentStatus.Waitlisted, r1.Status);
        Assert.Equal(1, r1.WaitlistPosition);
        Assert.Equal(EnrollmentStatus.Waitlisted, r2.Status);
        Assert.Equal(2, r2.WaitlistPosition);
        AssertSeq(new[] { "b", "c" }, c.Snapshot().Waitlist);
    }

    [Fact]
    public void Enroll_NoPrerequisites_EveryoneEligible()
    {
        var c = new CourseOffering("X", 1);
        Assert.Equal(EnrollmentStatus.Enrolled, c.Enroll("anyone").Status);
    }

    // ---- duplicates ----

    [Fact]
    public void DuplicateEnroll_CreatesNoSecondRecord()
    {
        var (c, _) = Make(1, "a", "b");
        Assert.True(c.Enroll("a").Ok);
        Assert.True(c.Enroll("b").Ok);

        var dupEnrolled = c.Enroll("a");
        var dupWaitlisted = c.Enroll("b");
        Assert.Equal(EnrollmentStatus.AlreadyEnrolled, dupEnrolled.Status);
        Assert.False(dupEnrolled.Ok);
        Assert.Equal(EnrollmentStatus.AlreadyWaitlisted, dupWaitlisted.Status);
        Assert.Equal(1, dupWaitlisted.WaitlistPosition);

        var snap = c.Snapshot();
        AssertSeq(new[] { "a" }, snap.Enrolled);
        AssertSeq(new[] { "b" }, snap.Waitlist);
        c.CheckInvariants();
    }

    // ---- promotion ----

    [Fact]
    public void Drop_PromotesEarliestWaitlistedLearner()
    {
        var (c, _) = Make(1, "a", "b", "c");
        foreach (var l in new[] { "a", "b", "c" }) c.Enroll(l);

        var r = c.Drop("a");
        Assert.Equal(EnrollmentStatus.Dropped, r.Status);
        Assert.Equal("b", r.PromotedLearnerId);
        AssertSeq(new[] { "b" }, c.Snapshot().Enrolled);
        AssertSeq(new[] { "c" }, c.Snapshot().Waitlist);
    }

    [Fact]
    public void Drop_WithEmptyWaitlist_JustOpensSeat()
    {
        var (c, _) = Make(2, "a", "b");
        c.Enroll("a");
        Assert.Null(c.Drop("a").PromotedLearnerId);
        Assert.Equal(EnrollmentStatus.Enrolled, c.Enroll("b").Status);
    }

    [Fact]
    public void Drop_WaitlistedLearner_WithdrawsWithoutOpeningSeat()
    {
        var (c, _) = Make(1, "a", "b");
        c.Enroll("a"); c.Enroll("b");
        Assert.Equal(EnrollmentStatus.WithdrawnFromWaitlist, c.Drop("b").Status);
        AssertSeq(new[] { "a" }, c.Snapshot().Enrolled);
        AssertSeq(Array.Empty<string>(), c.Snapshot().Waitlist);
    }

    // ---- eligibility ----

    [Fact]
    public void IneligibleLearner_IsWaitlistedAndNeverOccupiesASeat()
    {
        var (c, _) = Make(1, "a");
        Assert.Equal(EnrollmentStatus.Waitlisted, c.Enroll("nope").Status);
        AssertSeq(Array.Empty<string>(), c.Snapshot().Enrolled);
        AssertSeq(new[] { "nope" }, c.Snapshot().Waitlist);

        Assert.Equal(EnrollmentStatus.Enrolled, c.Enroll("a").Status);
        AssertSeq(new[] { "a" }, c.Snapshot().Enrolled);
        AssertSeq(new[] { "nope" }, c.Snapshot().Waitlist);
    }

    [Fact]
    public void PartialPrerequisites_AreWaitlistedUntilAllAreSatisfied()
    {
        var completed = new HashSet<string> { "CS101" };
        var c = new CourseOffering("X", 1, new[] { "CS101", "MA101" }, _ => completed);
        Assert.Equal(EnrollmentStatus.Waitlisted, c.Enroll("a").Status);
        AssertSeq(new[] { "a" }, c.Snapshot().Waitlist);

        completed.Add("MA101");
        c.RefreshWaitlist();
        AssertSeq(new[] { "a" }, c.Snapshot().Enrolled);
    }

    [Fact]
    public void IneligibleFrontOfQueue_IsSkippedAndRetained()
    {
        var (c, done) = Make(1, "a", "b", "c");
        foreach (var l in new[] { "a", "b", "c" }) c.Enroll(l); // waitlist [b, c]
        done["b"] = new HashSet<string>();                      // b loses eligibility while waiting

        var r = c.Drop("a");
        Assert.Equal("c", r.PromotedLearnerId);                 // b skipped
        AssertSeq(new[] { "b" }, c.Snapshot().Waitlist);        // b retained
        AssertSeq(new[] { "c" }, c.Snapshot().Enrolled);
    }

    [Fact]
    public void RetainedLearner_KeepsPosition_AndIsPromotedWhenEligibleAgain()
    {
        var (c, done) = Make(1, "a", "b", "c", "d");
        foreach (var l in new[] { "a", "b", "c", "d" }) c.Enroll(l); // waitlist [b, c, d]
        done["b"] = new HashSet<string>();
        c.Drop("a");                                                  // c promoted; waitlist [b, d]
        done["b"] = new HashSet<string> { "CS101" };                  // b eligible again
        Assert.Equal("b", c.Drop("c").PromotedLearnerId);             // b ahead of d
    }

    [Fact]
    public void Newcomer_CannotJumpEligibleWaitlistedLearner()
    {
        var (c, done) = Make(1, "a", "b", "z");
        c.Enroll("a"); c.Enroll("b");                // waitlist [b]
        done["b"] = new HashSet<string>();
        c.Drop("a");                                  // seat open, b skipped
        done["b"] = new HashSet<string> { "CS101" };  // b eligible again, seat still open
        Assert.Equal(EnrollmentStatus.Waitlisted, c.Enroll("z").Status);
        AssertSeq(new[] { "b" }, c.Snapshot().Enrolled);
    }

    // ---- invalid / repeated requests ----

    [Fact]
    public void InvalidLearnerIds_ReturnInvalidRequest_AndChangeNothing()
    {
        var (c, _) = Make(1);
        foreach (var bad in new string?[] { null, "", "   " })
        {
            Assert.Equal(EnrollmentStatus.InvalidRequest, c.Enroll(bad).Status);
            Assert.Equal(EnrollmentStatus.InvalidRequest, c.Drop(bad).Status);
        }
        AssertSeq(Array.Empty<string>(), c.Snapshot().Enrolled);
    }

    [Fact]
    public void UnknownAndRepeatedDrops_DoNotCorruptState()
    {
        var (c, _) = Make(1, "a", "b", "c");
        foreach (var l in new[] { "a", "b", "c" }) c.Enroll(l);

        Assert.Equal(EnrollmentStatus.NotRegistered, c.Drop("ghost").Status);
        Assert.Equal("b", c.Drop("a").PromotedLearnerId);

        var repeat = c.Drop("a");
        Assert.Equal(EnrollmentStatus.NotRegistered, repeat.Status);
        Assert.Null(repeat.PromotedLearnerId);
        AssertSeq(new[] { "b" }, c.Snapshot().Enrolled);
        AssertSeq(new[] { "c" }, c.Snapshot().Waitlist);
        c.CheckInvariants();
    }

    [Fact]
    public void Constructor_ValidatesArguments()
    {
        foreach (var cap in new[] { 0, -1 })
            Assert.Throws<ArgumentOutOfRangeException>(() => new CourseOffering("X", cap));
        Assert.Throws<ArgumentException>(() => new CourseOffering("", 1));
    }

    [Fact]
    public void EligibilityLookupThrows_StateStaysConsistent_AndRecovers()
    {
        bool broken = false;
        var c = new CourseOffering("X", 1, new[] { "CS101" },
            _ => broken ? throw new InvalidOperationException("lookup down") : new[] { "CS101" });
        c.Enroll("a"); c.Enroll("b");                       // a enrolled, waitlist [b]

        broken = true;
        Assert.Throws<InvalidOperationException>(() => c.Drop("a"));
        c.CheckInvariants();
        AssertSeq(Array.Empty<string>(), c.Snapshot().Enrolled);  // a stays dropped; seat open
        AssertSeq(new[] { "b" }, c.Snapshot().Waitlist);          // b not lost

        broken = false;
        Assert.Equal(EnrollmentStatus.Waitlisted, c.Enroll("z").Status); // b filled the seat first
        AssertSeq(new[] { "b" }, c.Snapshot().Enrolled);
    }

    // ---- concurrency ----

    [Fact]
    public void ConcurrentEnrollment_RespectsCapacityAndInvariants()
    {
        var names = Enumerable.Range(0, 100).Select(i => $"l{i}").ToArray();
        var (c, _) = Make(10, names);
        RunConcurrently(names.Select(n => (Action)(() => c.Enroll(n))));

        var snap = c.Snapshot();
        Assert.Equal(10, snap.Enrolled.Count);
        Assert.Equal(90, snap.Waitlist.Count);
        Assert.Equal(100, snap.Enrolled.Concat(snap.Waitlist).Distinct().Count());
        c.CheckInvariants();
    }

    [Fact]
    public void ConcurrentDuplicateRequests_CreateOneRecord()
    {
        var (c, _) = Make(1, "a", "b");
        c.Enroll("a");
        RunConcurrently(Enumerable.Range(0, 50).Select(_ => (Action)(() => c.Enroll("b"))));
        AssertSeq(new[] { "b" }, c.Snapshot().Waitlist);
    }

    [Fact]
    public void ConcurrentRepeatedDrops_PromoteExactlyOnce()
    {
        var names = Enumerable.Range(0, 6).Select(i => $"l{i}").ToArray();
        var (c, _) = Make(3, names);
        foreach (var n in names) c.Enroll(n);       // l0-l2 enrolled; waitlist l3-l5

        var results = new System.Collections.Concurrent.ConcurrentBag<EnrollmentResult>();
        RunConcurrently(Enumerable.Range(0, 20).Select(_ => (Action)(() => results.Add(c.Drop("l0")))));

        Assert.Equal(1, results.Count(r => r.Status == EnrollmentStatus.Dropped));
        AssertSeq(new[] { "l1", "l2", "l3" }, c.Snapshot().Enrolled);
        AssertSeq(new[] { "l4", "l5" }, c.Snapshot().Waitlist);
        c.CheckInvariants();
    }

    [Fact]
    public void Lock_IsLoadBearing_WithSlowEligibilityLookup()
    {
        // A slow lookup widens the race window: without the lock, concurrent duplicate
        // requests create duplicate waitlist records (verified by mutation).
        var c = new CourseOffering("X", 1, new[] { "CS101" }, _ => { Thread.Sleep(5); return new[] { "CS101" }; });
        c.Enroll("a");
        RunConcurrently(Enumerable.Range(0, 20).Select(_ => (Action)(() => c.Enroll("b"))));
        AssertSeq(new[] { "b" }, c.Snapshot().Waitlist);
        c.CheckInvariants();
    }

    [Fact]
    public void RefreshWaitlist_PromotesAfterEligibilityChanges()
    {
        var (c, done) = Make(1, "a", "b");
        c.Enroll("a");
        c.Enroll("b");
        done["b"] = new HashSet<string>();
        c.Drop("a");
        AssertSeq(Array.Empty<string>(), c.Snapshot().Enrolled);
        AssertSeq(new[] { "b" }, c.Snapshot().Waitlist);

        done["b"] = new HashSet<string> { "CS101" };
        c.RefreshWaitlist();
        AssertSeq(new[] { "b" }, c.Snapshot().Enrolled);
    }

    [Fact]
    public void CandidateService_RejectsDuplicateEnrollmentAndUnknownCourse()
    {
        var registry = new InMemoryCandidateRegistry();
        var offering = new CourseOffering("AI Governance", 2, new[] { "CS101" },
            id => registry.TryGet(id, out var candidate) && candidate is not null
                && candidate.Cs101Status == CertificationStatus.Completed
                    ? new[] { "CS101" }
                    : Array.Empty<string>());
        var service = new CandidateWaitlistService(
            new CourseWaitlistOptions { CourseName = "AI Governance", Capacity = 2, CertificationCourseId = "CS101" },
            offering, registry, NullLogger<CandidateWaitlistService>.Instance);

        Assert.Equal(CandidateActionStatus.Registered,
            service.Enroll("Ann", "AI Governance", CertificationStatus.Completed).Status);
        Assert.Equal(CandidateActionStatus.AlreadyRegisteredForCourse,
            service.Enroll("Ann", "AI Governance", CertificationStatus.InProgress).Status);
        CandidateSnapshot afterDuplicate = service.Snapshot();
        Candidate registeredCandidate = Assert.Single(afterDuplicate.Candidates);
        Assert.Equal(CertificationStatus.Completed, registeredCandidate.Cs101Status);
        Assert.Contains("AI Governance", registeredCandidate.Courses);
        AssertSeq(new[] { "Ann" }, afterDuplicate.Offering.Enrolled);
        Assert.Empty(afterDuplicate.Offering.Waitlist);
        Assert.Equal(CandidateActionStatus.InvalidRequest,
            service.Enroll("Bob", "Other Course", CertificationStatus.Completed).Status);
        Assert.False(registry.TryGet("Bob", out _));
        AssertSeq(new[] { "Ann" }, offering.Snapshot().Enrolled);
        offering.CheckInvariants();
    }

    [Fact]
    public void CandidateService_IneligibleCandidatesWaitAndEligibleCandidatePromotes()
    {
        var registry = new InMemoryCandidateRegistry();
        var offering = new CourseOffering("AI Governance", 1, new[] { "CS101" },
            id => registry.TryGet(id, out var candidate) && candidate is not null
                && candidate.Cs101Status == CertificationStatus.Completed
                    ? new[] { "CS101" }
                    : Array.Empty<string>());
        var service = new CandidateWaitlistService(
            new CourseWaitlistOptions { CourseName = "AI Governance", Capacity = 1, CertificationCourseId = "CS101" },
            offering, registry, NullLogger<CandidateWaitlistService>.Instance);

        Assert.Equal(CandidateActionStatus.Registered,
            service.Enroll("A", "AI Governance", CertificationStatus.Completed).Status);
        Assert.Equal(CandidateActionStatus.Waitlisted,
            service.Enroll("B", "AI Governance", CertificationStatus.InProgress).Status);
        Assert.Equal(CandidateActionStatus.Waitlisted,
            service.Enroll("B", "AI Governance", CertificationStatus.Completed).Status);
        Assert.Equal(CandidateActionStatus.Dropped, service.Drop("A", "AI Governance").Status);
        AssertSeq(new[] { "B" }, offering.Snapshot().Enrolled);
    }

    [Fact]
    public void CandidateService_IneligibleCandidateWaitsWithOneOfTenSeatsOpen()
    {
        var registry = new InMemoryCandidateRegistry();
        var offering = new CourseOffering("AI Governance", 10, new[] { "CS101" },
            id => registry.TryGet(id, out var candidate) && candidate is not null
                && candidate.Cs101Status == CertificationStatus.Completed
                    ? new[] { "CS101" }
                    : Array.Empty<string>());
        var service = new CandidateWaitlistService(
            new CourseWaitlistOptions { CourseName = "AI Governance", Capacity = 10, CertificationCourseId = "CS101" },
            offering, registry, NullLogger<CandidateWaitlistService>.Instance);

        for (int i = 0; i < 9; i++)
            service.Enroll($"Eligible{i}", "AI Governance", CertificationStatus.Completed);
        service.Enroll("InProgress", "AI Governance", CertificationStatus.InProgress);
        service.Enroll("NotStarted", "AI Governance", CertificationStatus.NotStarted);

        Assert.Equal(9, offering.Snapshot().Enrolled.Count);
        AssertSeq(new[] { "InProgress", "NotStarted" }, offering.Snapshot().Waitlist);
        service.UpdateCs101Status("InProgress", CertificationStatus.Completed);
        Assert.Equal(10, offering.Snapshot().Enrolled.Count);
        AssertSeq(new[] { "NotStarted" }, offering.Snapshot().Waitlist);
    }

    [Fact]
    public void CandidateService_SkipsIneligibleWaitlistEntryAndRetainsPosition()
    {
        var registry = new InMemoryCandidateRegistry();
        var offering = new CourseOffering("AI Governance", 1, new[] { "CS101" },
            id => registry.TryGet(id, out var candidate) && candidate is not null
                && candidate.Cs101Status == CertificationStatus.Completed
                    ? new[] { "CS101" }
                    : Array.Empty<string>());
        var service = new CandidateWaitlistService(
            new CourseWaitlistOptions { CourseName = "AI Governance", Capacity = 1, CertificationCourseId = "CS101" },
            offering, registry, NullLogger<CandidateWaitlistService>.Instance);

        service.Enroll("A", "AI Governance", CertificationStatus.Completed);
        service.Enroll("B", "AI Governance", CertificationStatus.InProgress);
        service.Enroll("C", "AI Governance", CertificationStatus.Completed);
        service.Enroll("D", "AI Governance", CertificationStatus.Completed);
        service.Drop("A", "AI Governance");
        AssertSeq(new[] { "C" }, offering.Snapshot().Enrolled);
        AssertSeq(new[] { "B", "D" }, offering.Snapshot().Waitlist);

        service.UpdateCs101Status("B", CertificationStatus.Completed);
        service.Drop("C", "AI Governance");
        AssertSeq(new[] { "B" }, offering.Snapshot().Enrolled);
        AssertSeq(new[] { "D" }, offering.Snapshot().Waitlist);
    }

    [Fact]
    public void CandidateService_StatusUpdateDoesNotChangeEnrolledCandidate()
    {
        var registry = new InMemoryCandidateRegistry();
        var offering = new CourseOffering("AI Governance", 2, new[] { "CS101" },
            id => registry.TryGet(id, out var candidate) && candidate is not null
                && candidate.Cs101Status == CertificationStatus.Completed
                    ? new[] { "CS101" }
                    : Array.Empty<string>());
        var service = new CandidateWaitlistService(
            new CourseWaitlistOptions { CourseName = "AI Governance", Capacity = 2, CertificationCourseId = "CS101" },
            offering, registry, NullLogger<CandidateWaitlistService>.Instance);

        service.Enroll("A", "AI Governance", CertificationStatus.Completed);
        service.Enroll("B", "AI Governance", CertificationStatus.Completed);
        CandidateActionResult result = service.UpdateCs101Status("A", CertificationStatus.InProgress);

        Assert.Equal(CandidateActionStatus.AlreadyRegisteredForCourse, result.Status);
        Assert.Contains("cannot be changed", result.Message);
        Assert.Equal(CertificationStatus.Completed, Assert.Single(service.Snapshot().Candidates,
            candidate => candidate.Name == "A").Cs101Status);
        AssertSeq(new[] { "A", "B" }, offering.Snapshot().Enrolled);
        Assert.Empty(offering.Snapshot().Waitlist);
    }

    [Fact]
    public void CandidateService_StatusUpdateRejectsNonWaitlistedCandidate()
    {
        var registry = new InMemoryCandidateRegistry();
        var offering = new CourseOffering("AI Governance", 1, new[] { "CS101" },
            id => registry.TryGet(id, out var candidate) && candidate is not null
                && candidate.Cs101Status == CertificationStatus.Completed
                    ? new[] { "CS101" }
                    : Array.Empty<string>());
        var service = new CandidateWaitlistService(
            new CourseWaitlistOptions { CourseName = "AI Governance", Capacity = 1, CertificationCourseId = "CS101" },
            offering, registry, NullLogger<CandidateWaitlistService>.Instance);

        CandidateActionResult result = service.UpdateCs101Status("Unknown", CertificationStatus.Completed);

        Assert.Equal(CandidateActionStatus.NotRegistered, result.Status);
        Assert.Empty(service.Snapshot().Candidates);
        Assert.Empty(offering.Snapshot().Enrolled);
        Assert.Empty(offering.Snapshot().Waitlist);
    }

    [Fact]
    public void CandidateService_StatusUpdatePromotesEligibleWaitlistedCandidate()
    {
        var registry = new InMemoryCandidateRegistry();
        var offering = new CourseOffering("AI Governance", 1, new[] { "CS101" },
            id => registry.TryGet(id, out var candidate) && candidate is not null
                && candidate.Cs101Status == CertificationStatus.Completed
                    ? new[] { "CS101" }
                    : Array.Empty<string>());
        var service = new CandidateWaitlistService(
            new CourseWaitlistOptions { CourseName = "AI Governance", Capacity = 1, CertificationCourseId = "CS101" },
            offering, registry, NullLogger<CandidateWaitlistService>.Instance);

        service.Enroll("A", "AI Governance", CertificationStatus.Completed);
        service.Enroll("B", "AI Governance", CertificationStatus.Completed);
        service.UpdateCs101Status("B", CertificationStatus.InProgress);
        service.Drop("A", "AI Governance");
        AssertSeq(Array.Empty<string>(), offering.Snapshot().Enrolled);
        AssertSeq(new[] { "B" }, offering.Snapshot().Waitlist);

        service.UpdateCs101Status("B", CertificationStatus.Completed);
        AssertSeq(new[] { "B" }, offering.Snapshot().Enrolled);
    }
}
