using DangerMonitor.Api.Configuration;
using DangerMonitor.Api.Domain;
using DangerMonitor.Api.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DangerMonitor.Api.State;

public sealed class ThreatStateManager(
    DangerMonitorDbContext db,
    IOptions<ClassificationOptions> options) : IThreatStateManager
{
    public async Task ApplyAsync(TelegramMessageEntity message, ClassificationResultEntity result, CancellationToken cancellationToken)
    {
        if (result.MessageKind != MessageKind.StatusUpdate)
        {
            return;
        }

        foreach (var update in Expand(result))
        {
            var current = await db.CurrentStates.FindAsync([update.ThreatType], cancellationToken);
            if (current is null)
            {
                current = new CurrentStateEntity { ThreatType = update.ThreatType };
                db.CurrentStates.Add(current);
            }

            if (current.DangerLevel == update.Level &&
                current.LocationScope == result.LocationScope &&
                current.LocationName == result.LocationName)
            {
                current.UpdatedAt = DateTimeOffset.UtcNow;
                current.Confidence = result.Confidence;
                current.Reason = result.Reason;
                current.IsStale = false;
                continue;
            }

            db.StateChanges.Add(new StateChangeEntity
            {
                TelegramMessageId = message.Id,
                ThreatType = update.ThreatType,
                PreviousLevel = current.DangerLevel,
                NewLevel = update.Level,
                SourceClassifier = result.ClassifierName,
                Reason = result.Reason
            });

            current.DangerLevel = update.Level;
            current.LocationScope = result.LocationScope;
            current.LocationName = result.LocationName;
            current.RawLocation = result.RawLocation;
            current.UpdatedAt = DateTimeOffset.UtcNow;
            current.SourceChannel = message.SourceChannel;
            current.SourceMessageId = message.TelegramMessageId;
            current.Confidence = result.Confidence;
            current.Reason = result.Reason;
            current.IsStale = false;
        }
    }

    public async Task<CurrentThreatState> GetCurrentAsync(CancellationToken cancellationToken)
    {
        var rows = await db.CurrentStates.AsNoTracking().ToListAsync(cancellationToken);
        var drone = rows.FirstOrDefault(x => x.ThreatType == ThreatType.Drone) ?? new CurrentStateEntity { ThreatType = ThreatType.Drone };
        var missile = rows.FirstOrDefault(x => x.ThreatType == ThreatType.Missile) ?? new CurrentStateEntity { ThreatType = ThreatType.Missile };

        return new CurrentThreatState
        {
            DroneState = ToSnapshot(drone),
            MissileState = ToSnapshot(missile)
        };
    }

    private IEnumerable<(ThreatType ThreatType, DangerLevel Level)> Expand(ClassificationResultEntity result)
    {
        if (result.ThreatType == ThreatType.Drone)
        {
            yield return (ThreatType.Drone, result.DangerLevel);
            yield break;
        }

        if (result.ThreatType == ThreatType.Missile)
        {
            yield return (ThreatType.Missile, result.DangerLevel);
            yield break;
        }

        if (result.ThreatType == ThreatType.Mixed)
        {
            if (result.Reason.Contains("отбой ракет", StringComparison.OrdinalIgnoreCase) ||
                result.Reason.Contains("missile=clear", StringComparison.OrdinalIgnoreCase))
            {
                yield return (ThreatType.Missile, DangerLevel.Clear);
                yield return (ThreatType.Drone, result.DangerLevel);
            }
            else
            {
                yield return (ThreatType.Drone, result.DangerLevel);
                yield return (ThreatType.Missile, result.DangerLevel);
            }
        }
    }

    private ThreatStateSnapshot ToSnapshot(CurrentStateEntity entity)
    {
        return new ThreatStateSnapshot
        {
            ThreatType = entity.ThreatType,
            DangerLevel = entity.DangerLevel,
            LocationScope = entity.LocationScope,
            LocationName = entity.LocationName,
            RawLocation = entity.RawLocation,
            UpdatedAt = entity.UpdatedAt == DateTimeOffset.UnixEpoch ? null : entity.UpdatedAt,
            SourceChannel = entity.SourceChannel,
            SourceMessageId = entity.SourceMessageId,
            Confidence = ApplyConfidenceDecay(entity),
            Reason = entity.Reason,
            IsStale = IsStale(entity)
        };
    }

    private bool IsStale(CurrentStateEntity entity)
    {
        var ttl = entity.DangerLevel switch
        {
            DangerLevel.Attention => options.Value.AttentionTtlMinutes,
            DangerLevel.Danger => options.Value.DangerTtlMinutes,
            DangerLevel.Active => options.Value.ActiveTtlMinutes,
            _ => 0
        };

        return ttl > 0 && entity.UpdatedAt.AddMinutes(ttl) < DateTimeOffset.UtcNow;
    }

    private double ApplyConfidenceDecay(CurrentStateEntity entity)
    {
        return IsStale(entity) ? Math.Round(entity.Confidence * 0.5, 3) : entity.Confidence;
    }
}
