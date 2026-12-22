using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace SynNB.Api.Services.Analysis;

// Analiz sonuçlarını tek dosyalık, yazdırılabilir bir HTML rapora dönüştürür.
public static class ReportHtml
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("en-GB");
    private static readonly string[] Colors = { "#257de0", "#f47230", "#00b894", "#f2a600" };

    private const string Style = """
<style>
body{font-family:Segoe UI,Arial,sans-serif;color:#1f2937;max-width:1100px;margin:32px auto;padding:0 24px;line-height:1.45}
h1{margin-bottom:4px}h2{margin-top:36px;border-bottom:2px solid #e5e7eb;padding-bottom:6px}
.meta{color:#6b7280}.cards{display:grid;grid-template-columns:repeat(3,1fr);gap:12px;margin-top:16px}
.card{border:1px solid #e5e7eb;border-radius:10px;padding:12px}.card b{display:block;font-size:22px}
table{border-collapse:collapse;width:100%;margin-top:12px;font-size:13px}th,td{border:1px solid #e5e7eb;padding:6px 8px;text-align:right}
th{background:#f3f4f6}td:first-child,th:first-child,td.l,th.l{text-align:left}.sig{color:#b91c1c}
.note{background:#f9fafb;border-left:4px solid #2563eb;padding:8px 12px;margin:8px 0}
@media print{body{margin:0}h2{page-break-after:avoid}table{page-break-inside:auto}}
</style>
""";

    private static string E(object? value) => WebUtility.HtmlEncode(value?.ToString() ?? "");

    private static string N(double? value, int digits = 2)
        => value.HasValue && double.IsFinite(value.Value) ? value.Value.ToString("N" + digits, Tr) : "—";

    private static string P(double? value)
    {
        if (!value.HasValue) return "—";
        return value.Value < 0.001 ? "< 0.001" : value.Value.ToString("0.000", Tr);
    }

    private static string Sig(bool? significant)
        => significant switch { true => "<b class=\"sig\">Significant</b>", false => "Not significant", _ => "—" };

    public static string Build(AnalysisReport r, object summary, DateTime? from, DateTime? to)
    {
        var s = JsonSerializer.SerializeToElement(summary, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        double? Get(string name) =>
            s.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;

        var ruleText = r.SessionRule switch
        {
            "first" => "first completed session",
            "last" => "last completed session",
            _ => "mean of sessions"
        };

        var range = from.HasValue || to.HasValue
            ? $"{from?.ToString("dd.MM.yyyy", Tr) ?? "start"} – {to?.ToString("dd.MM.yyyy", Tr) ?? "today"}"
            : "All dates";

        var html = new StringBuilder();
        html.Append($$"""
<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8">
<title>SynNB Research Report – {{E(r.MetricLabel)}}</title>
{{Style}}</head><body>
<h1>SynNB Research Report</h1>
<div class="meta">Generated: {{E(r.GeneratedAtUtc.ToString("dd.MM.yyyy HH:mm", Tr))}} UTC · Date range: {{E(range)}} ·
Measure: {{E(r.MetricLabel)}} ({{E(r.Unit)}}) · Repeated sessions: {{E(ruleText)}} · α = {{N(r.Alpha, 2)}}</div>
<div class="cards">
<div class="card">Participants<b>{{N(Get("totalParticipants"), 0)}}</b></div>
<div class="card">Completed tests<b>{{N(Get("completedTests"), 0)}}</b></div>
<div class="card">Total trials<b>{{N(Get("totalTrials"), 0)}}</b></div>
<div class="card">Overall accuracy<b>{{N(Get("overallAccuracyPercent"), 1)}} %</b></div>
<div class="card">Avg. reaction time<b>{{N(Get("averageReactionTimeMs"), 0)}} ms</b></div>
<div class="card">Avg. test duration<b>{{N(Get("averageDurationMs") / 1000.0, 1)}} s</b></div>
</div>
<h2>Sample</h2>
<p>Participants with data: <b>{{r.Sample.ParticipantsWithData}}</b> · Completed all 12 conditions: <b>{{r.Sample.ParticipantsWithAllConditions}}</b>
· Conditions with repeated sessions: <b>{{r.Sample.CellsWithMultipleSessions}}</b></p>
""");

        foreach (var note in r.Notes)
        {
            html.Append($"<div class=\"note\">{E(note)}</div>");
        }

        if (r.Sample.IncompleteParticipants.Count > 0)
        {
            html.Append("<table><tr><th>Participant</th><th>Completed conditions</th><th class=\"l\">Missing conditions</th></tr>");
            foreach (var p in r.Sample.IncompleteParticipants)
            {
                html.Append($"<tr><td>{E(p.ParticipantCode)}</td><td>{p.CompletedCells} / {r.Sample.TotalConditions}</td>" +
                            $"<td class=\"l\">{E(string.Join(", ", p.MissingConditions))}</td></tr>");
            }
            html.Append("</table>");
        }

        var k = r.KeyFindings;
        html.Append($"<h2>Key findings – {E(r.MetricLabel)}</h2><p><b>{E(k.Headline)}</b></p><ul>");
        foreach (var item in k.Items)
            html.Append($"<li>{E(item.Text)}</li>");
        html.Append("</ul>");

        html.Append($"<h2>Descriptive statistics – {E(r.MetricLabel)}</h2>");
        html.Append(BarChart(r));
        html.Append("<table><tr><th>Level</th><th class=\"l\">Test type</th><th>N</th><th>Mean</th><th>Median</th><th>SD</th>" +
                    "<th>Min</th><th>Max</th><th>Correct (mean)</th><th>Errors (mean)</th></tr>");
        foreach (var d in r.Descriptives)
        {
            html.Append($"<tr><td>{d.NBackLevel}-Back</td><td class=\"l\">{E(d.TestType)}</td><td>{d.N}</td><td>{N(d.Mean)}</td>" +
                        $"<td>{N(d.Median)}</td><td>{N(d.StdDev)}</td><td>{N(d.Min)}</td><td>{N(d.Max)}</td>" +
                        $"<td>{N(d.CorrectMean)}</td><td>{N(d.ErrorMean)}</td></tr>");
        }
        html.Append("</table>");

        html.Append("<h2>Friedman test and repeated measures ANOVA</h2><table><tr><th>Comparison</th><th>N</th>" +
                    "<th>χ²</th><th>df</th><th>p</th><th>Kendall's W</th><th>Result</th><th>F</th><th>df</th><th>p</th>" +
                    "<th>Partial η²</th><th>Result</th></tr>");
        foreach (var o in r.Omnibus)
        {
            html.Append($"<tr><td>{E(o.Label)}</td><td>{o.N}</td><td>{N(o.Friedman.ChiSquare, 3)}</td><td>{o.Friedman.Df}</td>" +
                        $"<td>{P(o.Friedman.PValue)}</td><td>{N(o.Friedman.KendallW, 3)}</td><td>{Sig(o.FriedmanSignificant)}</td>" +
                        $"<td>{N(o.Anova.F, 3)}</td><td>{o.Anova.DfNum}, {o.Anova.DfDen}</td><td>{P(o.Anova.PValue)}</td>" +
                        $"<td>{N(o.Anova.PartialEtaSquared, 3)}</td><td>{Sig(o.AnovaSignificant)}</td></tr>");
        }
        html.Append("</table>");

        foreach (var group in r.Pairwise.GroupBy(p => (p.Scope, p.NBackLevel)))
        {
            var title = group.Key.Scope switch
            {
                "level" => $"{group.Key.NBackLevel}-Back: pairwise comparisons",
                "test-types" => "Test types (mean of levels): pairwise comparisons",
                _ => "N-Back levels (mean of test types): pairwise comparisons"
            };

            html.Append($"<h2>{E(title)}</h2><p class=\"meta\">Difference = B − A. Bonferroni correction: p × {group.First().Comparisons}.</p>");
            html.Append("<table><tr><th>A</th><th class=\"l\">B</th><th>N</th><th>Mean A</th><th>Mean B</th><th>Mean diff</th>" +
                        "<th>Wilcoxon W</th><th>p</th><th>p (Bonf.)</th><th>Result</th><th>t</th><th>df</th><th>p</th>" +
                        "<th>p (Bonf.)</th><th>Cohen's dz</th><th>Result</th></tr>");
            foreach (var p in group)
            {
                html.Append($"<tr><td>{E(p.ConditionA)}</td><td class=\"l\">{E(p.ConditionB)}</td><td>{p.N}</td>" +
                            $"<td>{N(p.MeanA)}</td><td>{N(p.MeanB)}</td><td>{N(p.MeanDifference)}</td><td>{N(p.WilcoxonW, 1)}</td>" +
                            $"<td>{P(p.Wilcoxon.PValue)}</td><td>{P(p.Wilcoxon.PBonferroni)}</td><td>{Sig(p.Wilcoxon.Significant)}</td>" +
                            $"<td>{N(p.T, 3)}</td><td>{p.Df?.ToString() ?? "—"}</td><td>{P(p.TTest.PValue)}</td>" +
                            $"<td>{P(p.TTest.PBonferroni)}</td><td>{N(p.CohenDz, 2)}</td><td>{Sig(p.TTest.Significant)}</td></tr>");
            }
            html.Append("</table>");
        }

        AppendDiagnostics(html, r);

        html.Append("""
<h2>Method</h2>
<p>Values are calculated from the trial records of completed sessions in the SynNB database.
The Wilcoxon signed-rank test follows the SciPy defaults (zero differences dropped, no continuity correction, two-sided;
exact distribution or exact permutation for small samples). In the paired t-test, Cohen's dz = mean difference / SD of differences.
The Friedman test is tie-corrected and Kendall's W = χ² / (N·(k−1)). The repeated measures ANOVA table shows uncorrected p values; the assumptions section gives Mauchly's test and the Greenhouse-Geisser corrected p.
Outliers are flagged only and are never removed from the analysis automatically.</p>
</body></html>
""");

        return html.ToString();
    }

    private static void AppendDiagnostics(StringBuilder html, AnalysisReport r)
    {
        var a = r.Assumptions;
        html.Append("<h2>Assumptions and recommended tests</h2>");
        if (a.Warnings.Count > 0)
        {
            html.Append("<ul>");
            foreach (var w in a.Warnings)
                html.Append($"<li><b>{E(w.Severity)}:</b> {E(w.Message)}</li>");
            html.Append("</ul>");
        }

        html.Append("<table><tr><th>Comparison</th><th>N</th><th>Min Shapiro p</th><th>Mauchly W</th><th>Mauchly p</th>" +
                    "<th>GG ε</th><th>RM-ANOVA p (GG)</th><th class=\"l\">Recommended</th><th class=\"l\">Why</th></tr>");
        foreach (var o in a.Omnibus)
        {
            html.Append($"<tr><td>{E(o.Label)}</td><td>{o.N}</td><td>{P(o.MinConditionShapiroP)}</td>" +
                        $"<td>{N(o.Sphericity.MauchlyW, 3)}</td><td>{P(o.Sphericity.PValue)}</td>" +
                        $"<td>{N(o.Sphericity.GreenhouseGeisserEpsilon, 3)}</td><td>{P(o.GreenhouseGeisserP)}</td>" +
                        $"<td class=\"l\"><b>{E(o.Recommended)}</b></td><td class=\"l\">{E(string.Join(" ", o.Reasons))}</td></tr>");
        }
        html.Append("</table>");

        html.Append("<h2>Pairwise comparisons: which test to report</h2>" +
                    "<table><tr><th>Comparison</th><th>A</th><th class=\"l\">B</th><th>N</th><th>Shapiro W (diff.)</th>" +
                    "<th>p</th><th class=\"l\">Recommended</th></tr>");
        foreach (var p in a.Pairwise)
        {
            var scope = p.Scope switch
            {
                "level" => $"{p.NBackLevel}-Back",
                "test-types" => "Test types",
                _ => "N-Back levels"
            };
            html.Append($"<tr><td>{E(scope)}</td><td>{E(p.ConditionA)}</td><td class=\"l\">{E(p.ConditionB)}</td><td>{p.N}</td>" +
                        $"<td>{N(p.ShapiroW, 3)}</td><td>{P(p.ShapiroP)}</td><td class=\"l\">{E(p.Recommended)}</td></tr>");
        }
        html.Append("</table>");

        var o2 = r.Outliers;
        html.Append($"<h2>Outliers</h2><p class=\"meta\">z-score |z| &gt; {N(o2.ZThreshold)}, Grubbs test (α = {N(o2.GrubbsAlpha)}), " +
                    $"box plot 1.5 × IQR, Mahalanobis D² against χ² (p &lt; {N(o2.MahalanobisAlpha, 3)}).</p>");
        if (o2.Flagged.Count == 0)
        {
            html.Append("<p>No value was flagged by the univariate methods.</p>");
        }
        else
        {
            html.Append("<table><tr><th>Participant</th><th>Level</th><th class=\"l\">Test type</th><th>Value</th><th>z</th>" +
                        "<th>z rule</th><th>Grubbs</th><th>Box plot</th></tr>");
            foreach (var f in o2.Flagged)
            {
                html.Append($"<tr><td>{E(f.ParticipantCode)}</td><td>{f.NBackLevel}-Back</td><td class=\"l\">{E(f.TestType)}</td>" +
                            $"<td>{N(f.Value)}</td><td>{N(f.ZScore)}</td><td>{Flag(f.ZFlag)}</td><td>{Flag(f.GrubbsFlag)}</td>" +
                            $"<td>{Flag(f.BoxPlotFlag)}</td></tr>");
            }
            html.Append("</table>");
        }

        html.Append("<table><tr><th class=\"l\">Mahalanobis set</th><th>N</th><th>df</th><th>Critical χ²</th>" +
                    "<th class=\"l\">Flagged participants</th></tr>");
        foreach (var m in o2.Multivariate)
        {
            var flagged = m.Computed
                ? string.Join(", ", m.Rows.Where(x => x.Flag).Select(x => $"{x.ParticipantCode} (D² {N(x.DSquared)})"))
                : m.Message ?? "Not computed";
            html.Append($"<tr><td class=\"l\">{E(m.Label)}</td><td>{m.N}</td><td>{m.Df}</td><td>{N(m.CriticalValue)}</td>" +
                        $"<td class=\"l\">{E(flagged.Length == 0 ? "None" : flagged)}</td></tr>");
        }
        html.Append("</table>");

        if (o2.Notes.Count > 0)
            html.Append("<p class=\"meta\">" + E(string.Join(" ", o2.Notes)) + "</p>");
    }

    private static string Flag(bool flag) => flag ? "Yes" : "—";

    private static string BarChart(AnalysisReport r)
    {
        const int width = 720, height = 260, left = 50, bottom = 30, top = 20;
        var means = r.Descriptives.Where(d => d.Mean.HasValue).ToList();
        if (means.Count == 0) return "";

        var max = r.Unit == "%" ? 100.0 : Math.Ceiling(means.Max(d => d.Mean!.Value) * 1.15 / 100) * 100;
        if (max <= 0) max = 1;

        var plotH = height - bottom - top;
        var groupW = (width - left) / 3.0;
        var barW = groupW / 6.0;
        var svg = new StringBuilder($"<svg width=\"{width}\" height=\"{height + 30}\" role=\"img\" aria-label=\"Mean {E(r.MetricLabel)}\">");

        for (var g = 0; g <= 4; g++)
        {
            var y = top + plotH - plotH * g / 4.0;
            svg.Append($"<line x1=\"{left}\" x2=\"{width}\" y1=\"{y:0.#}\" y2=\"{y:0.#}\" stroke=\"#e5e7eb\"/>");
            svg.Append($"<text x=\"{left - 6}\" y=\"{y + 4:0.#}\" font-size=\"11\" text-anchor=\"end\" fill=\"#6b7280\">{N(max * g / 4.0, 0)}</text>");
        }

        for (var li = 0; li < 3; li++)
        {
            var level = li + 1;
            for (var ti = 0; ti < TestTypes.All.Length; ti++)
            {
                var d = r.Descriptives.FirstOrDefault(x => x.NBackLevel == level && x.TestType == TestTypes.All[ti]);
                if (d?.Mean == null) continue;
                var h = plotH * Math.Min(1.0, d.Mean.Value / max);
                var x = left + li * groupW + barW + ti * barW;
                svg.Append($"<rect x=\"{x:0.#}\" y=\"{top + plotH - h:0.#}\" width=\"{barW - 2:0.#}\" height=\"{h:0.#}\" rx=\"3\" fill=\"{Colors[ti]}\">" +
                           $"<title>{E(TestTypes.All[ti])} {level}-Back: {N(d.Mean)}</title></rect>");
            }

            svg.Append($"<text x=\"{left + li * groupW + groupW / 2:0.#}\" y=\"{height - 8}\" font-size=\"12\" text-anchor=\"middle\">{level}-Back</text>");
        }

        for (var ti = 0; ti < TestTypes.All.Length; ti++)
        {
            var x = left + ti * 160;
            svg.Append($"<rect x=\"{x}\" y=\"{height + 8}\" width=\"12\" height=\"12\" fill=\"{Colors[ti]}\"/>" +
                       $"<text x=\"{x + 18}\" y=\"{height + 18}\" font-size=\"12\">{E(TestTypes.All[ti])}</text>");
        }

        return svg.Append("</svg>").ToString();
    }
}
