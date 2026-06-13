using DangerMonitor.Api.Classification;
using DangerMonitor.Api.Configuration;
using DangerMonitor.Api.Domain;
using DangerMonitor.Api.Persistence;
using DangerMonitor.Api.State;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DangerMonitor.Api.Processing;

public sealed class MessageProcessingService(
    DangerMonitorDbContext db,
    AlgorithmicClassifier algorithmicClassifier,
    ILlmClassifier llmClassifier,
    IThreatStateManager stateManager,
    IOptions<ClassificationOptions> classificationOptions,
    ILogger<MessageProcessingService> logger)
{
    public async Task<TelegramMessageEntity> ProcessAsync(IncomingTelegramMessage incoming, CancellationToken cancellationToken)
    {
        var existing = await db.TelegramMessages
            .Include(x => x.Classifications)
            .FirstOrDefaultAsync(x => x.SourceChannel == incoming.SourceChannel && x.TelegramMessageId == incoming.TelegramMessageId, cancellationToken);

        if (existing is not null)
        {
            return existing;
        }

        var cleanText = algorithmicClassifier.CleanText(incoming.RawText);
        var message = new TelegramMessageEntity
        {
            SourceChannel = incoming.SourceChannel,
            TelegramMessageId = incoming.TelegramMessageId,
            TelegramDate = incoming.TelegramDate,
            ReceivedAt = DateTimeOffset.UtcNow,
            RawText = incoming.RawText,
            CleanText = cleanText,
            MessageUrl = incoming.MessageUrl
        };

        db.TelegramMessages.Add(message);
        await db.SaveChangesAsync(cancellationToken);

        var algorithmic = ToEntity(message.Id, "algorithmic", algorithmicClassifier.Classify(incoming.RawText));
        db.ClassificationResults.Add(algorithmic);
        await db.SaveChangesAsync(cancellationToken);

        ClassificationResultEntity? llm = null;
        var llmResult = await llmClassifier.ClassifyAsync(cleanText, cancellationToken);
        if (llmResult is not null)
        {
            llm = ToEntity(message.Id, "llm", llmResult);
            db.ClassificationResults.Add(llm);
            await db.SaveChangesAsync(cancellationToken);
            AddDisagreementIfNeeded(message.Id, algorithmic, llm);
        }

        var selected = SelectResult(algorithmic, llm);
        await stateManager.ApplyAsync(message, selected, cancellationToken);

        message.IsProcessed = true;
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Processed Telegram message {Channel}/{MessageId}", message.SourceChannel, message.TelegramMessageId);
        return message;
    }

    private ClassificationResultEntity SelectResult(ClassificationResultEntity algorithmic, ClassificationResultEntity? llm)
    {
        if (llm is null)
        {
            return algorithmic;
        }

        var threshold = classificationOptions.Value.ConfidenceThresholdForFallback;
        return (algorithmic.ThreatType == ThreatType.Unknown || algorithmic.DangerLevel == DangerLevel.Unknown || algorithmic.Confidence < threshold) &&
               llm.Error is null &&
               llm.Confidence >= threshold
            ? llm
            : algorithmic;
    }

    private void AddDisagreementIfNeeded(long messageId, ClassificationResultEntity algorithmic, ClassificationResultEntity llm)
    {
        var differences = new List<string>();
        if (algorithmic.MessageKind != llm.MessageKind) differences.Add($"kind {algorithmic.MessageKind} != {llm.MessageKind}");
        if (algorithmic.ThreatType != llm.ThreatType) differences.Add($"threat {algorithmic.ThreatType} != {llm.ThreatType}");
        if (algorithmic.DangerLevel != llm.DangerLevel) differences.Add($"level {algorithmic.DangerLevel} != {llm.DangerLevel}");
        if (algorithmic.LocationScope != llm.LocationScope) differences.Add($"location {algorithmic.LocationScope} != {llm.LocationScope}");

        if (differences.Count == 0)
        {
            return;
        }

        db.ClassifierDisagreements.Add(new ClassifierDisagreementEntity
        {
            TelegramMessageId = messageId,
            AlgorithmicResultId = algorithmic.Id,
            LlmResultId = llm.Id,
            DifferenceSummary = string.Join("; ", differences)
        });
    }

    private static ClassificationResultEntity ToEntity(long messageId, string classifierName, ClassificationResult result) => new()
    {
        TelegramMessageId = messageId,
        ClassifierName = classifierName,
        MessageKind = result.MessageKind,
        ThreatType = result.ThreatType,
        DangerLevel = result.DangerLevel,
        LocationScope = result.LocationScope,
        LocationName = result.LocationName,
        RawLocation = result.RawLocation,
        Confidence = result.Confidence,
        Reason = result.Reason,
        RawJson = result.RawJson,
        Error = result.Error
    };
}
