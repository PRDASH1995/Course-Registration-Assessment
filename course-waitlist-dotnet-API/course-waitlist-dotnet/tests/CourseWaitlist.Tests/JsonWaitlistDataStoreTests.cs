using CourseWaitlist;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CourseWaitlist.Tests;

public sealed class JsonWaitlistDataStoreTests
{
    [Fact]
    public void Changes_AreSavedAndRestoredAcrossServiceInstances()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"course-waitlist-tests-{Guid.NewGuid():N}");
        string filePath = Path.Combine(directory, "waitlist.json");

        try
        {
            var options = new CourseWaitlistOptions
            {
                CourseName = "CS201",
                Capacity = 1,
                CertificationCourseId = "CS101",
                DataFilePath = filePath
            };

            var firstService = CreateService(options);
            Assert.Equal(CandidateActionStatus.Registered,
                firstService.Enroll("A", "CS201", CertificationStatus.Completed).Status);
            Assert.Equal(CandidateActionStatus.Waitlisted,
                firstService.Enroll("B", "CS201", CertificationStatus.Completed).Status);

            var restoredService = CreateService(options);
            CandidateSnapshot restored = restoredService.Snapshot();
            Assert.Equal(new[] { "A" }, restored.Offering.Enrolled);
            Assert.Equal(new[] { "B" }, restored.Offering.Waitlist);
            Assert.Contains(restored.Candidates, candidate =>
                candidate.Name == "B" && candidate.Cs101Status == CertificationStatus.Completed);

            Assert.Equal(CandidateActionStatus.Dropped,
                restoredService.Drop("A", "CS201").Status);
            var persisted = new JsonFileWaitlistDataStore(filePath,
                NullLogger<JsonFileWaitlistDataStore>.Instance).Load();
            Assert.NotNull(persisted);
            Assert.Equal(new[] { "B" }, persisted.Enrolled);
            Assert.Empty(persisted.Waitlist);
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Restore_RejectsCourseConfigurationMismatch()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"course-waitlist-tests-{Guid.NewGuid():N}");
        string filePath = Path.Combine(directory, "waitlist.json");

        try
        {
            var store = new JsonFileWaitlistDataStore(filePath,
                NullLogger<JsonFileWaitlistDataStore>.Instance);
            store.Save(new WaitlistFileData(
                1,
                "CS201",
                1,
                "CS101",
                Array.Empty<CandidateFileRecord>(),
                Array.Empty<string>(),
                Array.Empty<string>()));

            var options = new CourseWaitlistOptions
            {
                CourseName = "CS202",
                Capacity = 1,
                CertificationCourseId = "CS101",
                DataFilePath = filePath
            };

            Assert.Throws<InvalidDataException>(() => CreateService(options));
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    private static ICandidateWaitlistService CreateService(CourseWaitlistOptions options)
    {
        var registry = new InMemoryCandidateRegistry();
        var offering = new CourseOffering(
            options.CourseName,
            options.Capacity,
            new[] { options.CertificationCourseId },
            learnerId => registry.TryGet(learnerId, out var candidate)
                && candidate is not null
                && candidate.Cs101Status == CertificationStatus.Completed
                    ? new[] { options.CertificationCourseId }
                    : Array.Empty<string>());

        return new CandidateWaitlistService(
            options,
            offering,
            registry,
            NullLogger<CandidateWaitlistService>.Instance,
            new JsonFileWaitlistDataStore(options.DataFilePath,
                NullLogger<JsonFileWaitlistDataStore>.Instance));
    }
}
