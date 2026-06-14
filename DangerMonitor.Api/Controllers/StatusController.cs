using DangerMonitor.Api.Api;
using DangerMonitor.Api.Domain;
using DangerMonitor.Api.Persistence;
using DangerMonitor.Api.State;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DangerMonitor.Api.Controllers;

/// <summary>
/// Публичные JSON endpoints текущего статуса, истории, сообщений и health-check.
/// </summary>
[ApiController]
[Route("api")]
[Produces("application/json")]
public sealed class StatusController(
    IThreatStateManager stateManager,
    DangerMonitorDbContext db,
    IConfiguration configuration) : ControllerBase
{
    /// <summary>
    /// Возвращает текущий уровень опасности по всем отслеживаемым типам угроз.
    /// </summary>
    /// <remarks>
    /// Публичный endpoint. Аутентификация не требуется.
    /// </remarks>
    [HttpGet("status")]
    [EndpointSummary("Текущий статус опасности")]
    [EndpointDescription("Возвращает общий статус, а также отдельные состояния угрозы БПЛА и ракетной угрозы.")]
    [ProducesResponseType<StatusResponse>(StatusCodes.Status200OK)]
    public async Task<StatusResponse> Status(CancellationToken cancellationToken)
    {
        var state = await stateManager.GetCurrentAsync(cancellationToken);
        var overall = state.OverallLevel;
        var source = (int)state.DroneState.DangerLevel >= (int)state.MissileState.DangerLevel
            ? state.DroneState
            : state.MissileState;

        return new StatusResponse(
            new StatusPartDto(overall, (int)overall, source.IsStale, source.UpdatedAt, source.Reason, null, source.Confidence),
            ToDto(state.DroneState),
            ToDto(state.MissileState));
    }

    /// <summary>
    /// Возвращает последние изменения состояния опасности.
    /// </summary>
    /// <param name="limit">Максимальное число записей в ответе. Значение ограничивается диапазоном 1-500.</param>
    /// <param name="cancellationToken">Токен отмены запроса.</param>
    /// <remarks>
    /// Публичный endpoint. Аутентификация не требуется.
    /// </remarks>
    [HttpGet("history")]
    [EndpointSummary("Последняя история статусов")]
    [EndpointDescription("Возвращает последние сохраненные изменения уровней опасности, отсортированные от новых к старым. Параметр limit ограничивается диапазоном 1-500.")]
    [ProducesResponseType<IReadOnlyCollection<StateChangeResponse>>(StatusCodes.Status200OK)]
    public async Task<IReadOnlyCollection<StateChangeResponse>> History([FromQuery] int limit = 100, CancellationToken cancellationToken = default)
    {
        limit = Math.Clamp(limit, 1, 500);
        return await db.StateChanges
            .AsNoTracking()
            .OrderByDescending(x => x.AppliedAt)
            .Take(limit)
            .Select(x => new StateChangeResponse(
                x.Id,
                x.AppliedAt,
                x.ThreatType,
                x.PreviousLevel,
                x.NewLevel,
                x.SourceClassifier,
                x.Reason,
                x.TelegramMessageId))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Возвращает последние загруженные Telegram-сообщения и их классификации.
    /// </summary>
    /// <param name="limit">Максимальное число записей в ответе. Значение ограничивается диапазоном 1-500.</param>
    /// <param name="cancellationToken">Токен отмены запроса.</param>
    /// <remarks>
    /// Публичный endpoint. Аутентификация не требуется.
    /// </remarks>
    [HttpGet("messages")]
    [EndpointSummary("Последние Telegram-сообщения")]
    [EndpointDescription("Возвращает последние сохраненные Telegram-сообщения: исходный и очищенный текст, а также результаты классификаторов. Параметр limit ограничивается диапазоном 1-500.")]
    [ProducesResponseType<IReadOnlyCollection<TelegramMessageResponse>>(StatusCodes.Status200OK)]
    public async Task<IReadOnlyCollection<TelegramMessageResponse>> Messages([FromQuery] int limit = 100, CancellationToken cancellationToken = default)
    {
        limit = Math.Clamp(limit, 1, 500);
        return await db.TelegramMessages
            .AsNoTracking()
            .Include(x => x.Classifications)
            .OrderByDescending(x => x.TelegramDate)
            .Take(limit)
            .Select(x => new TelegramMessageResponse(
                x.Id,
                x.SourceChannel,
                x.TelegramMessageId,
                x.TelegramDate,
                x.ReceivedAt,
                x.RawText,
                x.CleanText,
                x.MessageUrl,
                x.IsProcessed,
                x.Classifications.Select(c => new MessageClassificationResponse(
                    c.ClassifierName,
                    c.MessageKind,
                    c.ThreatType,
                    c.DangerLevel,
                    c.LocationScope,
                    c.LocationName,
                    c.RawLocation,
                    c.Confidence,
                    c.Reason,
                    c.Error)).ToList()))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Возвращает базовое состояние сервиса и конфигурации интеграций.
    /// </summary>
    /// <remarks>
    /// Публичный endpoint. Аутентификация не требуется.
    /// </remarks>
    [HttpGet("health")]
    [EndpointSummary("Состояние сервиса")]
    [EndpointDescription("Проверяет подключение к базе данных и показывает, настроены ли Telegram listener и LLM-классификация.")]
    [ProducesResponseType<HealthResponse>(StatusCodes.Status200OK)]
    public async Task<HealthResponse> Health(CancellationToken cancellationToken)
    {
        var dbOk = await db.Database.CanConnectAsync(cancellationToken);
        var telegramConfigured =
            configuration.GetValue<int>("Telegram:ApiId") != 0 &&
            !string.IsNullOrWhiteSpace(configuration.GetValue<string>("Telegram:ApiHash")) &&
            configuration.GetSection("Telegram:Channels").Get<string[]>()?.Length > 0;

        return new HealthResponse(
            dbOk ? "ok" : "degraded",
            dbOk ? "ok" : "unavailable",
            telegramConfigured ? "configured" : "disabled",
            configuration.GetValue<bool>("Llm:Enabled") ? "enabled" : "disabled",
            DateTimeOffset.UtcNow);
    }

    private static StatusPartDto ToDto(ThreatStateSnapshot state) => new(
        state.DangerLevel,
        (int)state.DangerLevel,
        state.IsStale,
        state.UpdatedAt,
        state.Reason,
        new LocationDto(state.LocationScope, state.LocationName, state.RawLocation),
        state.Confidence);
}
