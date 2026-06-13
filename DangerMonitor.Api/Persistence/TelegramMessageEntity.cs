namespace DangerMonitor.Api.Persistence;

public sealed class TelegramMessageEntity
{
    public long Id { get; set; }
    public string SourceChannel { get; set; } = string.Empty;
    public long TelegramMessageId { get; set; }
    public DateTimeOffset TelegramDate { get; set; }
    public DateTimeOffset ReceivedAt { get; set; } = DateTimeOffset.UtcNow;
    public string RawText { get; set; } = string.Empty;
    public string CleanText { get; set; } = string.Empty;
    public string? MessageUrl { get; set; }
    public bool IsProcessed { get; set; }
    public List<ClassificationResultEntity> Classifications { get; set; } = [];
}
