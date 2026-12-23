namespace SynNB.Api.Services.Analysis;

public record DelayStats(
    int Trials,
    double? Mean,
    double? Median,
    double? StdDev,
    double? Min,
    double? Max,
    double? P95);

public record DelayRow(
    string Scope,
    int? NBackLevel,
    string? TestType,
    int Sessions,
    DelayStats Delay);

public record DelaySessionRow(
    int SessionId,
    string ParticipantCode,
    string TestType,
    int NBackLevel,
    DateTime StartedAtUtc,
    DelayStats Delay);

public record DelayReport(
    DelayStats Overall,
    IReadOnlyList<DelayRow> Rows,
    IReadOnlyList<BoxPlotRow> BoxPlots,
    IReadOnlyList<DelaySessionRow> Sessions);

// Uyaranlar arası gecikmenin mevcut kayıtlardan tahmini:
//
//   gecikme(k) = CreatedAtUtc(k) - CreatedAtUtc(k - 1) - ReactionTimeMs(k)
//
// CreatedAtUtc cevaba basıldığı an değil, cevabın sunucuda kaydedildiği andır. Bu yüzden
// değer yaklaşıktır: iki isteğin ağ süresi farkı da sonuca karışır.
public static class DelayAnalysis
{
    // Anahtar: deneme numarası, değer: o denemenin uyaranından önceki gecikme (ms).
    // İlk denemede, önceki deneme veya tepki süresi eksikse ve sonuç negatifse değer yoktur.
    public static Dictionary<int, double> EstimateDelays(
        IEnumerable<(int TrialNumber, DateTime CreatedAtUtc, double? ReactionTimeMs)> trials)
    {
        var byNumber = trials.ToDictionary(t => t.TrialNumber);
        var delays = new Dictionary<int, double>();

        foreach (var trial in byNumber.Values)
        {
            if (trial.ReactionTimeMs is not >= 0 ||
                !byNumber.TryGetValue(trial.TrialNumber - 1, out var previous))
            {
                continue;
            }

            var delay = (trial.CreatedAtUtc - previous.CreatedAtUtc).TotalMilliseconds
                - trial.ReactionTimeMs.Value;

            if (delay >= 0) delays[trial.TrialNumber] = delay;
        }

        return delays;
    }

    public static DelayReport Build(IReadOnlyList<TrialRecord> trials)
    {
        var rows = new List<DelayRow>();
        var boxPlots = new List<BoxPlotRow>();

        foreach (var level in TestTypes.Levels)
        {
            foreach (var type in TestTypes.All)
            {
                var group = trials.Where(t => t.Session.NBackLevel == level && t.Session.TestType == type).ToList();
                rows.Add(Row("level x test type", level, type, group));

                // Kutu grafiğinde her nokta bir oturumun ortalama gecikmesidir.
                boxPlots.Add(ResearchAnalysisService.BoxPlot(level, type, group
                    .Select(t => t.Session)
                    .DistinctBy(s => s.SessionId)
                    .Where(s => s.AverageEstimatedDelayMs.HasValue)
                    .Select(s => s.AverageEstimatedDelayMs!.Value)
                    .ToList()));
            }
        }

        foreach (var type in TestTypes.All)
            rows.Add(Row("test type (all levels)", null, type, trials.Where(t => t.Session.TestType == type).ToList()));

        foreach (var level in TestTypes.Levels)
            rows.Add(Row("level (all test types)", level, null, trials.Where(t => t.Session.NBackLevel == level).ToList()));

        var sessions = trials
            .GroupBy(t => t.Session.SessionId)
            .Select(g =>
            {
                var s = g.First().Session;
                return new DelaySessionRow(s.SessionId, s.ParticipantCode, s.TestType, s.NBackLevel,
                    s.StartedAtUtc, Describe(g));
            })
            .ToList();

        return new DelayReport(Describe(trials), rows, boxPlots, sessions);
    }

    private static DelayRow Row(string scope, int? level, string? type, List<TrialRecord> trials) =>
        new(scope, level, type, trials.Select(t => t.Session.SessionId).Distinct().Count(), Describe(trials));

    private static DelayStats Describe(IEnumerable<TrialRecord> trials)
    {
        var values = trials
            .Where(t => t.EstimatedDelayMs.HasValue)
            .Select(t => t.EstimatedDelayMs!.Value)
            .OrderBy(v => v)
            .ToArray();

        if (values.Length == 0) return new DelayStats(0, null, null, null, null, null, null);

        var mean = values.Average();
        double? sd = values.Length > 1
            ? Math.Sqrt(values.Sum(v => (v - mean) * (v - mean)) / (values.Length - 1))
            : null;

        return new DelayStats(values.Length, mean, ResearchAnalysisService.Quantile(values, 0.5), sd,
            values[0], values[^1], ResearchAnalysisService.Quantile(values, 0.95));
    }
}
