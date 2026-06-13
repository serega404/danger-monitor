using DangerMonitor.Api.Domain;
using DangerMonitor.Api.Persistence;

namespace DangerMonitor.Api.State;

public interface IThreatStateManager
{
    Task ApplyAsync(TelegramMessageEntity message, ClassificationResultEntity result, CancellationToken cancellationToken);
    Task<CurrentThreatState> GetCurrentAsync(CancellationToken cancellationToken);
}
