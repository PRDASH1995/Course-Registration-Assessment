using System.Collections.Concurrent;

namespace CourseWaitlist;

public sealed class InMemoryCandidateRegistry : ICandidateRegistry
{
    private readonly ConcurrentDictionary<string, Candidate> _candidates =
        new(StringComparer.OrdinalIgnoreCase);

    public bool TryGet(string name, out Candidate? candidate)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            candidate = null;
            return false;
        }

        return _candidates.TryGetValue(name.Trim(), out candidate);
    }

    public Candidate GetOrCreate(string name, CertificationStatus initialStatus = CertificationStatus.NotStarted)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Candidate name must be non-empty", nameof(name));

        string key = name.Trim();
        return _candidates.GetOrAdd(key, keyName => new Candidate(keyName, initialStatus));
    }

    public IReadOnlyCollection<Candidate> Snapshot() =>
        _candidates.Values.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToArray();

    public bool Remove(string name) =>
        !string.IsNullOrWhiteSpace(name) && _candidates.TryRemove(name.Trim(), out _);
}
