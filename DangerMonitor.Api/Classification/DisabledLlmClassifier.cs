using DangerMonitor.Api.Domain;

namespace DangerMonitor.Api.Classification;

public sealed class DisabledLlmClassifier : ILlmClassifier
{
    public Task<ClassificationResult?> ClassifyAsync(string text, CancellationToken cancellationToken) =>
        Task.FromResult<ClassificationResult?>(null);
}
