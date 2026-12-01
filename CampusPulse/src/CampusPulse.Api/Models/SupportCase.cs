namespace CampusPulse.Api.Models;

public sealed class SupportCase
{
    private SupportCase()
    {
    }

    public SupportCase(EngagementAlert alert, string summary, DateTimeOffset createdAtUtc)
    {
        Id = Guid.NewGuid();
        AlertId = alert.Id;
        Summary = summary.Trim();
        Status = SupportCaseStatus.Open;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = createdAtUtc;
        Alert = alert;
    }

    public Guid Id { get; private set; }
    public Guid AlertId { get; private set; }
    public string Summary { get; private set; } = string.Empty;
    public SupportCaseStatus Status { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public EngagementAlert Alert { get; private set; } = null!;
    public ICollection<SupportAction> Actions { get; private set; } = new List<SupportAction>();

    public SupportAction AddAction(string note, string recordedBySubject, DateTimeOffset recordedAtUtc)
    {
        var action = new SupportAction(Id, note, recordedBySubject, recordedAtUtc);
        Actions.Add(action);
        UpdatedAtUtc = recordedAtUtc;
        return action;
    }

    public bool ChangeStatus(SupportCaseStatus status, DateTimeOffset updatedAtUtc)
    {
        if (Status == SupportCaseStatus.Closed && status != SupportCaseStatus.Closed)
        {
            return false;
        }

        Status = status;
        UpdatedAtUtc = updatedAtUtc;
        return true;
    }
}
