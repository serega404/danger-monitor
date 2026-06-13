using DangerMonitor.Api.Domain;

namespace DangerMonitor.Api.Persistence;

public sealed class CurrentStateEntity
{
    public ThreatType ThreatType { get; set; }
    public DangerLevel DangerLevel { get; set; } = DangerLevel.Clear;
    public LocationScope LocationScope { get; set; } = LocationScope.Unknown;
    public string? LocationName { get; set; }
    public string? RawLocation { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? SourceChannel { get; set; }
    public long? SourceMessageId { get; set; }
    public double Confidence { get; set; } = 1.0;
    public string Reason { get; set; } = string.Empty;
    public bool IsStale { get; set; }
}
