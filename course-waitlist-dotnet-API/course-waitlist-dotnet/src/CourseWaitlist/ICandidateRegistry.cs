namespace CourseWaitlist;

public interface ICandidateRegistry
{
    bool TryGet(string name, out Candidate? candidate);
    Candidate GetOrCreate(string name, CertificationStatus initialStatus = CertificationStatus.NotStarted);
    IReadOnlyCollection<Candidate> Snapshot();
    bool Remove(string name);
}
