using DangerMonitor.Api.Domain;

namespace DangerMonitor.Api.Classification;

public interface IMessageClassifier
{
    ClassificationResult Classify(string rawText);
}
