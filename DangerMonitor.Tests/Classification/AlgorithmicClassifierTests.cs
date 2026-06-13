using System.Text.Json;
using System.Text.Json.Serialization;
using DangerMonitor.Api.Classification;
using DangerMonitor.Api.Domain;

namespace DangerMonitor.Tests.Classification;

public sealed class AlgorithmicClassifierTests
{
    public static IEnumerable<object[]> Samples()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "fixtures", "radar_tgn_samples.json");
        var json = File.ReadAllText(path);
        var samples = JsonSerializer.Deserialize<List<ClassifierSample>>(json, JsonOptions)!;

        foreach (var sample in samples)
        {
            yield return [sample];
        }
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public void Classify_MatchesFixtureSamples(ClassifierSample sample)
    {
        var classifier = new AlgorithmicClassifier();

        var result = classifier.Classify(sample.RawText);

        Assert.Equal(sample.Expected.MessageKind, result.MessageKind);
        Assert.Equal(sample.Expected.ThreatType, result.ThreatType);
        Assert.Equal(sample.Expected.DangerLevel, result.DangerLevel);
        Assert.Equal(sample.Expected.LocationScope, result.LocationScope);
        Assert.Equal(sample.Expected.LocationName, result.LocationName);
        Assert.Equal(sample.Expected.RawLocation, result.RawLocation);
        Assert.InRange(result.Confidence, 0.5, 1.0);
        Assert.False(string.IsNullOrWhiteSpace(result.Reason));
    }

    [Fact]
    public void CleanText_RemovesPromoTailButKeepsUsefulPrefix()
    {
        var classifier = new AlgorithmicClassifier();

        var clean = classifier.CleanText("Таганрог опасность по БПЛА\nРадар Таганрог\nTelegram - https://t.me/radar_tgn");

        Assert.Equal("Таганрог опасность по БПЛА", clean);
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) }
    };

    public sealed record ClassifierSample(string RawText, ExpectedClassification Expected);

    public sealed record ExpectedClassification(
        MessageKind MessageKind,
        ThreatType ThreatType,
        DangerLevel DangerLevel,
        LocationScope LocationScope,
        string? LocationName,
        string? RawLocation);
}
