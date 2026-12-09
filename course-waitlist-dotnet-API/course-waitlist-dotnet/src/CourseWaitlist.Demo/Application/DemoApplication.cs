using CourseWaitlist;
using Microsoft.Extensions.Logging;

namespace CourseWaitlist.Demo.Application;

public sealed class DemoApplication : IDemoApplication
{
    private readonly ICandidateWaitlistService _service;
    private readonly CourseWaitlistOptions _options;
    private readonly IDemoInputValidator _validator;
    private readonly ILogger<DemoApplication> _logger;

    public DemoApplication(
        ICandidateWaitlistService service,
        CourseWaitlistOptions options,
        IDemoInputValidator validator,
        ILogger<DemoApplication> logger)
    {
        _service = service;
        _options = options;
        _validator = validator;
        _logger = logger;
    }

    public void Run()
    {
        _logger.LogInformation("Started course waitlist demo for {Course} with capacity {Capacity}",
            _options.CourseName, _options.Capacity);
        _logger.LogInformation("Using waitlist data file {DataFilePath}", _options.DataFilePath);
        Console.WriteLine($"=== Course Waitlist Demo: {_options.CourseName} ===");

        while (true)
        {
            Console.WriteLine("\nSelect an action:");
            Console.WriteLine("1. Enrollment");
            Console.WriteLine("2. Drop a registered candidate");
            Console.WriteLine("3. Candidate details");
            Console.WriteLine("4. Update CS101 certification status");
            Console.WriteLine("5. Exit");

            string action = Ask("Action", "1");
            try
            {
                switch (action)
                {
                    case "1":
                        EnrollCandidate();
                        break;
                    case "2":
                        DropCandidate();
                        break;
                    case "3":
                        ShowCandidateDetailsMenu(_service.Snapshot());
                        break;
                    case "4":
                        UpdateCandidateStatus();
                        break;
                    case "5":
                        _logger.LogInformation("Course waitlist demo exited");
                        return;
                    default:
                        Console.WriteLine("Invalid action. Select 1 through 5.");
                        break;
                }
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Demo action failed");
                Console.WriteLine("An unexpected error occurred. Please review the log and try again.");
            }
        }
    }

    private void EnrollCandidate()
    {
        CandidateSnapshot snapshot = _service.Snapshot();
        PrintAvailableCandidates(snapshot.Candidates);
        string candidateName = Ask("Candidate name (first and last name)", "");
        if (!_validator.IsValidFullCandidateName(candidateName))
        {
            Console.WriteLine("Enter a first and last name using letters, numbers, spaces, apostrophes, or hyphens.");
            return;
        }

        Candidate? selectedCandidate = snapshot.Candidates.FirstOrDefault(candidate =>
            string.Equals(candidate.Name, candidateName, StringComparison.OrdinalIgnoreCase));
        string courseName = Ask("Course name", _options.CourseName);
        if (!_validator.IsValidCourseName(courseName, _options.CourseName))
        {
            Console.WriteLine($"Course name must match '{_options.CourseName}' (case-insensitive).");
            return;
        }

        CertificationStatus status = AskStatus(selectedCandidate?.Cs101Status ?? CertificationStatus.NotStarted);
        PrintResult(_service.Enroll(candidateName, courseName, status));
    }

    private void DropCandidate()
    {
        string candidateName = Ask("Candidate name", "");
        if (!_validator.IsValidCandidateName(candidateName))
        {
            Console.WriteLine("Enter a valid candidate name.");
            return;
        }

        string courseName = Ask("Course name", _options.CourseName);
        if (!_validator.IsValidCourseName(courseName, _options.CourseName))
        {
            Console.WriteLine($"Course name must match '{_options.CourseName}' (case-insensitive).");
            return;
        }

        PrintResult(_service.Drop(candidateName, courseName));
    }

    private void UpdateCandidateStatus()
    {
        string candidateName = Ask("Candidate name", "");
        if (!_validator.IsValidCandidateName(candidateName))
        {
            Console.WriteLine("Enter a valid candidate name.");
            return;
        }

        CertificationStatus status = AskStatus(CertificationStatus.NotStarted);
        UpdateCandidateStatusAndRegistration(candidateName, status);
    }

    private void UpdateCandidateStatusAndRegistration(string candidateName, CertificationStatus status)
    {
        CandidateSnapshot beforeUpdate = _service.Snapshot();
        bool isAlreadyRegistered = beforeUpdate.Offering.Enrolled.Contains(candidateName, StringComparer.OrdinalIgnoreCase)
            || beforeUpdate.Offering.Waitlist.Contains(candidateName, StringComparer.OrdinalIgnoreCase);

        CandidateActionResult statusResult = _service.UpdateCs101Status(candidateName, status);
        PrintResult(statusResult);

        if (!isAlreadyRegistered && statusResult.Status == CandidateActionStatus.StatusUpdated)
            PrintResult(_service.Enroll(candidateName, _options.CourseName, status));
    }

    private CertificationStatus AskStatus(CertificationStatus defaultStatus)
    {
        while (true)
        {
            Console.Write($"CS101 status (Completed, InProgress, NotStarted) [{defaultStatus}]: ");
            string? input = Console.ReadLine()?.Trim();
            if (string.IsNullOrWhiteSpace(input))
                return defaultStatus;
            if (_validator.TryParseCertificationStatus(input, out CertificationStatus status))
                return status;

            Console.WriteLine("Invalid status.");
        }
    }

    private static string Ask(string label, string fallback)
    {
        Console.Write($"{label}{(string.IsNullOrWhiteSpace(fallback) ? "" : $" [{fallback}]")}: ");
        string? input = Console.ReadLine();
        return string.IsNullOrWhiteSpace(input) ? fallback : input.Trim();
    }

    private static void PrintAvailableCandidates(IReadOnlyCollection<Candidate> candidates)
    {
        Console.WriteLine("Candidates loaded from the JSON data file:");
        if (candidates.Count == 0)
        {
            Console.WriteLine("(No existing candidates. Enter a new candidate name.)");
            return;
        }

        foreach (Candidate candidate in candidates)
            Console.WriteLine($"- {candidate.Name} (CS101: {candidate.Cs101Status})");
    }

    private static void PrintResult(CandidateActionResult result)
    {
        Console.WriteLine($"[{result.Status}] {result.Message}");
        if (result.WaitlistPosition is int position)
            Console.WriteLine($"Waitlist position: {position}");
        if (!string.IsNullOrWhiteSpace(result.PromotedCandidateName))
            Console.WriteLine($"Promoted: {result.PromotedCandidateName}");
    }

    private void ShowCandidateDetailsMenu(CandidateSnapshot snapshot)
    {
        Console.WriteLine("\nCandidate details:");
        Console.WriteLine("1. Get all candidate details");
        Console.WriteLine("2. Get all waitlisted candidate details");
        Console.WriteLine("3. Get all confirmed enrolled candidates");

        switch (Ask("Selection", "1"))
        {
            case "1":
                PrintAllCandidateDetails(snapshot);
                break;
            case "2":
                PrintWaitlistedCandidateDetails(snapshot);
                break;
            case "3":
                PrintConfirmedEnrolledCandidates(snapshot);
                break;
            default:
                Console.WriteLine("Invalid selection. Choose 1, 2, or 3.");
                break;
        }
    }

    private void PrintAllCandidateDetails(CandidateSnapshot snapshot)
    {
        Console.WriteLine($"Course: {_options.CourseName}");
        Console.WriteLine($"Seats: {snapshot.Offering.Enrolled.Count}/{snapshot.Offering.Capacity}");

        var candidatesByName = snapshot.Candidates.ToDictionary(
            candidate => candidate.Name,
            StringComparer.OrdinalIgnoreCase);
        var enrolledCandidates = new HashSet<string>(snapshot.Offering.Enrolled, StringComparer.OrdinalIgnoreCase);
        var waitlistPositions = snapshot.Offering.Waitlist
            .Select((candidateName, index) => (candidateName, position: index + 1))
            .ToDictionary(item => item.candidateName, item => item.position, StringComparer.OrdinalIgnoreCase);

        foreach (string candidateName in enrolledCandidates)
        {
            if (!candidatesByName.ContainsKey(candidateName))
                throw new InvalidDataException($"Enrolled candidate '{candidateName}' has no candidate record.");
        }

        foreach (string candidateName in waitlistPositions.Keys)
        {
            if (!candidatesByName.ContainsKey(candidateName))
                throw new InvalidDataException($"Waitlisted candidate '{candidateName}' has no candidate record.");
        }

        if (snapshot.Candidates.Count == 0)
        {
            Console.WriteLine("No candidate records are present in the JSON data file.");
            return;
        }

        Console.WriteLine("All candidates:");
        foreach (Candidate candidate in snapshot.Candidates)
        {
            string registrationStatus = enrolledCandidates.Contains(candidate.Name)
                ? "Enrolled"
                : waitlistPositions.TryGetValue(candidate.Name, out int position)
                    ? $"Waitlisted (position {position})"
                    : "Not registered";
            Console.WriteLine($"- {candidate.Name}: CS101={candidate.Cs101Status}; Status={registrationStatus}");
        }
    }

    private void PrintConfirmedEnrolledCandidates(CandidateSnapshot snapshot)
    {
        Console.WriteLine($"Confirmed enrolled candidates for {_options.CourseName} ({snapshot.Offering.Enrolled.Count}):");
        if (snapshot.Offering.Enrolled.Count == 0)
        {
            Console.WriteLine("There are no confirmed enrolled candidates.");
            return;
        }

        var candidatesByName = snapshot.Candidates.ToDictionary(
            candidate => candidate.Name,
            StringComparer.OrdinalIgnoreCase);

        foreach (string candidateName in snapshot.Offering.Enrolled)
        {
            if (!candidatesByName.TryGetValue(candidateName, out Candidate? candidate))
                throw new InvalidDataException($"Enrolled candidate '{candidateName}' has no candidate record.");

            Console.WriteLine($"- {candidate.Name}: CS101={candidate.Cs101Status}");
        }
    }

    private void PrintWaitlistedCandidateDetails(CandidateSnapshot snapshot)
    {
        Console.WriteLine($"Waitlist for {_options.CourseName} ({snapshot.Offering.Waitlist.Count} candidate(s), FIFO order):");
        if (snapshot.Offering.Waitlist.Count == 0)
        {
            Console.WriteLine("The waitlist is empty.");
            return;
        }

        var candidatesByName = snapshot.Candidates.ToDictionary(
            candidate => candidate.Name,
            StringComparer.OrdinalIgnoreCase);

        for (int index = 0; index < snapshot.Offering.Waitlist.Count; index++)
        {
            string candidateName = snapshot.Offering.Waitlist[index];
            if (!candidatesByName.TryGetValue(candidateName, out Candidate? candidate))
                throw new InvalidDataException($"Waitlisted candidate '{candidateName}' has no candidate record.");

            Console.WriteLine($"{index + 1}. {candidate.Name}: CS101={candidate.Cs101Status}");
        }
    }
}
