namespace DangerMonitor.Api.Processing;

public sealed record IncomingTelegramMessage(
    string SourceChannel,
    long TelegramMessageId,
    DateTimeOffset TelegramDate,
    string RawText,
    string? MessageUrl);
