using DangerMonitor.Api.Api;
using DangerMonitor.Api.Domain;
using DangerMonitor.Api.Persistence;
using DangerMonitor.Api.State;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DangerMonitor.Api.Controllers;

[ApiController]
[Route("api")]
public sealed class StatusController(
    IThreatStateManager stateManager,
    DangerMonitorDbContext db,
    IConfiguration configuration) : ControllerBase
{
    [HttpGet("status")]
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

    [HttpGet("history")]
    public async Task<object> History([FromQuery] int limit = 100, CancellationToken cancellationToken = default)
    {
        limit = Math.Clamp(limit, 1, 500);
        return await db.StateChanges
            .AsNoTracking()
            .OrderByDescending(x => x.AppliedAt)
            .Take(limit)
            .Select(x => new
            {
                x.Id,
                x.AppliedAt,
                x.ThreatType,
                x.PreviousLevel,
                x.NewLevel,
                x.SourceClassifier,
                x.Reason,
                x.TelegramMessageId
            })
            .ToListAsync(cancellationToken);
    }

    [HttpGet("messages")]
    public async Task<object> Messages([FromQuery] int limit = 100, CancellationToken cancellationToken = default)
    {
        limit = Math.Clamp(limit, 1, 500);
        return await db.TelegramMessages
            .AsNoTracking()
            .Include(x => x.Classifications)
            .OrderByDescending(x => x.TelegramDate)
            .Take(limit)
            .Select(x => new
            {
                x.Id,
                x.SourceChannel,
                x.TelegramMessageId,
                x.TelegramDate,
                x.ReceivedAt,
                x.RawText,
                x.CleanText,
                x.MessageUrl,
                x.IsProcessed,
                Classifications = x.Classifications.Select(c => new
                {
                    c.ClassifierName,
                    c.MessageKind,
                    c.ThreatType,
                    c.DangerLevel,
                    c.LocationScope,
                    c.LocationName,
                    c.RawLocation,
                    c.Confidence,
                    c.Reason,
                    c.Error
                })
            })
            .ToListAsync(cancellationToken);
    }

    [HttpGet("health")]
    public async Task<object> Health(CancellationToken cancellationToken)
    {
        var dbOk = await db.Database.CanConnectAsync(cancellationToken);
        var telegramConfigured =
            configuration.GetValue<int>("Telegram:ApiId") != 0 &&
            !string.IsNullOrWhiteSpace(configuration.GetValue<string>("Telegram:ApiHash")) &&
            configuration.GetSection("Telegram:Channels").Get<string[]>()?.Length > 0;

        return new
        {
            status = dbOk ? "ok" : "degraded",
            database = dbOk ? "ok" : "unavailable",
            telegram_listener = telegramConfigured ? "configured" : "disabled",
            llm = configuration.GetValue<bool>("Llm:Enabled") ? "enabled" : "disabled",
            checked_at = DateTimeOffset.UtcNow
        };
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
