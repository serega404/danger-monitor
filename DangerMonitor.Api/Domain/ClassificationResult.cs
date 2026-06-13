namespace DangerMonitor.Api.Domain;

public sealed record ClassificationResult
{
    public MessageKind MessageKind { get; init; } = MessageKind.Unknown;
    public ThreatType ThreatType { get; init; } = ThreatType.Unknown;
    public DangerLevel DangerLevel { get; init; } = DangerLevel.Unknown;
    public LocationScope LocationScope { get; init; } = LocationScope.Unknown;
    public string? LocationName { get; init; }
    public string? RawLocation { get; init; }
    public double Confidence { get; init; }
    public string Reason { get; init; } = string.Empty;
    public string? RawJson { get; init; }
    public string? Error { get; init; }
}
