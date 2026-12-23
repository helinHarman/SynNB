using SynNB.Api.Services.Statistics;

namespace SynNB.Api.Services.Analysis;

public enum AnalysisMetric
{
    Accuracy,
    ReactionTime
}

// Aynı katılımcının aynı koşulda (test türü × seviye) birden fazla oturumu varsa hangisi kullanılır.
public enum SessionSelectionRule
{
    First,
    Last,
    Mean
}

public record AnalysisOptions(
    AnalysisMetric Metric = AnalysisMetric.Accuracy,
    SessionSelectionRule SessionRule = SessionSelectionRule.First,
    double Alpha = 0.05);

public record CellValue(
    string ParticipantCode,
    string TestType,
    int NBackLevel,
    double Value,
    double CorrectCount,
    double ErrorCount,
    int SessionsAvailable);

public record DescriptiveRow(
    int? NBackLevel,
    string? TestType,
    int N,
    double? Mean,
    double? Median,
    double? StdDev,
    double? Min,
    double? Max,
    double? CorrectMean,
    double? ErrorMean,
    double CorrectTotal,
    double ErrorTotal);

public record BoxPlotRow(
    int NBackLevel,
    string TestType,
    int N,
    double? Min,
    double? Q1,
    double? Median,
    double? Q3,
    double? Max,
    double? WhiskerLow,
    double? WhiskerHigh,
    IReadOnlyList<double> Outliers,
    IReadOnlyList<double> Values);

public record SignificanceResult(
    double? PValue,
    double? PBonferroni,
    bool? Significant);

public record PairwiseRow(
    string Scope,
    int? NBackLevel,
    string ConditionA,
    string ConditionB,
    int N,
    double? MeanA,
    double? MeanB,
    double? MeanDifference,
    double? MedianDifference,
    int Comparisons,
    double? WilcoxonW,
    string WilcoxonMethod,
    SignificanceResult Wilcoxon,
    double? T,
    int? Df,
    double? CohenDz,
    SignificanceResult TTest);

public record OmnibusRow(
    string Scope,
    int? NBackLevel,
    string Label,
    IReadOnlyList<string> Conditions,
    int N,
    FriedmanResult Friedman,
    bool? FriedmanSignificant,
    RmAnovaResult Anova,
    bool? AnovaSignificant);

public record ExcludedParticipant(
    string ParticipantCode,
    int CompletedCells,
    IReadOnlyList<string> MissingConditions);

public record SampleSummary(
    int ParticipantsWithData,
    int ParticipantsWithAllConditions,
    int TotalConditions,
    int CellsWithMultipleSessions,
    IReadOnlyList<ExcludedParticipant> IncompleteParticipants);

public record AnalysisReport(
    DateTime GeneratedAtUtc,
    string Metric,
    string MetricLabel,
    string Unit,
    string SessionRule,
    double Alpha,
    SampleSummary Sample,
    IReadOnlyList<DescriptiveRow> Descriptives,
    IReadOnlyList<DescriptiveRow> DescriptivesByTestType,
    IReadOnlyList<DescriptiveRow> DescriptivesByLevel,
    IReadOnlyList<BoxPlotRow> BoxPlots,
    IReadOnlyList<PairwiseRow> Pairwise,
    IReadOnlyList<OmnibusRow> Omnibus,
    IReadOnlyList<CellValue> Cells,
    IReadOnlyList<string> Notes,
    AssumptionReport Assumptions,
    OutlierReport Outliers,
    KeyFindings KeyFindings);

public partial class ResearchAnalysisService
{
    public static string ConditionName(string testType, int level) => $"{testType} · {level}-Back";

    public AnalysisReport Analyze(IReadOnlyList<SessionRecord> sessions, AnalysisOptions options)
    {
        var notes = new List<string>();
        var cells = BuildCells(sessions, options, out var multiSessionCells);

        if (multiSessionCells > 0)
        {
            notes.Add(options.SessionRule switch
            {
                SessionSelectionRule.First =>
                    $"{multiSessionCells} condition(s) had more than one session; the first completed session was used.",
                SessionSelectionRule.Last =>
                    $"{multiSessionCells} condition(s) had more than one session; the last completed session was used.",
                _ =>
                    $"{multiSessionCells} condition(s) had more than one session; the mean of the sessions was used."
            });
        }

        if (options.Metric == AnalysisMetric.ReactionTime)
        {
            notes.Add("Reaction time is the mean over all scored trials of a session (ms).");
        }

        var lookup = cells.ToDictionary(c => (c.ParticipantCode, c.TestType, c.NBackLevel));
        var participants = cells.Select(c => c.ParticipantCode).Distinct().OrderBy(c => c).ToList();

        var descriptives = new List<DescriptiveRow>();
        var boxPlots = new List<BoxPlotRow>();

        foreach (var level in TestTypes.Levels)
        {
            foreach (var type in TestTypes.All)
            {
                var group = cells.Where(c => c.NBackLevel == level && c.TestType == type).ToList();
                descriptives.Add(Describe(level, type, group));
                boxPlots.Add(BoxPlot(level, type, group.Select(c => c.Value).ToList()));
            }
        }

        var byType = TestTypes.All
            .Select(type => Describe(null, type, cells.Where(c => c.TestType == type).ToList()))
            .ToList();

        var byLevel = TestTypes.Levels
            .Select(level => Describe(level, null, cells.Where(c => c.NBackLevel == level).ToList()))
            .ToList();

        var pairwise = new List<PairwiseRow>();
        var omnibus = new List<OmnibusRow>();
        var comparisonSets = new List<ComparisonSet>();

        // 1) Her seviyede dört test türü.
        foreach (var level in TestTypes.Levels)
        {
            var conditions = TestTypes.All
                .Select(type => (Label: type, Cells: new[] { (type, level) }))
                .ToList();

            comparisonSets.Add(new ComparisonSet("level", level, $"{level}-Back: four test types", conditions));
            pairwise.AddRange(Pairwise("level", level, conditions, participants, lookup, options));
            omnibus.Add(Omnibus("level", level, $"{level}-Back: four test types", conditions, participants, lookup, options));
        }

        // 2) Test türleri, üç seviyenin ortalaması üzerinden.
        var typeConditions = TestTypes.All
            .Select(type => (Label: type, Cells: TestTypes.Levels.Select(l => (type, l)).ToArray()))
            .ToList();

        comparisonSets.Add(new ComparisonSet("test-types", null, "Test types (mean of levels)", typeConditions));
        pairwise.AddRange(Pairwise("test-types", null, typeConditions, participants, lookup, options));
        omnibus.Add(Omnibus("test-types", null, "Test types (mean of levels)", typeConditions, participants, lookup, options));

        // 3) N-Back seviyeleri, dört test türünün ortalaması üzerinden.
        var levelConditions = TestTypes.Levels
            .Select(level => (Label: $"{level}-Back", Cells: TestTypes.All.Select(t => (t, level)).ToArray()))
            .ToList();

        comparisonSets.Add(new ComparisonSet("levels", null, "N-Back levels (mean of test types)", levelConditions));
        pairwise.AddRange(Pairwise("levels", null, levelConditions, participants, lookup, options));
        omnibus.Add(Omnibus("levels", null, "N-Back levels (mean of test types)", levelConditions, participants, lookup, options));

        var allConditions = TestTypes.Levels
            .SelectMany(l => TestTypes.All.Select(t => (t, l)))
            .ToList();

        var incomplete = participants
            .Select(p => new
            {
                Code = p,
                Missing = allConditions
                    .Where(c => !lookup.ContainsKey((p, c.t, c.l)))
                    .Select(c => ConditionName(c.t, c.l))
                    .ToList()
            })
            .Where(x => x.Missing.Count > 0)
            .Select(x => new ExcludedParticipant(x.Code, allConditions.Count - x.Missing.Count, x.Missing))
            .ToList();

        if (incomplete.Count > 0)
        {
            notes.Add(
                $"{incomplete.Count} participant(s) have missing conditions. Each paired analysis uses only the " +
                "participants who completed all of its conditions; the valid N is shown on every row.");
        }

        var sample = new SampleSummary(
            participants.Count,
            participants.Count - incomplete.Count,
            allConditions.Count,
            multiSessionCells,
            incomplete);

        var assumptions = CheckAssumptions(comparisonSets, cells, participants, lookup, omnibus, options);
        var outliers = DetectOutliers(cells, participants, lookup);
        var keyFindings = BuildKeyFindings(options, descriptives, pairwise, omnibus, assumptions, outliers,
            participants, lookup);

        return new AnalysisReport(
            DateTime.UtcNow,
            options.Metric == AnalysisMetric.Accuracy ? "accuracy" : "reactionTime",
            options.Metric == AnalysisMetric.Accuracy ? "Accuracy" : "Mean reaction time",
            options.Metric == AnalysisMetric.Accuracy ? "%" : "ms",
            options.SessionRule.ToString().ToLowerInvariant(),
            options.Alpha,
            sample,
            descriptives,
            byType,
            byLevel,
            boxPlots,
            pairwise,
            omnibus,
            cells,
            notes,
            assumptions,
            outliers,
            keyFindings);
    }

    private static List<CellValue> BuildCells(
        IReadOnlyList<SessionRecord> sessions,
        AnalysisOptions options,
        out int multiSessionCells)
    {
        var result = new List<CellValue>();
        multiSessionCells = 0;

        var usable = sessions.Where(s => s.TotalTrials > 0 && MetricValue(s, options.Metric).HasValue);

        foreach (var group in usable.GroupBy(s => (s.ParticipantCode, s.TestType, s.NBackLevel)))
        {
            var ordered = group
                .OrderBy(s => s.CompletedAtUtc ?? s.StartedAtUtc)
                .ThenBy(s => s.SessionId)
                .ToList();

            if (ordered.Count > 1) multiSessionCells++;

            IReadOnlyList<SessionRecord> chosen = options.SessionRule switch
            {
                SessionSelectionRule.First => new[] { ordered[0] },
                SessionSelectionRule.Last => new[] { ordered[^1] },
                _ => ordered
            };

            result.Add(new CellValue(
                group.Key.ParticipantCode,
                group.Key.TestType,
                group.Key.NBackLevel,
                chosen.Average(s => MetricValue(s, options.Metric)!.Value),
                chosen.Average(s => (double)s.CorrectCount),
                chosen.Average(s => (double)s.ErrorCount),
                ordered.Count));
        }

        return result
            .OrderBy(c => c.ParticipantCode)
            .ThenBy(c => c.NBackLevel)
            .ThenBy(c => Array.IndexOf(TestTypes.All, c.TestType))
            .ToList();
    }

    private static double? MetricValue(SessionRecord s, AnalysisMetric metric)
        => metric == AnalysisMetric.Accuracy ? s.AccuracyPercent : s.AverageReactionTimeMs;

    private static DescriptiveRow Describe(int? level, string? type, IReadOnlyList<CellValue> group)
    {
        var d = StatTests.Describe(group.Select(c => c.Value).ToList());

        return new DescriptiveRow(
            level,
            type,
            d.N,
            d.Mean,
            d.Median,
            d.StdDev,
            d.Min,
            d.Max,
            group.Count > 0 ? group.Average(c => c.CorrectCount) : null,
            group.Count > 0 ? group.Average(c => c.ErrorCount) : null,
            group.Sum(c => c.CorrectCount),
            group.Sum(c => c.ErrorCount));
    }

    // numpy.percentile (doğrusal enterpolasyon) ile aynı çeyrekler; Tukey 1.5×IQR bıyıkları.
    internal static BoxPlotRow BoxPlot(int level, string type, List<double> values)
    {
        if (values.Count == 0)
        {
            return new BoxPlotRow(level, type, 0, null, null, null, null, null, null, null,
                Array.Empty<double>(), Array.Empty<double>());
        }

        var sorted = values.OrderBy(v => v).ToArray();
        var q1 = Quantile(sorted, 0.25);
        var median = Quantile(sorted, 0.5);
        var q3 = Quantile(sorted, 0.75);
        var iqr = q3 - q1;
        var lowFence = q1 - 1.5 * iqr;
        var highFence = q3 + 1.5 * iqr;

        var inside = sorted.Where(v => v >= lowFence && v <= highFence).ToArray();

        return new BoxPlotRow(
            level,
            type,
            sorted.Length,
            sorted[0],
            q1,
            median,
            q3,
            sorted[^1],
            inside.Length > 0 ? inside[0] : q1,
            inside.Length > 0 ? inside[^1] : q3,
            sorted.Where(v => v < lowFence || v > highFence).ToArray(),
            sorted);
    }

    internal static double Quantile(double[] sorted, double q)
    {
        var position = (sorted.Length - 1) * q;
        var lower = (int)Math.Floor(position);
        var upper = (int)Math.Ceiling(position);
        return sorted[lower] + (sorted[upper] - sorted[lower]) * (position - lower);
    }

    // Bir koşul, bir veya daha fazla (test türü, seviye) hücresinin ortalamasıdır.
    // Katılımcı, koşulun tüm hücrelerine sahip değilse o koşulda değeri yoktur.
    private static double? ConditionValue(
        string participant,
        (string Type, int Level)[] conditionCells,
        Dictionary<(string, string, int), CellValue> lookup)
    {
        var sum = 0.0;
        foreach (var (type, level) in conditionCells)
        {
            if (!lookup.TryGetValue((participant, type, level), out var cell)) return null;
            sum += cell.Value;
        }

        return sum / conditionCells.Length;
    }

    private static IEnumerable<PairwiseRow> Pairwise(
        string scope,
        int? level,
        List<(string Label, (string, int)[] Cells)> conditions,
        List<string> participants,
        Dictionary<(string, string, int), CellValue> lookup,
        AnalysisOptions options)
    {
        var pairs = new List<(int A, int B)>();
        for (var i = 0; i < conditions.Count; i++)
            for (var j = i + 1; j < conditions.Count; j++)
                pairs.Add((i, j));

        var m = pairs.Count;

        foreach (var (ia, ib) in pairs)
        {
            var a = new List<double>();
            var b = new List<double>();

            foreach (var p in participants)
            {
                var va = ConditionValue(p, conditions[ia].Cells, lookup);
                var vb = ConditionValue(p, conditions[ib].Cells, lookup);
                if (va.HasValue && vb.HasValue)
                {
                    a.Add(va.Value);
                    b.Add(vb.Value);
                }
            }

            var n = a.Count;
            var diffs = Enumerable.Range(0, n).Select(i => b[i] - a[i]).ToList();

            WilcoxonResult w = n > 0
                ? StatTests.Wilcoxon(a, b)
                : new WilcoxonResult(0, 0, null, null, "not-computable");

            var t = StatTests.PairedTTest(a, b);

            yield return new PairwiseRow(
                scope,
                level,
                conditions[ia].Label,
                conditions[ib].Label,
                n,
                n > 0 ? a.Average() : null,
                n > 0 ? b.Average() : null,
                n > 0 ? diffs.Average() : null,
                n > 0 ? StatTests.Describe(diffs).Median : null,
                m,
                w.Statistic,
                w.Method,
                Significance(w.PValue, m, options.Alpha),
                t.T,
                t.Df,
                t.CohenDz,
                Significance(t.PValue, m, options.Alpha));
        }
    }

    private static SignificanceResult Significance(double? p, int comparisons, double alpha)
    {
        var corrected = StatTests.Bonferroni(p, comparisons);
        return new SignificanceResult(p, corrected, corrected.HasValue ? corrected.Value < alpha : null);
    }

    private static OmnibusRow Omnibus(
        string scope,
        int? level,
        string label,
        List<(string Label, (string, int)[] Cells)> conditions,
        List<string> participants,
        Dictionary<(string, string, int), CellValue> lookup,
        AnalysisOptions options)
    {
        var rows = new List<double[]>();

        foreach (var p in participants)
        {
            var values = conditions.Select(c => ConditionValue(p, c.Cells, lookup)).ToArray();
            if (values.All(v => v.HasValue))
            {
                rows.Add(values.Select(v => v!.Value).ToArray());
            }
        }

        var matrix = new double[rows.Count, conditions.Count];
        for (var i = 0; i < rows.Count; i++)
            for (var j = 0; j < conditions.Count; j++)
                matrix[i, j] = rows[i][j];

        var friedman = StatTests.Friedman(matrix);
        var anova = StatTests.RepeatedMeasuresAnova(matrix);

        return new OmnibusRow(
            scope,
            level,
            label,
            conditions.Select(c => c.Label).ToList(),
            rows.Count,
            friedman,
            friedman.PValue.HasValue ? friedman.PValue < options.Alpha : null,
            anova,
            anova.PValue.HasValue ? anova.PValue < options.Alpha : null);
    }
}
