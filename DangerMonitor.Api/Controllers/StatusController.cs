using DangerMonitor.Api.Api;
using DangerMonitor.Api.Domain;
using DangerMonitor.Api.Persistence;
using DangerMonitor.Api.State;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DangerMonitor.Api.Controllers;

/// <summary>
/// Public JSON endpoints for current status, history, messages, and health.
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
    /// Gets the current danger level for all monitored threat types.
    /// </summary>
    /// <remarks>
    /// Public endpoint. No authentication is required.
    /// </remarks>
    [HttpGet("status")]
    [EndpointSummary("Current danger status")]
    [EndpointDescription("Returns the aggregate status plus separate drone and missile threat states.")]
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
    /// Gets recent danger state transitions.
    /// </summary>
    /// <param name="limit">Maximum number of records to return. Values are clamped to the range 1-500.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    /// <remarks>
    /// Public endpoint. No authentication is required.
    /// </remarks>
    [HttpGet("history")]
    [EndpointSummary("Recent status history")]
    [EndpointDescription("Returns recent persisted danger level changes, ordered newest first. The limit query parameter is clamped between 1 and 500.")]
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
    /// Gets recently ingested Telegram messages and their classifications.
    /// </summary>
    /// <param name="limit">Maximum number of records to return. Values are clamped to the range 1-500.</param>
    /// <param name="cancellationToken">Request cancellation token.</param>
    /// <remarks>
    /// Public endpoint. No authentication is required.
    /// </remarks>
    [HttpGet("messages")]
    [EndpointSummary("Recent Telegram messages")]
    [EndpointDescription("Returns recent stored Telegram messages, including raw and cleaned text and classifier outputs. The limit query parameter is clamped between 1 and 500.")]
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
    /// Gets basic health and configuration status.
    /// </summary>
    /// <remarks>
    /// Public endpoint. No authentication is required.
    /// </remarks>
    [HttpGet("health")]
    [EndpointSummary("Service health")]
    [EndpointDescription("Checks database connectivity and reports whether Telegram listener and LLM classification are configured.")]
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
