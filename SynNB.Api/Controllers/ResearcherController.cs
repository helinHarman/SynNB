using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SynNB.Api.Services.Analysis;
using SynNB.Api.Services.Auth;

// Araştırmacı paneli: giriş yapmış her hesap erişebilir, anonim istekler reddedilir.
[ApiController]
[Route("api/researcher")]
[Authorize(Policy = AuthTokenService.ResearcherPolicy)]
public class ResearcherController : ControllerBase
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private readonly SynNBDbContext _db;
    private readonly ResearchDataLoader _loader;
    private readonly ResearchAnalysisService _analysis;

    public ResearcherController(
        SynNBDbContext db,
        ResearchDataLoader loader,
        ResearchAnalysisService analysis)
    {
        _db = db;
        _loader = loader;
        _analysis = analysis;
    }

    [HttpGet("me")]
    public IActionResult Me() => Ok(new { isResearcher = true });

    // Katılımcı / oturum tablosu ve ana ekran özeti.
    [HttpGet("sessions")]
    public async Task<IActionResult> GetSessions(
        [FromQuery] string? testType,
        [FromQuery] int? nBackLevel,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] string? participant,
        CancellationToken ct)
    {
        var error = ValidateFilter(testType, nBackLevel, from, to);
        if (error != null) return error;

        var sessions = await _loader.LoadCompletedSessionsAsync(
            new SessionFilter(testType, nBackLevel, from, to, participant), ct);

        return Ok(new
        {
            summary = Summarize(sessions),
            results = sessions.Select(ToRow)
        });
    }

    // Tek oturumun ayrıntısı ve deneme kayıtları.
    [HttpGet("sessions/{id:int}")]
    public async Task<IActionResult> GetSession(int id, CancellationToken ct)
    {
        var session = await _db.TestSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == id && s.CompletedAtUtc.HasValue, ct);

        if (session == null)
        {
            return NotFound(new { message = "Tamamlanmış test oturumu bulunamadı." });
        }

        var record = (await _loader.LoadCompletedSessionsAsync(new SessionFilter(), ct))
            .FirstOrDefault(s => s.SessionId == id);

        var trials = await _db.TrialResults
            .AsNoTracking()
            .Where(t => t.TestSessionId == id)
            .OrderBy(t => t.TrialNumber)
            .ThenBy(t => t.Id)
            .Select(t => new
            {
                t.Id,
                t.TrialNumber,
                t.Stimulus,
                t.IsTarget,
                t.Response,
                t.IsCorrect,
                t.ReactionTimeMs,
                t.CreatedAtUtc
            })
            .ToListAsync(ct);

        var unique = trials.GroupBy(t => t.TrialNumber).Select(g => g.First()).ToList();

        var delays = DelayAnalysis.EstimateDelays(
            unique.Select(t => (t.TrialNumber, t.CreatedAtUtc, t.ReactionTimeMs)));

        // Sinyal algılama sınıflaması: hedef + "match" = isabet, vb.
        var hits = unique.Count(t => t.IsTarget && t.IsCorrect == true);
        var misses = unique.Count(t => t.IsTarget && t.IsCorrect == false);
        var falseAlarms = unique.Count(t => !t.IsTarget && t.IsCorrect == false);
        var correctRejections = unique.Count(t => !t.IsTarget && t.IsCorrect == true);

        return Ok(new
        {
            session = record == null ? null : ToRow(record),
            signalDetection = new { hits, misses, falseAlarms, correctRejections },
            trials = unique.Select(t => new
            {
                trialNumber = t.TrialNumber,
                stimulus = t.Stimulus,
                isTarget = t.IsTarget,
                response = t.Response,
                isCorrect = t.IsCorrect,
                reactionTimeMs = t.ReactionTimeMs,
                estimatedDelayMs = delays.TryGetValue(t.TrialNumber, out var delay) ? delay : (double?)null
            })
        });
    }

    // Uyaranlar arası tahmini gecikme (kayıt zamanlarından hesaplanır).
    [HttpGet("delays")]
    public async Task<IActionResult> GetDelays(
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        CancellationToken ct)
    {
        var error = ValidateFilter(null, null, from, to);
        if (error != null) return error;

        var trials = await _loader.LoadTrialsAsync(new SessionFilter(From: from, To: to), ct);
        return Ok(DelayAnalysis.Build(trials));
    }

    // İstatistiksel analizler (tanımlayıcı, Wilcoxon, t-testi, Friedman, RM-ANOVA, Bonferroni).
    [HttpGet("analysis")]
    public async Task<IActionResult> GetAnalysis(
        [FromQuery] string? metric,
        [FromQuery] string? sessionRule,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        CancellationToken ct)
    {
        var (report, error) = await RunAnalysisAsync(metric, sessionRule, from, to, ct);
        return error ?? Ok(report);
    }

    [HttpGet("export/sessions.csv")]
    public async Task<IActionResult> ExportSessions(
        [FromQuery] string? testType,
        [FromQuery] int? nBackLevel,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] string? participant,
        CancellationToken ct)
    {
        var error = ValidateFilter(testType, nBackLevel, from, to);
        if (error != null) return error;

        var sessions = await _loader.LoadCompletedSessionsAsync(
            new SessionFilter(testType, nBackLevel, from, to, participant), ct);

        var csv = new CsvBuilder(
            "SessionId", "Participant", "TestType", "NBackLevel", "TotalTrials", "CorrectCount",
            "ErrorCount", "AccuracyPercent", "AvgReactionTimeMs", "AvgCorrectReactionTimeMs",
            "DurationMs", "StartedAtUtc", "CompletedAtUtc", "DataNotes", "AvgEstimatedDelayMs");

        foreach (var s in sessions)
        {
            csv.Row(s.SessionId, s.ParticipantCode, s.TestType, s.NBackLevel, s.TotalTrials,
                s.CorrectCount, s.ErrorCount, s.AccuracyPercent, s.AverageReactionTimeMs,
                s.AverageCorrectReactionTimeMs, s.TotalDurationMs, s.StartedAtUtc, s.CompletedAtUtc,
                string.Join(" | ", s.DataNotes), s.AverageEstimatedDelayMs);
        }

        return csv.ToFile($"synnb_sessions_{Stamp()}.csv");
    }

    // Deneme düzeyinde veri: her satır bir deneme, uyarandan önceki tahmini gecikmeyle.
    [HttpGet("export/trials.csv")]
    public async Task<IActionResult> ExportTrials(
        [FromQuery] string? testType,
        [FromQuery] int? nBackLevel,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] string? participant,
        CancellationToken ct)
    {
        var error = ValidateFilter(testType, nBackLevel, from, to);
        if (error != null) return error;

        var trials = await _loader.LoadTrialsAsync(
            new SessionFilter(testType, nBackLevel, from, to, participant), ct);

        var csv = new CsvBuilder(
            "SessionId", "Participant", "TestType", "NBackLevel", "TrialNumber", "Stimulus", "IsTarget",
            "Response", "IsCorrect", "ReactionTimeMs", "EstimatedDelayBeforeStimulusMs", "SavedAtUtc");

        foreach (var t in trials)
        {
            csv.Row(t.Session.SessionId, t.Session.ParticipantCode, t.Session.TestType, t.Session.NBackLevel,
                t.TrialNumber, t.Stimulus, t.IsTarget, t.Response, t.IsCorrect, t.ReactionTimeMs,
                t.EstimatedDelayMs, t.CreatedAtUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", Inv));
        }

        return csv.ToFile($"synnb_trials_{Stamp()}.csv");
    }

    [HttpGet("export/delays.csv")]
    public async Task<IActionResult> ExportDelays(
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        CancellationToken ct)
    {
        var error = ValidateFilter(null, null, from, to);
        if (error != null) return error;

        var trials = await _loader.LoadTrialsAsync(new SessionFilter(From: from, To: to), ct);
        var report = DelayAnalysis.Build(trials);

        var csv = new CsvBuilder("Scope", "NBackLevel", "TestType", "Sessions", "Delays", "MeanMs",
            "MedianMs", "SDMs", "MinMs", "MaxMs", "P95Ms");

        void Add(string scope, int? level, string? type, int sessions, DelayStats d) =>
            csv.Row(scope, level, type, sessions, d.Trials, d.Mean, d.Median, d.StdDev, d.Min, d.Max, d.P95);

        Add("all", null, null, report.Sessions.Count, report.Overall);
        foreach (var row in report.Rows)
            Add(row.Scope, row.NBackLevel, row.TestType, row.Sessions, row.Delay);

        return csv.ToFile($"synnb_estimated_delays_{Stamp()}.csv");
    }

    [HttpGet("export/analysis.csv")]
    public async Task<IActionResult> ExportAnalysis(
        [FromQuery] string? table,
        [FromQuery] string? metric,
        [FromQuery] string? sessionRule,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        CancellationToken ct)
    {
        var (report, error) = await RunAnalysisAsync(metric, sessionRule, from, to, ct);
        if (error != null) return error;

        var csv = (table ?? "pairwise").ToLowerInvariant() switch
        {
            "descriptives" => DescriptivesCsv(report!),
            "pairwise" => PairwiseCsv(report!),
            "omnibus" => OmnibusCsv(report!),
            "cells" => CellsCsv(report!),
            "assumptions-pairwise" => AssumptionsPairwiseCsv(report!),
            "assumptions-omnibus" => AssumptionsOmnibusCsv(report!),
            "assumptions-conditions" => AssumptionsConditionsCsv(report!),
            "outliers" => OutliersCsv(report!),
            "mahalanobis" => MahalanobisCsv(report!),
            "key-findings" => KeyFindingsCsv(report!),
            _ => null
        };

        if (csv == null)
        {
            return BadRequest(new { message = "table: descriptives, pairwise, omnibus, cells, assumptions-pairwise, assumptions-omnibus, assumptions-conditions, outliers, mahalanobis veya key-findings olmalı." });
        }

        return csv.ToFile($"synnb_{table}_{report!.Metric}_{report.SessionRule}_{Stamp()}.csv");
    }

    // Analiz sonuçlarının tamamı (yeniden yüklemek / arşivlemek için).
    [HttpGet("export/analysis.json")]
    public async Task<IActionResult> ExportAnalysisJson(
        [FromQuery] string? metric,
        [FromQuery] string? sessionRule,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        CancellationToken ct)
    {
        var (report, error) = await RunAnalysisAsync(metric, sessionRule, from, to, ct);
        if (error != null) return error;

        var json = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(report,
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)
            {
                WriteIndented = true
            });

        return File(json, "application/json", $"synnb_analysis_{report!.Metric}_{Stamp()}.json");
    }

    // Yazdırılabilir rapor (tarayıcıdan PDF olarak da kaydedilebilir).
    [HttpGet("export/report.html")]
    public async Task<IActionResult> ExportReport(
        [FromQuery] string? metric,
        [FromQuery] string? sessionRule,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        CancellationToken ct)
    {
        var (report, error) = await RunAnalysisAsync(metric, sessionRule, from, to, ct);
        if (error != null) return error;

        var sessions = await _loader.LoadCompletedSessionsAsync(new SessionFilter(From: from, To: to), ct);
        var html = ReportHtml.Build(report!, Summarize(sessions), from, to);

        return File(Encoding.UTF8.GetBytes(html), "text/html; charset=utf-8",
            $"synnb_report_{report!.Metric}_{Stamp()}.html");
    }

    private async Task<(AnalysisReport? Report, IActionResult? Error)> RunAnalysisAsync(
        string? metric, string? sessionRule, DateTime? from, DateTime? to, CancellationToken ct)
    {
        var parsedMetric = (metric ?? "accuracy").Trim().ToLowerInvariant() switch
        {
            "accuracy" => AnalysisMetric.Accuracy,
            "reactiontime" or "reaction" or "rt" => AnalysisMetric.ReactionTime,
            _ => (AnalysisMetric?)null
        };

        var parsedRule = (sessionRule ?? "first").Trim().ToLowerInvariant() switch
        {
            "first" => SessionSelectionRule.First,
            "last" => SessionSelectionRule.Last,
            "mean" => SessionSelectionRule.Mean,
            _ => (SessionSelectionRule?)null
        };

        if (parsedMetric == null)
            return (null, BadRequest(new { message = "metric: accuracy veya reactionTime olmalı." }));

        if (parsedRule == null)
            return (null, BadRequest(new { message = "sessionRule: first, last veya mean olmalı." }));

        var filterError = ValidateFilter(null, null, from, to);
        if (filterError != null) return (null, filterError);

        var sessions = await _loader.LoadCompletedSessionsAsync(new SessionFilter(From: from, To: to), ct);
        var report = _analysis.Analyze(sessions, new AnalysisOptions(parsedMetric.Value, parsedRule.Value));

        return (report, null);
    }

    private IActionResult? ValidateFilter(string? testType, int? nBackLevel, DateTime? from, DateTime? to)
    {
        if (nBackLevel.HasValue && (nBackLevel < 1 || nBackLevel > 3))
            return BadRequest(new { message = "N-Back seviyesi 1 ile 3 arasında olmalı." });

        if (from.HasValue && to.HasValue && from.Value.Date > to.Value.Date)
            return BadRequest(new { message = "Başlangıç tarihi bitiş tarihinden sonra olamaz." });

        if (!string.IsNullOrWhiteSpace(testType) && TestTypes.Normalize(testType) == null)
            return BadRequest(new { message = "Geçersiz test türü." });

        return null;
    }

    public static object Summarize(IReadOnlyList<SessionRecord> sessions)
    {
        var accuracies = sessions.Where(s => s.AccuracyPercent.HasValue).Select(s => s.AccuracyPercent!.Value).ToList();
        var rts = sessions.Where(s => s.AverageReactionTimeMs.HasValue).Select(s => s.AverageReactionTimeMs!.Value).ToList();
        var durations = sessions.Where(s => s.TotalDurationMs.HasValue).Select(s => (double)s.TotalDurationMs!.Value).ToList();
        var totalTrials = sessions.Sum(s => s.TotalTrials);
        var totalCorrect = sessions.Sum(s => s.CorrectCount);

        return new
        {
            totalParticipants = sessions.Select(s => s.ParticipantId).Distinct().Count(),
            completedTests = sessions.Count,
            totalTrials,
            totalCorrect,
            totalErrors = sessions.Sum(s => s.ErrorCount),
            // Tüm denemeler üzerinden genel doğruluk.
            overallAccuracyPercent = totalTrials > 0 ? Math.Round(totalCorrect * 100.0 / totalTrials, 2) : (double?)null,
            // Oturum doğruluklarının ortalaması.
            averageAccuracyPercent = accuracies.Count > 0 ? Math.Round(accuracies.Average(), 2) : (double?)null,
            averageReactionTimeMs = rts.Count > 0 ? Math.Round(rts.Average(), 2) : (double?)null,
            averageDurationMs = durations.Count > 0 ? Math.Round(durations.Average(), 0) : (double?)null,
            sessionsWithDataNotes = sessions.Count(s => s.DataNotes.Count > 0)
        };
    }

    private static object ToRow(SessionRecord s) => new
    {
        id = s.SessionId,
        participantCode = s.ParticipantCode,
        testType = s.TestType,
        nBackLevel = s.NBackLevel,
        totalTrials = s.TotalTrials,
        correctCount = s.CorrectCount,
        errorCount = s.ErrorCount,
        unansweredCount = s.UnansweredCount,
        accuracyPercent = s.AccuracyPercent,
        averageReactionTimeMs = s.AverageReactionTimeMs,
        averageCorrectReactionTimeMs = s.AverageCorrectReactionTimeMs,
        totalDurationMs = s.TotalDurationMs,
        startedAtUtc = s.StartedAtUtc,
        completedAtUtc = s.CompletedAtUtc,
        dataNotes = s.DataNotes
    };

    private static string Stamp() => DateTime.UtcNow.ToString("yyyyMMdd_HHmm", Inv);

    private static CsvBuilder DescriptivesCsv(AnalysisReport r)
    {
        var csv = new CsvBuilder("Scope", "NBackLevel", "TestType", "N", "Mean", "Median", "SD", "Min", "Max",
            "CorrectMean", "ErrorMean", "CorrectTotal", "ErrorTotal");

        void Add(string scope, IEnumerable<DescriptiveRow> rows)
        {
            foreach (var d in rows)
                csv.Row(scope, d.NBackLevel, d.TestType, d.N, d.Mean, d.Median, d.StdDev, d.Min, d.Max,
                    d.CorrectMean, d.ErrorMean, d.CorrectTotal, d.ErrorTotal);
        }

        Add("level x test type", r.Descriptives);
        Add("test type (all levels)", r.DescriptivesByTestType);
        Add("level (all test types)", r.DescriptivesByLevel);
        return csv;
    }

    private static CsvBuilder PairwiseCsv(AnalysisReport r)
    {
        var csv = new CsvBuilder("Scope", "NBackLevel", "ConditionA", "ConditionB", "N", "MeanA", "MeanB",
            "MeanDiff(B-A)", "MedianDiff(B-A)", "Comparisons", "Wilcoxon_W", "Wilcoxon_Method",
            "Wilcoxon_p", "Wilcoxon_p_Bonferroni", "Wilcoxon_Significant", "t", "df", "t_p",
            "t_p_Bonferroni", "t_Significant", "CohenDz");

        foreach (var p in r.Pairwise)
            csv.Row(p.Scope, p.NBackLevel, p.ConditionA, p.ConditionB, p.N, p.MeanA, p.MeanB,
                p.MeanDifference, p.MedianDifference, p.Comparisons, p.WilcoxonW, p.WilcoxonMethod,
                p.Wilcoxon.PValue, p.Wilcoxon.PBonferroni, p.Wilcoxon.Significant, p.T, p.Df,
                p.TTest.PValue, p.TTest.PBonferroni, p.TTest.Significant, p.CohenDz);

        return csv;
    }

    private static CsvBuilder OmnibusCsv(AnalysisReport r)
    {
        var csv = new CsvBuilder("Scope", "NBackLevel", "Comparison", "N", "Friedman_Chi2", "Friedman_df",
            "Friedman_p", "KendallW", "ANOVA_F", "ANOVA_df1", "ANOVA_df2", "ANOVA_p", "PartialEtaSquared");

        foreach (var o in r.Omnibus)
            csv.Row(o.Scope, o.NBackLevel, o.Label, o.N, o.Friedman.ChiSquare, o.Friedman.Df,
                o.Friedman.PValue, o.Friedman.KendallW, o.Anova.F, o.Anova.DfNum, o.Anova.DfDen,
                o.Anova.PValue, o.Anova.PartialEtaSquared);

        return csv;
    }

    private static CsvBuilder CellsCsv(AnalysisReport r)
    {
        var csv = new CsvBuilder("Participant", "TestType", "NBackLevel", r.Metric, "CorrectCount",
            "ErrorCount", "SessionsAvailable");

        foreach (var c in r.Cells)
            csv.Row(c.ParticipantCode, c.TestType, c.NBackLevel, c.Value, c.CorrectCount, c.ErrorCount,
                c.SessionsAvailable);

        return csv;
    }

    private static CsvBuilder AssumptionsPairwiseCsv(AnalysisReport r)
    {
        var csv = new CsvBuilder("Scope", "NBackLevel", "ConditionA", "ConditionB", "N",
            "ShapiroW_Differences", "ShapiroP_Differences", "DifferencesNormal", "ZeroDifferences",
            "RecommendedTest", "Reasons");

        foreach (var p in r.Assumptions.Pairwise)
            csv.Row(p.Scope, p.NBackLevel, p.ConditionA, p.ConditionB, p.N, p.ShapiroW, p.ShapiroP,
                p.DifferencesNormal, p.ZeroDifferences, p.Recommended, string.Join(" | ", p.Reasons));

        return csv;
    }

    private static CsvBuilder AssumptionsOmnibusCsv(AnalysisReport r)
    {
        var csv = new CsvBuilder("Scope", "NBackLevel", "Comparison", "N", "MinConditionShapiroP",
            "LeastNormalCondition", "MauchlyW", "Mauchly_Chi2", "Mauchly_df", "Mauchly_p",
            "GreenhouseGeisserEpsilon", "SphericityMet", "RMANOVA_GG_p", "RecommendedTest", "Reasons");

        foreach (var o in r.Assumptions.Omnibus)
            csv.Row(o.Scope, o.NBackLevel, o.Label, o.N, o.MinConditionShapiroP, o.LeastNormalCondition,
                o.Sphericity.MauchlyW, o.Sphericity.ChiSquare, o.Sphericity.Df, o.Sphericity.PValue,
                o.Sphericity.GreenhouseGeisserEpsilon, o.SphericityMet, o.GreenhouseGeisserP,
                o.Recommended, string.Join(" | ", o.Reasons));

        return csv;
    }

    private static CsvBuilder AssumptionsConditionsCsv(AnalysisReport r)
    {
        var csv = new CsvBuilder("NBackLevel", "TestType", "N", "ShapiroW", "ShapiroP", "Normal",
            "Skewness", "CeilingPercent", "FloorPercent");

        foreach (var c in r.Assumptions.Conditions)
            csv.Row(c.NBackLevel, c.TestType, c.N, c.ShapiroW, c.ShapiroP, c.Normal, c.Skewness,
                c.CeilingPercent, c.FloorPercent);

        return csv;
    }

    private static CsvBuilder OutliersCsv(AnalysisReport r)
    {
        var csv = new CsvBuilder("Participant", "NBackLevel", "TestType", r.Metric, "ZScore",
            $"ZFlag_abs_gt_{r.Outliers.ZThreshold.ToString(Inv)}", "GrubbsFlag", "GrubbsG", "GrubbsCritical",
            "BoxPlotFlag_1.5IQR");

        foreach (var o in r.Outliers.Flagged)
            csv.Row(o.ParticipantCode, o.NBackLevel, o.TestType, o.Value, o.ZScore, o.ZFlag, o.GrubbsFlag,
                o.GrubbsG, o.GrubbsCritical, o.BoxPlotFlag);

        return csv;
    }

    private static CsvBuilder KeyFindingsCsv(AnalysisReport r)
    {
        var k = r.KeyFindings;
        var csv = new CsvBuilder("Section", "Rank", "TestType", r.Metric, "Significant", "Text");

        csv.Row("headline", null, k.BestTestType, k.BestMean, k.BestIsSignificant, k.Headline);
        foreach (var rank in k.Ranking)
            csv.Row("ranking", rank.Rank, rank.TestType, rank.Mean, null, null);
        foreach (var item in k.Items)
            csv.Row(item.Kind, null, null, null, item.Significant, item.Text);

        return csv;
    }

    private static CsvBuilder MahalanobisCsv(AnalysisReport r)
    {
        var csv = new CsvBuilder("Set", "Variables", "N", "df", "CriticalChi2", "Computed", "Participant",
            "MahalanobisD2", "PValue", "Flag", "Message");

        foreach (var set in r.Outliers.Multivariate)
        {
            var vars = string.Join(" | ", set.Variables);
            if (!set.Computed || set.Rows.Count == 0)
            {
                csv.Row(set.Label, vars, set.N, set.Df, set.CriticalValue, set.Computed, null, null, null, null,
                    set.Message);
                continue;
            }

            foreach (var row in set.Rows)
                csv.Row(set.Label, vars, set.N, set.Df, set.CriticalValue, set.Computed, row.ParticipantCode,
                    row.DSquared, row.PValue, row.Flag, set.Message);
        }

        return csv;
    }

    private sealed class CsvBuilder
    {
        private readonly StringBuilder _sb = new();

        public CsvBuilder(params string[] headers) => Row(headers.Cast<object?>().ToArray());

        public void Row(params object?[] values)
        {
            _sb.AppendLine(string.Join(",", values.Select(Format)));
        }

        private static string Format(object? value)
        {
            var text = value switch
            {
                null => "",
                double d => double.IsFinite(d) ? d.ToString("G10", Inv) : "",
                DateTime dt => dt.ToString("yyyy-MM-ddTHH:mm:ssZ", Inv),
                bool b => b ? "true" : "false",
                IFormattable f => f.ToString(null, Inv),
                _ => value.ToString() ?? ""
            };

            // Excel formül enjeksiyonunu önle.
            if (text.Length > 0 && "=+-@".Contains(text[0]) && !double.TryParse(text, NumberStyles.Float, Inv, out _))
            {
                text = "'" + text;
            }

            return text.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0
                ? "\"" + text.Replace("\"", "\"\"") + "\""
                : text;
        }

        public FileContentResult ToFile(string name)
        {
            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(_sb.ToString())).ToArray();
            return new FileContentResult(bytes, "text/csv; charset=utf-8") { FileDownloadName = name };
        }
    }
}
