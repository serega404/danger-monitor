using DangerMonitor.Api.Domain;

namespace DangerMonitor.Api.Persistence;

public sealed class ClassificationResultEntity
{
    public long Id { get; set; }
    public long TelegramMessageId { get; set; }
    public TelegramMessageEntity? TelegramMessage { get; set; }
    public string ClassifierName { get; set; } = string.Empty;
    public MessageKind MessageKind { get; set; }
    public ThreatType ThreatType { get; set; }
    public DangerLevel DangerLevel { get; set; }
    public LocationScope LocationScope { get; set; }
    public string? LocationName { get; set; }
    public string? RawLocation { get; set; }
    public double Confidence { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? RawJson { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? Error { get; set; }
}
