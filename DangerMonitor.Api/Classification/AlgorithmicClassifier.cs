using System.Text.RegularExpressions;
using DangerMonitor.Api.Domain;

namespace DangerMonitor.Api.Classification;

public sealed partial class AlgorithmicClassifier : IMessageClassifier
{
    public ClassificationResult Classify(string rawText)
    {
        var cleanText = CleanText(rawText);
        if (string.IsNullOrWhiteSpace(cleanText))
        {
            return new ClassificationResult
            {
                MessageKind = MessageKind.Promo,
                ThreatType = ThreatType.None,
                DangerLevel = DangerLevel.Clear,
                Confidence = 0.85,
                Reason = "message contains no useful text after promo cleanup"
            };
        }

        var normalized = Normalize(cleanText);
        var location = DetectLocation(cleanText, normalized);
        var kind = DetectKind(normalized);
        var threat = DetectThreatType(normalized);
        var level = DetectDangerLevel(normalized, threat, location.Scope);
        var confidence = ComputeConfidence(kind, threat, level, location.Scope, normalized);

        return new ClassificationResult
        {
            MessageKind = kind,
            ThreatType = threat,
            DangerLevel = kind == MessageKind.Report ? DangerLevel.Unknown : level,
            LocationScope = location.Scope,
            LocationName = location.Name,
            RawLocation = location.Raw,
            Confidence = confidence,
            Reason = BuildReason(kind, threat, kind == MessageKind.Report ? DangerLevel.Unknown : level, location.Scope, normalized)
        };
    }

    public string CleanText(string rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return string.Empty;
        }

        var lines = rawText.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var usefulLines = new List<string>();

        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                if (usefulLines.Count > 0)
                {
                    usefulLines.Add(string.Empty);
                }

                continue;
            }

            var normalized = Normalize(trimmed);
            if (PromoTailStart().IsMatch(normalized))
            {
                break;
            }

            usefulLines.Add(trimmed);
        }

        var joined = string.Join('\n', usefulLines).Trim();
        joined = UrlRegex().Replace(joined, string.Empty);
        joined = MultiSpaceRegex().Replace(joined, " ").Trim();
        return joined;
    }

    private static string Normalize(string text)
    {
        var normalized = text.ToLowerInvariant().Replace('ё', 'е');
        normalized = UrlRegex().Replace(normalized, " ");
        normalized = PunctuationRegex().Replace(normalized, " ");
        normalized = MultiSpaceRegex().Replace(normalized, " ").Trim();
        return normalized;
    }

    private static MessageKind DetectKind(string normalized)
    {
        if (ReportRegex().IsMatch(normalized))
        {
            return MessageKind.Report;
        }

        if (PromoOnlyRegex().IsMatch(normalized))
        {
            return MessageKind.Promo;
        }

        if (!HasAnyThreatMarker(normalized) && !HasLocationMarker(normalized))
        {
            return MessageKind.Noise;
        }

        return MessageKind.StatusUpdate;
    }

    private static ThreatType DetectThreatType(string normalized)
    {
        var hasDrone = DroneRegex().IsMatch(normalized);
        var hasMissile = MissileRegex().IsMatch(normalized);

        if (hasDrone && hasMissile)
        {
            return normalized.Contains("отбой ракетной опасности") && normalized.Contains("бпла сохраняется")
                ? ThreatType.Mixed
                : ThreatType.Mixed;
        }

        if (hasDrone)
        {
            return ThreatType.Drone;
        }

        if (hasMissile)
        {
            return ThreatType.Missile;
        }

        if (normalized.Contains("отбой"))
        {
            return ThreatType.Unknown;
        }

        if (ActiveRegex().IsMatch(normalized))
        {
            return ThreatType.Unknown;
        }

        return ThreatType.Unknown;
    }

    private static DangerLevel DetectDangerLevel(string normalized, ThreatType threat, LocationScope scope)
    {
        if (normalized.Contains("отбой") && AttentionRegex().IsMatch(normalized))
        {
            return DangerLevel.Attention;
        }

        if (normalized.Contains("отбой") &&
            !(normalized.Contains("сохраняется") || normalized.Contains("режим внимания") || normalized.Contains("переход на внимание")))
        {
            return DangerLevel.Clear;
        }

        if (ActiveRegex().IsMatch(normalized))
        {
            return DangerLevel.Active;
        }

        if (AttentionRegex().IsMatch(normalized))
        {
            return DangerLevel.Attention;
        }

        if (DangerRegex().IsMatch(normalized))
        {
            return scope == LocationScope.Region ? DangerLevel.Attention : DangerLevel.Danger;
        }

        if (threat is ThreatType.Drone or ThreatType.Missile or ThreatType.Mixed)
        {
            return scope == LocationScope.Region ? DangerLevel.Attention : DangerLevel.Danger;
        }

        return DangerLevel.Unknown;
    }

    private static LocationDetection DetectLocation(string cleanText, string normalized)
    {
        var parts = new List<string>();
        var scope = LocationScope.Unknown;
        string? name = null;

        var direction = DirectionRegex().Match(normalized);
        var taganrogMentionIsOnlyDirection = direction.Success && !normalized.Contains("таганрог приготовиться");

        if (normalized.Contains("таганрог") && !taganrogMentionIsOnlyDirection)
        {
            scope = LocationScope.City;
            name = "Таганрог";
            parts.Add("Таганрог");
        }

        if (normalized.Contains("неклиновский р-н") || normalized.Contains("неклиновский р н") || normalized.Contains("неклиновский район"))
        {
            if (scope == LocationScope.Unknown)
            {
                scope = LocationScope.District;
                name = "Неклиновский район";
            }

            parts.Add("Неклиновский район");
        }

        if (normalized.Contains("таганрогский залив") || Regex.IsMatch(normalized, @"\bзалив\b"))
        {
            if (scope == LocationScope.Unknown)
            {
                scope = LocationScope.Sea;
                name = "Таганрогский залив";
            }

            parts.Add("Таганрогский залив");
        }

        if (direction.Success)
        {
            if (scope == LocationScope.Unknown || !normalized.Contains("таганрог приготовиться"))
            {
                scope = LocationScope.Direction;
                name = "Таганрог";
            }

            parts.Add(RestoreDirection(direction.Value));
        }

        if (normalized.Contains("ростовская область"))
        {
            if (scope == LocationScope.Unknown)
            {
                scope = LocationScope.Region;
                name = "Ростовская область";
            }

            parts.Add("Ростовская область");
        }

        return new LocationDetection(scope, name, parts.Count == 0 ? null : string.Join(", ", parts.Distinct()));

        static string RestoreDirection(string value)
        {
            return value switch
            {
                var s when s.Contains("лнр") => "от ЛНР",
                var s when s.Contains("днр") => "от ДНР",
                var s when s.Contains("мариуп") => "от Мариуполя",
                var s when s.Contains("новоазов") => "от Новоазовска",
                var s when s.Contains("направлен") => s.Contains("в ") ? "в направление Таганрога" : "в направлении Таганрога",
                _ => value
            };
        }
    }

    private static double ComputeConfidence(MessageKind kind, ThreatType threat, DangerLevel level, LocationScope scope, string normalized)
    {
        if (kind is MessageKind.Report or MessageKind.Promo)
        {
            return 0.9;
        }

        var confidence = 0.55;
        if (threat != ThreatType.Unknown)
        {
            confidence += 0.15;
        }

        if (level != DangerLevel.Unknown)
        {
            confidence += 0.15;
        }

        if (scope != LocationScope.Unknown)
        {
            confidence += 0.1;
        }

        if (normalized.Contains("отбой") || ActiveRegex().IsMatch(normalized))
        {
            confidence += 0.05;
        }

        return Math.Min(confidence, 0.98);
    }

    private static string BuildReason(MessageKind kind, ThreatType threat, DangerLevel level, LocationScope scope, string normalized)
    {
        if (threat == ThreatType.Mixed && normalized.Contains("отбой ракет") && normalized.Contains("бпла") && normalized.Contains("сохраняется"))
        {
            return $"rule-based: kind={kind}, threat={threat}, level={level}, location={scope}; missile=clear, drone={level}";
        }

        return $"rule-based: kind={kind}, threat={threat}, level={level}, location={scope}";
    }

    private static bool HasAnyThreatMarker(string normalized) =>
        DroneRegex().IsMatch(normalized) ||
        MissileRegex().IsMatch(normalized) ||
        DangerRegex().IsMatch(normalized) ||
        AttentionRegex().IsMatch(normalized) ||
        ActiveRegex().IsMatch(normalized) ||
        normalized.Contains("отбой");

    private static bool HasLocationMarker(string normalized) =>
        normalized.Contains("таганрог") ||
        normalized.Contains("ростовская область") ||
        normalized.Contains("неклиновский") ||
        normalized.Contains("залив");

    private sealed record LocationDetection(LocationScope Scope, string? Name, string? Raw);

    [GeneratedRegex(@"https?://\S+|t\.me/\S+", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex UrlRegex();

    [GeneratedRegex(@"[^\p{L}\p{N}\s\-]+", RegexOptions.Compiled)]
    private static partial Regex PunctuationRegex();

    [GeneratedRegex(@"\s+", RegexOptions.Compiled)]
    private static partial Regex MultiSpaceRegex();

    [GeneratedRegex(@"^(радар таганрог|подписаться|telegram\s*-|max\s*-|официальные каналы)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex PromoTailStart();

    [GeneratedRegex(@"^(подписаться|официальные каналы|telegram|max|реклама)\b", RegexOptions.Compiled)]
    private static partial Regex PromoOnlyRegex();

    [GeneratedRegex(@"\b(бпла|беспилотн\w+|дрон\w*)\b", RegexOptions.Compiled)]
    private static partial Regex DroneRegex();

    [GeneratedRegex(@"\b(ракет\w+|ракета|ракеты)\b", RegexOptions.Compiled)]
    private static partial Regex MissileRegex();

    [GeneratedRegex(@"\b(внимание|режим внимания|переход на внимание)\b", RegexOptions.Compiled)]
    private static partial Regex AttentionRegex();

    [GeneratedRegex(@"\b(опасность|тревога|угроза применения|воздушная тревога)\b", RegexOptions.Compiled)]
    private static partial Regex DangerRegex();

    [GeneratedRegex(@"(летит в нашу сторону|в направлени[ея] таганрога|в сторону города|время подлета|работает пво|сбити[ея]|сбивают|фиксаци[ия]|еще цели по маршруту|таганрог приготовиться)", RegexOptions.Compiled)]
    private static partial Regex ActiveRegex();

    [GeneratedRegex(@"(от лнр|от днр|от мариупол\w+|от новоазовск\w+|в направлени[ея] таганрога)", RegexOptions.Compiled)]
    private static partial Regex DirectionRegex();

    [GeneratedRegex(@"(минувшей ночью|сегодня ночью|в ходе отражения|уничтожены бпла|информация о пострадавших|сообщает глава области|последств\w+|возгорани\w+|ликвидаци\w+)", RegexOptions.Compiled)]
    private static partial Regex ReportRegex();
}
