using System.Globalization;

namespace SynNB.Api.Services.Analysis;

// Analiz sonuçlarını sözlü özet cümlelerine dönüştürür ("Key findings").
// Cümleler her istekte güncel veriden ve seçili filtrelerden yeniden üretilir.
// Hangi testin p değerinin yazılacağına varsayım kontrolündeki öneri karar verir.

public record RankedTestType(int Rank, string TestType, double Mean);

public record KeyFinding(string Kind, string Text, bool? Significant);

public record KeyFindings(
    string Headline,
    string? BestTestType,
    double? BestMean,
    bool? BestIsSignificant,
    string Direction,
    string OmnibusTest,
    string PairwiseTest,
    int N,
    IReadOnlyList<RankedTestType> Ranking,
    IReadOnlyList<KeyFinding> Items);

public partial class ResearchAnalysisService
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static KeyFindings BuildKeyFindings(
        AnalysisOptions options,
        IReadOnlyList<DescriptiveRow> descriptives,
        IReadOnlyList<PairwiseRow> pairwise,
        IReadOnlyList<OmnibusRow> omnibus,
        AssumptionReport assumptions,
        OutlierReport outliers,
        IReadOnlyList<string> participants,
        Dictionary<(string, string, int), CellValue> lookup)
    {
        var accuracy = options.Metric == AnalysisMetric.Accuracy;
        var higherIsBetter = accuracy;
        var measure = accuracy ? "accuracy" : "reaction time";
        var direction = higherIsBetter ? "higher is better" : "lower (faster) is better";
        string Value(double v) => accuracy ? $"{v.ToString("0.0", Inv)}%" : $"{v.ToString("0", Inv)} ms";

        var items = new List<KeyFinding>();

        // Test türü sıralaması: bütün koşulları tamamlayan katılımcıların seviye ortalamaları.
        var complete = participants
            .Where(p => TestTypes.All.All(t => TestTypes.Levels.All(l => lookup.ContainsKey((p, t, l)))))
            .ToList();

        if (complete.Count < 2)
        {
            return new KeyFindings(
                "Not enough data yet to compare the test types.",
                null, null, null, direction, "", "", complete.Count,
                Array.Empty<RankedTestType>(),
                new[]
                {
                    new KeyFinding("data",
                        $"At least 2 participants who completed all 12 conditions are needed; currently {complete.Count}.",
                        null)
                });
        }

        var means = TestTypes.All
            .Select(t => (Type: t, Mean: complete.Average(p => TestTypes.Levels.Average(l => lookup[(p, t, l)].Value))))
            .ToList();

        var ordered = (higherIsBetter ? means.OrderByDescending(m => m.Mean) : means.OrderBy(m => m.Mean)).ToList();
        var ranking = ordered.Select((m, i) => new RankedTestType(i + 1, m.Type, m.Mean)).ToList();
        var best = ordered[0];

        // Hangi test raporlanmalı? Varsayım kontrolünün önerisi.
        var typeCheck = assumptions.Omnibus.FirstOrDefault(o => o.Scope == "test-types");
        var typeOmnibus = omnibus.First(o => o.Scope == "test-types");
        var useFriedman = typeCheck == null || typeCheck.Recommended.StartsWith("Friedman", StringComparison.Ordinal);
        var useGg = typeCheck?.Recommended.Contains("Greenhouse", StringComparison.Ordinal) == true;

        var (omnibusName, omnibusP, omnibusStat) = OmnibusSummary(typeOmnibus, typeCheck, useFriedman, useGg);
        var pairwiseName = useFriedman ? "Wilcoxon signed-rank" : "paired t-test";
        var omnibusSignificant = omnibusP.HasValue ? omnibusP < options.Alpha : (bool?)null;

        var others = JoinAnd(ordered.Skip(1).Select(m => $"{m.Type} ({Value(m.Mean)})").ToList());
        items.Add(new KeyFinding("summary",
            $"On the current data, {best.Type} gave the {(accuracy ? "highest accuracy" : "fastest reaction time")} (mean {Value(best.Mean)}, " +
            $"mean of the three levels, N = {complete.Count}). It is followed by {others}.",
            null));

        items.Add(new KeyFinding("omnibus",
            omnibusSignificant == true
                ? $"The test types differ significantly ({omnibusName}: {omnibusStat})."
                : $"The difference between the test types is not statistically significant ({omnibusName}: {omnibusStat}).",
            omnibusSignificant));

        // En iyi test türü ile diğerlerinin ikili karşılaştırmaları (Bonferroni düzeltmeli).
        var bestRows = pairwise
            .Where(r => r.Scope == "test-types" && (r.ConditionA == best.Type || r.ConditionB == best.Type))
            .Select(r => (Other: r.ConditionA == best.Type ? r.ConditionB : r.ConditionA,
                          Result: useFriedman ? r.Wilcoxon : r.TTest))
            .ToList();

        var beaten = bestRows.Where(r => r.Result.Significant == true).ToList();
        var notBeaten = bestRows.Where(r => r.Result.Significant != true).ToList();
        string List(IEnumerable<(string Other, SignificanceResult Result)> rows) =>
            JoinAnd(rows.Select(r => $"{r.Other} ({Pv(r.Result.PBonferroni)})").ToList());
        var better = accuracy ? "more accurate" : "faster";

        bool? bestSupported = omnibusSignificant == true && bestRows.Count > 0 && notBeaten.Count == 0;

        if (omnibusSignificant == true && bestRows.Count > 0)
        {
            var text = beaten.Count == bestRows.Count
                ? $"{best.Type} was significantly {better} than all other test types: {List(beaten)}."
                : beaten.Count == 0
                    ? $"After Bonferroni correction, {best.Type} was not significantly different from any other test type: {List(notBeaten)}."
                    : $"{best.Type} was significantly {better} than {List(beaten)}, but not significantly different from {List(notBeaten)}.";
            items.Add(new KeyFinding("pairwise", $"{text} ({pairwiseName}, Bonferroni-corrected p.)",
                beaten.Count == bestRows.Count ? true : beaten.Count == 0 ? false : null));
        }

        // Seviye bazında en iyi test türü (betimsel).
        var perLevel = TestTypes.Levels
            .Select(level =>
            {
                var rows = descriptives.Where(d => d.NBackLevel == level && d.Mean.HasValue).ToList();
                if (rows.Count == 0) return null;
                var top = higherIsBetter ? rows.MaxBy(d => d.Mean!.Value)! : rows.MinBy(d => d.Mean!.Value)!;
                var levelCheck = assumptions.Omnibus.FirstOrDefault(o => o.Scope == "level" && o.NBackLevel == level);
                var levelOmnibus = omnibus.First(o => o.Scope == "level" && o.NBackLevel == level);
                var (_, p, _) = OmnibusSummary(levelOmnibus, levelCheck,
                    levelCheck == null || levelCheck.Recommended.StartsWith("Friedman", StringComparison.Ordinal),
                    levelCheck?.Recommended.Contains("Greenhouse", StringComparison.Ordinal) == true);
                var sig = p.HasValue ? (p < options.Alpha ? "significant" : "n.s.") : "n/a";
                return $"{level}-Back: {top.TestType} ({Value(top.Mean!.Value)}; difference {sig}, {Pv(p)})";
            })
            .Where(s => s != null)
            .ToList();

        if (perLevel.Count > 0)
        {
            items.Add(new KeyFinding("levels-best", "Best test type at each level: " + string.Join("; ", perLevel) + ".", null));
        }

        // N-Back seviyesinin etkisi.
        var levelsCheck = assumptions.Omnibus.FirstOrDefault(o => o.Scope == "levels");
        var levelsOmnibus = omnibus.First(o => o.Scope == "levels");
        var levelsFriedman = levelsCheck == null || levelsCheck.Recommended.StartsWith("Friedman", StringComparison.Ordinal);
        var (levelsName, levelsP, levelsStat) = OmnibusSummary(levelsOmnibus, levelsCheck, levelsFriedman,
            levelsCheck?.Recommended.Contains("Greenhouse", StringComparison.Ordinal) == true);
        var levelMeans = TestTypes.Levels
            .Select(l => complete.Average(p => TestTypes.All.Average(t => lookup[(p, t, l)].Value)))
            .ToList();
        var change = accuracy
            ? (levelMeans[2] < levelMeans[0] ? "decreased" : "increased")
            : (levelMeans[2] > levelMeans[0] ? "increased" : "decreased");
        var levelsSignificant = levelsP.HasValue ? levelsP < options.Alpha : (bool?)null;
        items.Add(new KeyFinding("levels",
            $"{char.ToUpper(measure[0])}{measure[1..]} {change} from {Value(levelMeans[0])} at 1-Back to " +
            $"{Value(levelMeans[1])} at 2-Back and {Value(levelMeans[2])} at 3-Back " +
            (levelsSignificant == true ? "(significant, " : "(not significant, ") + $"{levelsName}: {levelsStat}).",
            levelsSignificant));

        // Yorum için uyarılar.
        var cautions = new List<string>();
        if (complete.Count < 15)
        {
            cautions.Add($"the sample is small (N = {complete.Count})");
        }

        var grubbs = outliers.Flagged.Count(o => o.GrubbsFlag);
        if (grubbs > 0)
        {
            cautions.Add($"{grubbs} value(s) were flagged as outliers by the Grubbs test and are still included");
        }

        if (cautions.Count > 0)
        {
            items.Add(new KeyFinding("caution",
                "Interpret with care: " + string.Join("; ", cautions) + ". See the Outliers tab.", null));
        }

        var headline = bestSupported == true
            ? $"Best test type on the current data: {best.Type} (statistically supported)."
            : omnibusSignificant == true
                ? $"Best test type on the current data: {best.Type} (best mean, but not significantly better than every other type)."
                : $"Best mean on the current data: {best.Type} (the difference between test types is not statistically significant).";

        return new KeyFindings(
            headline,
            best.Type,
            best.Mean,
            bestSupported,
            direction,
            omnibusName,
            pairwiseName,
            complete.Count,
            ranking,
            items);
    }

    private static (string Name, double? P, string Stat) OmnibusSummary(
        OmnibusRow row, OmnibusCheck? check, bool useFriedman, bool useGg)
    {
        if (useFriedman)
        {
            var f = row.Friedman;
            return ("Friedman test", f.PValue,
                $"χ²({f.Df}) = {Num(f.ChiSquare, "0.00")}, {Pv(f.PValue)}, Kendall's W = {Num(f.KendallW, "0.00")}, N = {row.N}");
        }

        var a = row.Anova;
        if (useGg && check != null)
        {
            var eps = check.Sphericity.GreenhouseGeisserEpsilon;
            return ("RM-ANOVA, Greenhouse-Geisser", check.GreenhouseGeisserP,
                $"F({a.DfNum}, {a.DfDen}) = {Num(a.F, "0.00")}, ε = {Num(eps, "0.00")}, {Pv(check.GreenhouseGeisserP)}, " +
                $"partial η² = {Num(a.PartialEtaSquared, "0.00")}, N = {row.N}");
        }

        return ("RM-ANOVA", a.PValue,
            $"F({a.DfNum}, {a.DfDen}) = {Num(a.F, "0.00")}, {Pv(a.PValue)}, partial η² = {Num(a.PartialEtaSquared, "0.00")}, N = {row.N}");
    }

    private static string JoinAnd(IReadOnlyList<string> parts) => parts.Count switch
    {
        0 => "",
        1 => parts[0],
        _ => string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1]
    };

    private static string Num(double? value, string format) => value?.ToString(format, Inv) ?? "n/a";
}
