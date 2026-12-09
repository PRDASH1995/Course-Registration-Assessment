using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace CourseWaitlist;

public sealed class JsonFileWaitlistDataStore : IWaitlistDataStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _filePath;
    private readonly ILogger<JsonFileWaitlistDataStore> _logger;
    private readonly object _gate = new();

    public JsonFileWaitlistDataStore(string filePath, ILogger<JsonFileWaitlistDataStore> logger)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("Data file path must be non-empty", nameof(filePath));

        _filePath = Path.GetFullPath(filePath);
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public WaitlistFileData? Load()
    {
        lock (_gate)
        {
            if (!File.Exists(_filePath))
            {
                _logger.LogInformation("Waitlist data file does not exist yet: {FilePath}", _filePath);
                return null;
            }

            string json = File.ReadAllText(_filePath);
            WaitlistFileData data = JsonSerializer.Deserialize<WaitlistFileData>(json, SerializerOptions)
                ?? throw new InvalidDataException($"Waitlist data file '{_filePath}' contains no data.");
            _logger.LogInformation("Loaded waitlist data from {FilePath}", _filePath);
            return data;
        }
    }

    public void Save(WaitlistFileData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        lock (_gate)
        {
            string? directory = Path.GetDirectoryName(_filePath);
            if (string.IsNullOrEmpty(directory))
                throw new InvalidOperationException("The configured waitlist file path must have a parent directory.");

            Directory.CreateDirectory(directory);
            string temporaryPath = $"{_filePath}.{Guid.NewGuid():N}.tmp";
            string json = JsonSerializer.Serialize(data, SerializerOptions);
            File.WriteAllText(temporaryPath, json);
            File.Move(temporaryPath, _filePath, overwrite: true);
            _logger.LogInformation("Saved waitlist data to {FilePath}", _filePath);
        }
    }
}
