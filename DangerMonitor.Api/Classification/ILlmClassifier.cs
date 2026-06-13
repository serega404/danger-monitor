using DangerMonitor.Api.Domain;

namespace DangerMonitor.Api.Classification;

public interface ILlmClassifier
{
    Task<ClassificationResult?> ClassifyAsync(string text, CancellationToken cancellationToken);
}
