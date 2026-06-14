using DangerMonitor.Api.Domain;

namespace DangerMonitor.Api.Api;

/// <summary>
/// Location information extracted from a Telegram danger update.
/// </summary>
public sealed record LocationDto(
    LocationScope LocationScope,
    string? LocationName,
    string? RawLocation);

/// <summary>
/// Current state for one monitored threat category or the overall aggregate.
/// </summary>
public sealed record StatusPartDto(
    DangerLevel Level,
    int NumericLevel,
    bool Stale,
    DateTimeOffset? UpdatedAt,
    string Reason,
    LocationDto? Location,
    double Confidence);

/// <summary>
/// Current overall, drone, and missile danger state.
/// </summary>
public sealed record StatusResponse(
    StatusPartDto Overall,
    StatusPartDto Drone,
    StatusPartDto Missile);

/// <summary>
/// Recorded transition between two danger levels.
/// </summary>
public sealed record StateChangeResponse(
    long Id,
    DateTimeOffset AppliedAt,
    ThreatType ThreatType,
    DangerLevel PreviousLevel,
    DangerLevel NewLevel,
    string SourceClassifier,
    string Reason,
    long? TelegramMessageId);

/// <summary>
/// Classifier output associated with a stored Telegram message.
/// </summary>
public sealed record MessageClassificationResponse(
    string ClassifierName,
    MessageKind MessageKind,
    ThreatType ThreatType,
    DangerLevel DangerLevel,
    LocationScope LocationScope,
    string? LocationName,
    string? RawLocation,
    double Confidence,
    string Reason,
    string? Error);

/// <summary>
/// Stored Telegram message and all classifier decisions produced for it.
/// </summary>
public sealed record TelegramMessageResponse(
    long Id,
    string SourceChannel,
    long TelegramMessageId,
    DateTimeOffset TelegramDate,
    DateTimeOffset ReceivedAt,
    string RawText,
    string CleanText,
    string? MessageUrl,
    bool IsProcessed,
    IReadOnlyCollection<MessageClassificationResponse> Classifications);

/// <summary>
/// Basic service readiness and integration configuration state.
/// </summary>
public sealed record HealthResponse(
    string Status,
    string Database,
    string TelegramListener,
    string Llm,
    DateTimeOffset CheckedAt);
