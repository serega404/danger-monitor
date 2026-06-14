using DangerMonitor.Api.Domain;

namespace DangerMonitor.Api.Api;

/// <summary>
/// Информация о локации, извлеченная из Telegram-сообщения об опасности.
/// </summary>
public sealed record LocationDto(
    LocationScope LocationScope,
    string? LocationName,
    string? RawLocation);

/// <summary>
/// Текущее состояние одной отслеживаемой категории угроз или общего агрегированного статуса.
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
/// Текущий общий статус опасности, статус БПЛА и статус ракетной угрозы.
/// </summary>
public sealed record StatusResponse(
    StatusPartDto Overall,
    StatusPartDto Drone,
    StatusPartDto Missile);

/// <summary>
/// Сохраненный переход между двумя уровнями опасности.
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
/// Результат классификатора, связанный с сохраненным Telegram-сообщением.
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
/// Сохраненное Telegram-сообщение и все решения классификаторов по нему.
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
/// Базовая готовность сервиса и состояние конфигурации интеграций.
/// </summary>
public sealed record HealthResponse(
    string Status,
    string Database,
    string TelegramListener,
    string Llm,
    DateTimeOffset CheckedAt);
