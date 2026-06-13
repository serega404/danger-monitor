namespace DangerMonitor.Api.Configuration;

public sealed class ClassificationOptions
{
    public double ConfidenceThresholdForFallback { get; set; } = 0.65;
    public int AttentionTtlMinutes { get; set; } = 180;
    public int DangerTtlMinutes { get; set; } = 360;
    public int ActiveTtlMinutes { get; set; } = 90;
}
