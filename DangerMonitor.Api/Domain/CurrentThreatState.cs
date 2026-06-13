namespace DangerMonitor.Api.Domain;

public sealed record ThreatStateSnapshot
{
    public ThreatType ThreatType { get; init; }
    public DangerLevel DangerLevel { get; init; } = DangerLevel.Clear;
    public LocationScope LocationScope { get; init; } = LocationScope.Unknown;
    public string? LocationName { get; init; }
    public string? RawLocation { get; init; }
    public DateTimeOffset? UpdatedAt { get; init; }
    public string? SourceChannel { get; init; }
    public long? SourceMessageId { get; init; }
    public double Confidence { get; init; } = 1.0;
    public string Reason { get; init; } = string.Empty;
    public bool IsStale { get; init; }
}

public sealed record CurrentThreatState
{
    public ThreatStateSnapshot DroneState { get; init; } = new() { ThreatType = ThreatType.Drone };
    public ThreatStateSnapshot MissileState { get; init; } = new() { ThreatType = ThreatType.Missile };

    public DangerLevel OverallLevel =>
        (DangerLevel)Math.Max((int)DroneState.DangerLevel, (int)MissileState.DangerLevel);
}
