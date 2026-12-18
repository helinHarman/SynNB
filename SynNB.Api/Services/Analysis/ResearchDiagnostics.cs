using SynNB.Api.Services.Statistics;

namespace SynNB.Api.Services.Analysis;

// Varsayım kontrolleri, test önerileri ve aykırı değer tespiti.
// Aykırı değerler yalnızca işaretlenir; analizden otomatik olarak çıkarılmaz.

public record ComparisonSet(
    string Scope,
    int? NBackLevel,
    string Label,
    List<(string Label, (string, int)[] Cells)> Conditions);

public record Warning(string Severity, string Message);

public record ConditionCheck(
    int NBackLevel,
    string TestType,
    int N,
    double? ShapiroW,
    double? ShapiroP,
    bool? Normal,
    double? Skewness,
    double? CeilingPercent,
    double? FloorPercent);

public record PairwiseCheck(
    string Scope,
    int? NBackLevel,
    string ConditionA,
    string ConditionB,
    int N,
    double? ShapiroW,
    double? ShapiroP,
    bool? DifferencesNormal,
    int ZeroDifferences,
    string Recommended,
    IReadOnlyList<string> Reasons);

public record OmnibusCheck(
    string Scope,
    int? NBackLevel,
    string Label,
    int N,
    double? MinConditionShapiroP,
    string? LeastNormalCondition,
    SphericityResult Sphericity,
    bool? SphericityMet,
    double? GreenhouseGeisserP,
    string Recommended,
    IReadOnlyList<string> Reasons);

public record AssumptionReport(
    double Alpha,
    IReadOnlyList<Warning> Warnings,
    IReadOnlyList<ConditionCheck> Conditions,
    IReadOnlyList<PairwiseCheck> Pairwise,
    IReadOnlyList<OmnibusCheck> Omnibus);

public record UnivariateOutlier(
    string ParticipantCode,
    int NBackLevel,
    string TestType,
    double Value,
    double ZScore,
    bool ZFlag,
    bool GrubbsFlag,
    double? GrubbsG,
    double? GrubbsCritical,
    bool BoxPlotFlag);

public record ConditionOutlierSummary(
    int NBackLevel,
    string TestType,
    int N,
    double? MaxAbsZ,
    double? MaxPossibleZ,
    int ZFlags,
    int GrubbsFlags,
    int BoxPlotFlags);

public record MahalanobisRow(
    string ParticipantCode,
    double DSquared,
    double PValue,
    bool Flag);

public record MahalanobisSet(
    string Label,
    IReadOnlyList<string> Variables,
    int N,
    int Df,
    double CriticalValue,
    bool Computed,
    string? Message,
    IReadOnlyList<MahalanobisRow> Rows);

public record OutlierReport(
    double ZThreshold,
    double GrubbsAlpha,
    double MahalanobisAlpha,
    IReadOnlyList<UnivariateOutlier> Flagged,
    IReadOnlyList<ConditionOutlierSummary> Conditions,
    IReadOnlyList<MahalanobisSet> Multivariate,
    IReadOnlyList<string> Notes);

public partial class ResearchAnalysisService
{
    private static string Pv(double? p) =>
        p == null ? "p = n/a" : p < 0.001 ? "p < .001" : "p = " + p.Value.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);

    // Tabachnick & Fidell: |z| > 3.29 (p < .001, iki yönlü).
    private const double ZThreshold = 3.29;
    private const double GrubbsAlpha = 0.05;
    private const double MahalanobisAlpha = 0.001;
    private const int SmallSample = 10;

    private static (List<string> Participants, double[,] Matrix) CompleteMatrix(
        List<(string Label, (string, int)[] Cells)> conditions,
        List<string> participants,
        Dictionary<(string, string, int), CellValue> lookup)
    {
        var rows = new List<(string Code, double[] Values)>();
        foreach (var p in participants)
        {
            var values = conditions.Select(c => ConditionValue(p, c.Cells, lookup)).ToArray();
            if (values.All(v => v.HasValue))
            {
                rows.Add((p, values.Select(v => v!.Value).ToArray()));
            }
        }

        var matrix = new double[rows.Count, conditions.Count];
        for (var i = 0; i < rows.Count; i++)
            for (var j = 0; j < conditions.Count; j++)
                matrix[i, j] = rows[i].Values[j];

        return (rows.Select(r => r.Code).ToList(), matrix);
    }

    private static double[] Column(double[,] m, int j)
        => Enumerable.Range(0, m.GetLength(0)).Select(i => m[i, j]).ToArray();

    private static AssumptionReport CheckAssumptions(
        List<ComparisonSet> sets,
        List<CellValue> cells,
        List<string> participants,
        Dictionary<(string, string, int), CellValue> lookup,
        List<OmnibusRow> omnibusRows,
        AnalysisOptions options)
    {
        var alpha = options.Alpha;
        var isAccuracy = options.Metric == AnalysisMetric.Accuracy;
        var warnings = new List<Warning>();

        // Koşul bazında normallik, çarpıklık, tavan / taban etkisi.
        var conditionChecks = new List<ConditionCheck>();
        foreach (var level in TestTypes.Levels)
        {
            foreach (var type in TestTypes.All)
            {
                var values = cells.Where(c => c.NBackLevel == level && c.TestType == type).Select(c => c.Value).ToList();
                var sw = AssumptionTests.ShapiroWilk(values);
                conditionChecks.Add(new ConditionCheck(
                    level,
                    type,
                    values.Count,
                    sw.W,
                    sw.PValue,
                    sw.PValue.HasValue ? sw.PValue >= alpha : null,
                    AssumptionTests.Skewness(values),
                    isAccuracy && values.Count > 0 ? 100.0 * values.Count(v => v >= 100) / values.Count : null,
                    isAccuracy && values.Count > 0 ? 100.0 * values.Count(v => v <= 0) / values.Count : null));
            }
        }

        var complete = participants.Count(p =>
            TestTypes.Levels.All(l => TestTypes.All.All(t => lookup.ContainsKey((p, t, l)))));

        if (participants.Count == 0)
        {
            warnings.Add(new Warning("warning", "There is no completed data yet; no test can be recommended."));
        }
        else if (complete < SmallSample)
        {
            warnings.Add(new Warning("warning",
                $"Only {complete} participant(s) completed all 12 conditions. With fewer than {SmallSample} paired " +
                "observations normality tests have little power and parametric results are fragile; prefer the " +
                "non-parametric tests (Wilcoxon, Friedman) and report effect sizes."));
        }

        if (isAccuracy)
        {
            var ceiling = conditionChecks.Where(c => c.CeilingPercent >= 25).ToList();
            if (ceiling.Count > 0)
            {
                warnings.Add(new Warning("warning",
                    $"Ceiling effect: in {ceiling.Count} condition(s) at least 25% of participants scored 100% " +
                    $"({string.Join(", ", ceiling.Select(c => ConditionName(c.TestType, c.NBackLevel)))}). " +
                    "Accuracy is bounded and skewed there; use Wilcoxon / Friedman for these comparisons."));
            }

            warnings.Add(new Warning("info",
                "Accuracy is based on 20 scored trials per session, so values move in 5% steps and many participants " +
                "share the same score. Ties are expected; the Wilcoxon test handles them with an exact permutation " +
                "(N ≤ 13) or a tie-corrected normal approximation."));
        }
        else
        {
            var skewed = conditionChecks.Where(c => c.Skewness.HasValue && Math.Abs(c.Skewness.Value) > 1).ToList();
            if (skewed.Count > 0)
            {
                warnings.Add(new Warning("warning",
                    $"Reaction times are strongly skewed (|skewness| > 1) in {skewed.Count} condition(s). " +
                    "Prefer the non-parametric tests, or analyse log-transformed reaction times."));
            }

            warnings.Add(new Warning("info",
                "Reaction time is the mean of all scored trials, including errors. Very fast or very slow single " +
                "trials can shift a session mean; check the outlier section."));
        }

        var nonNormal = conditionChecks.Where(c => c.Normal == false).ToList();
        if (nonNormal.Count > 0)
        {
            warnings.Add(new Warning("warning",
                $"Shapiro-Wilk rejects normality (p < {alpha}) in {nonNormal.Count} of 12 condition(s)."));
        }

        warnings.Add(new Warning("info",
            "Bonferroni correction is conservative with 6 comparisons per table. A comparison that is significant " +
            "before but not after correction should be reported as a trend, not as an effect."));

        // İkili karşılaştırmalar: farkların normalliği → t-testi mi Wilcoxon mu?
        var pairwiseChecks = new List<PairwiseCheck>();
        foreach (var set in sets)
        {
            var conditions = set.Conditions;
            for (var a = 0; a < conditions.Count; a++)
            {
                for (var b = a + 1; b < conditions.Count; b++)
                {
                    var (_, m) = CompleteMatrix(new() { conditions[a], conditions[b] }, participants, lookup);
                    var n = m.GetLength(0);
                    var diffs = Enumerable.Range(0, n).Select(i => m[i, 1] - m[i, 0]).ToList();
                    var sw = AssumptionTests.ShapiroWilk(diffs);
                    var zeros = diffs.Count(d => d == 0);
                    var reasons = new List<string>();
                    string recommended;

                    if (n < 3)
                    {
                        recommended = "Not enough data";
                        reasons.Add($"Only {n} participant(s) have both conditions.");
                    }
                    else
                    {
                        var normal = sw.PValue.HasValue && sw.PValue >= alpha;
                        if (!sw.PValue.HasValue)
                        {
                            reasons.Add("All differences are identical; normality cannot be tested.");
                        }
                        else if (normal)
                        {
                            reasons.Add($"Differences look normal (Shapiro-Wilk W = {sw.W:0.000}, {Pv(sw.PValue)}).");
                        }
                        else
                        {
                            reasons.Add($"Differences are not normal (Shapiro-Wilk W = {sw.W:0.000}, {Pv(sw.PValue)}).");
                        }

                        if (n < SmallSample)
                        {
                            reasons.Add($"N = {n} is small, so the normality test has little power.");
                        }

                        if (zeros > 0)
                        {
                            reasons.Add($"{zeros} participant(s) have a zero difference; Wilcoxon drops them (effective N = {n - zeros}).");
                        }

                        recommended = normal && n >= SmallSample ? "Paired t-test" : "Wilcoxon signed-rank";
                    }

                    pairwiseChecks.Add(new PairwiseCheck(
                        set.Scope, set.NBackLevel, conditions[a].Label, conditions[b].Label, n,
                        sw.W, sw.PValue, sw.PValue.HasValue ? sw.PValue >= alpha : null, zeros, recommended, reasons));
                }
            }
        }

        // Çok koşullu testler: normallik + küresellik → RM-ANOVA, GG düzeltmeli RM-ANOVA veya Friedman.
        var omnibusChecks = new List<OmnibusCheck>();
        foreach (var set in sets)
        {
            var (_, m) = CompleteMatrix(set.Conditions, participants, lookup);
            var n = m.GetLength(0);
            var k = m.GetLength(1);
            var reasons = new List<string>();

            double? minP = null;
            string? worst = null;
            for (var j = 0; j < k; j++)
            {
                var sw = AssumptionTests.ShapiroWilk(Column(m, j));
                if (sw.PValue.HasValue && (minP == null || sw.PValue < minP))
                {
                    minP = sw.PValue;
                    worst = set.Conditions[j].Label;
                }
            }

            var sphericity = AssumptionTests.Sphericity(m);
            bool? sphericityMet = sphericity.PValue.HasValue ? sphericity.PValue >= alpha : null;

            var row = omnibusRows.FirstOrDefault(o => o.Scope == set.Scope && o.NBackLevel == set.NBackLevel);
            double? ggP = null;
            if (row?.Anova.F is double f && sphericity.GreenhouseGeisserEpsilon is double eps)
            {
                var df1 = row.Anova.DfNum * eps;
                var df2 = row.Anova.DfDen * eps;
                ggP = MathNet.Numerics.SpecialFunctions.BetaRegularized(df2 / 2.0, df1 / 2.0, df2 / (df2 + df1 * f));
            }

            string recommended;
            if (n < 3)
            {
                recommended = "Not enough data";
                reasons.Add($"Only {n} participant(s) completed every condition in this comparison.");
            }
            else
            {
                var normal = minP == null || minP >= alpha;
                reasons.Add(normal
                    ? "All conditions look normal (Shapiro-Wilk p ≥ " + alpha + ")."
                    : $"Normality is rejected for {worst} (Shapiro-Wilk {Pv(minP)}).");

                if (sphericityMet == false)
                {
                    reasons.Add($"Sphericity is violated (Mauchly W = {sphericity.MauchlyW:0.000}, {Pv(sphericity.PValue)}); " +
                                $"Greenhouse-Geisser ε = {sphericity.GreenhouseGeisserEpsilon:0.000}.");
                }
                else if (sphericityMet == true)
                {
                    reasons.Add($"Sphericity holds (Mauchly {Pv(sphericity.PValue)}).");
                }
                else if (sphericity.MauchlyW == null || (sphericity.K > 2 && sphericity.PValue == null))
                {
                    reasons.Add("Sphericity could not be tested (too few participants).");
                }

                if (n < SmallSample)
                {
                    reasons.Add($"N = {n} is small; assumption tests have little power.");
                }

                if (!normal || n < SmallSample)
                {
                    recommended = "Friedman test";
                }
                else if (sphericityMet == false)
                {
                    recommended = "RM-ANOVA (Greenhouse-Geisser)";
                }
                else
                {
                    recommended = "Repeated measures ANOVA";
                }
            }

            omnibusChecks.Add(new OmnibusCheck(
                set.Scope, set.NBackLevel, set.Label, n, minP, worst, sphericity, sphericityMet, ggP, recommended, reasons));
        }

        return new AssumptionReport(alpha, warnings, conditionChecks, pairwiseChecks, omnibusChecks);
    }

    private static OutlierReport DetectOutliers(
        List<CellValue> cells,
        List<string> participants,
        Dictionary<(string, string, int), CellValue> lookup)
    {
        var flagged = new List<UnivariateOutlier>();
        var summaries = new List<ConditionOutlierSummary>();
        var notes = new List<string>();

        // Tek değişkenli: her koşulda z-skoru, Grubbs (t) ve kutu grafiği (1.5×IQR).
        foreach (var level in TestTypes.Levels)
        {
            foreach (var type in TestTypes.All)
            {
                var group = cells.Where(c => c.NBackLevel == level && c.TestType == type).ToList();
                var values = group.Select(c => c.Value).ToList();
                var n = values.Count;

                if (n < 3)
                {
                    summaries.Add(new ConditionOutlierSummary(level, type, n, null, null, 0, 0, 0));
                    continue;
                }

                var mean = values.Average();
                var sd = Math.Sqrt(values.Sum(v => (v - mean) * (v - mean)) / (n - 1));
                var grubbs = AssumptionTests.Grubbs(values, GrubbsAlpha).ToDictionary(g => g.Index);

                var sorted = values.OrderBy(v => v).ToArray();
                double Q(double q)
                {
                    var pos = (n - 1) * q;
                    var lo = (int)Math.Floor(pos);
                    var hi = (int)Math.Ceiling(pos);
                    return sorted[lo] + (sorted[hi] - sorted[lo]) * (pos - lo);
                }

                var q1 = Q(0.25);
                var q3 = Q(0.75);
                var iqr = q3 - q1;

                var zFlags = 0;
                var gFlags = 0;
                var bFlags = 0;
                double maxZ = 0;

                for (var i = 0; i < n; i++)
                {
                    var z = sd > 0 ? (values[i] - mean) / sd : 0.0;
                    maxZ = Math.Max(maxZ, Math.Abs(z));
                    var zFlag = Math.Abs(z) > ZThreshold;
                    var gFlag = grubbs.ContainsKey(i);
                    var bFlag = values[i] < q1 - 1.5 * iqr || values[i] > q3 + 1.5 * iqr;

                    if (zFlag) zFlags++;
                    if (gFlag) gFlags++;
                    if (bFlag) bFlags++;

                    if (zFlag || gFlag || bFlag)
                    {
                        flagged.Add(new UnivariateOutlier(
                            group[i].ParticipantCode, level, type, values[i], z, zFlag, gFlag,
                            gFlag ? grubbs[i].G : null, gFlag ? grubbs[i].Critical : null, bFlag));
                    }
                }

                summaries.Add(new ConditionOutlierSummary(
                    level, type, n, maxZ, (n - 1) / Math.Sqrt(n), zFlags, gFlags, bFlags));
            }
        }

        var smallest = summaries.Where(s => s.N >= 3).Select(s => s.N).DefaultIfEmpty(0).Min();
        if (smallest > 0 && (smallest - 1) / Math.Sqrt(smallest) <= ZThreshold)
        {
            notes.Add(
                $"With N = {smallest} the largest possible |z| is {(smallest - 1) / Math.Sqrt(smallest):0.00}, so the " +
                $"|z| > {ZThreshold} rule cannot flag anything until about N = 13. Use the Grubbs test (t-based) " +
                "and the box-plot rule for small samples.");
        }

        // Çok değişkenli: katılımcı profilleri için Mahalanobis D², χ²(df = değişken sayısı), p < .001.
        var sets = new List<(string Label, List<(string Label, (string, int)[] Cells)> Conditions)>();
        foreach (var level in TestTypes.Levels)
        {
            sets.Add(($"{level}-Back profile (4 test types)",
                TestTypes.All.Select(t => (Label: t, Cells: new[] { (t, level) })).ToList()));
        }

        sets.Add(("Test type profile (mean of levels)",
            TestTypes.All.Select(t => (Label: t, Cells: TestTypes.Levels.Select(l => (t, l)).ToArray())).ToList()));

        sets.Add(("All 12 conditions",
            TestTypes.Levels.SelectMany(l => TestTypes.All.Select(t => (Label: ConditionName(t, l), Cells: new[] { (t, l) })))
                .ToList()));

        var multivariate = new List<MahalanobisSet>();
        foreach (var (label, conditions) in sets)
        {
            var (codes, m) = CompleteMatrix(conditions, participants, lookup);
            var df = conditions.Count;
            var critical = MathNet.Numerics.Distributions.ChiSquared.InvCDF(df, 1.0 - MahalanobisAlpha);
            var result = AssumptionTests.Mahalanobis(m);

            if (result == null)
            {
                multivariate.Add(new MahalanobisSet(label, conditions.Select(c => c.Label).ToList(), codes.Count, df,
                    critical, false,
                    $"Needs more than {df + 1} participants with all {df} values (currently {codes.Count}).",
                    Array.Empty<MahalanobisRow>()));
                continue;
            }

            multivariate.Add(new MahalanobisSet(label, conditions.Select(c => c.Label).ToList(), codes.Count, df,
                critical, true, null,
                result
                    .Select(r => new MahalanobisRow(codes[r.Index], r.DSquared, r.PValue, r.PValue < MahalanobisAlpha))
                    .OrderByDescending(r => r.DSquared)
                    .ToList()));
        }

        notes.Add("Flagged values are not removed from the analyses. Check the session details before deciding to exclude a participant, and report any exclusion.");

        return new OutlierReport(ZThreshold, GrubbsAlpha, MahalanobisAlpha,
            flagged
                .OrderBy(o => o.NBackLevel)
                .ThenBy(o => Array.IndexOf(TestTypes.All, o.TestType))
                .ThenByDescending(o => Math.Abs(o.ZScore))
                .ToList(),
            summaries, multivariate, notes);
    }
}
