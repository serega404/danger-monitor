namespace DangerMonitor.Api.Persistence;

public sealed class ClassifierDisagreementEntity
{
    public long Id { get; set; }
    public long TelegramMessageId { get; set; }
    public TelegramMessageEntity? TelegramMessage { get; set; }
    public long AlgorithmicResultId { get; set; }
    public ClassificationResultEntity? AlgorithmicResult { get; set; }
    public long LlmResultId { get; set; }
    public ClassificationResultEntity? LlmResult { get; set; }
    public string DifferenceSummary { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public bool IsReviewed { get; set; }
}
