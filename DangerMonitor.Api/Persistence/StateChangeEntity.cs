using DangerMonitor.Api.Domain;

namespace DangerMonitor.Api.Persistence;

public sealed class StateChangeEntity
{
    public long Id { get; set; }
    public long? TelegramMessageId { get; set; }
    public TelegramMessageEntity? TelegramMessage { get; set; }
    public DateTimeOffset AppliedAt { get; set; } = DateTimeOffset.UtcNow;
    public ThreatType ThreatType { get; set; }
    public DangerLevel PreviousLevel { get; set; }
    public DangerLevel NewLevel { get; set; }
    public string SourceClassifier { get; set; } = "algorithmic";
    public string Reason { get; set; } = string.Empty;
}
