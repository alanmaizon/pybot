namespace CampusPulse.Api.Models;

public sealed class SupportAction
{
    private SupportAction()
    {
    }

    public SupportAction(
        Guid supportCaseId,
        string note,
        string recordedBySubject,
        DateTimeOffset recordedAtUtc)
    {
        Id = Guid.NewGuid();
        SupportCaseId = supportCaseId;
        Note = note.Trim();
        RecordedBySubject = recordedBySubject;
        RecordedAtUtc = recordedAtUtc;
    }

    public Guid Id { get; private set; }
    public Guid SupportCaseId { get; private set; }
    public string Note { get; private set; } = string.Empty;
    public string RecordedBySubject { get; private set; } = string.Empty;
    public DateTimeOffset RecordedAtUtc { get; private set; }
    public SupportCase SupportCase { get; private set; } = null!;
}
