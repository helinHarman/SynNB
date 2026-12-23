using SynNB.Api.Services.Analysis;

public class ResearchAnalysisServiceTests
{
    private static int _id;

    private static SessionRecord Session(string participant, string type, int level, int correct, int day) =>
        new(++_id, participant.GetHashCode(), participant, type, level, 20, correct, 20 - correct, 0,
            correct * 5.0, 600 + level * 50, 600, 60000,
            new DateTime(2026, 12, day, 10, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, day, 10, 5, 0, DateTimeKind.Utc),
            Array.Empty<string>());

    private static List<SessionRecord> CompleteParticipant(string code, int baseCorrect)
    {
        var list = new List<SessionRecord>();
        foreach (var level in TestTypes.Levels)
            for (var t = 0; t < TestTypes.All.Length; t++)
                list.Add(Session(code, TestTypes.All[t], level, baseCorrect - level - (t % 2), 10));
        return list;
    }

    [Fact]
    public void Repeated_sessions_follow_the_selected_rule()
    {
        var sessions = CompleteParticipant("P001", 19);
        sessions.Add(Session("P001", "Standard", 1, 10, 20)); // later, worse session

        var service = new ResearchAnalysisService();
        double Cell(SessionSelectionRule rule) => service
            .Analyze(sessions, new AnalysisOptions(SessionRule: rule))
            .Cells.Single(c => c.TestType == "Standard" && c.NBackLevel == 1).Value;

        Assert.Equal(90.0, Cell(SessionSelectionRule.First));
        Assert.Equal(50.0, Cell(SessionSelectionRule.Last));
        Assert.Equal(70.0, Cell(SessionSelectionRule.Mean));
    }

    [Fact]
    public void Incomplete_participants_are_left_out_of_paired_tests_and_reported()
    {
        var sessions = new List<SessionRecord>();
        for (var p = 1; p <= 6; p++) sessions.AddRange(CompleteParticipant($"P{p:D3}", 18 + p % 3));
        sessions.Add(Session("P007", "Standard", 1, 15, 11)); // only one condition

        var report = new ResearchAnalysisService().Analyze(sessions, new AnalysisOptions());

        Assert.Equal(7, report.Sample.ParticipantsWithData);
        Assert.Equal(6, report.Sample.ParticipantsWithAllConditions);
        Assert.Contains(report.Sample.IncompleteParticipants, p => p.ParticipantCode == "P007" && p.CompletedCells == 1);

        // P007 has a Standard 1-Back value but no partner condition: N stays 6 everywhere.
        Assert.All(report.Pairwise, row => Assert.Equal(6, row.N));
        Assert.All(report.Omnibus, row => Assert.Equal(6, row.N));
        Assert.Equal(7, report.Descriptives.Single(d => d.NBackLevel == 1 && d.TestType == "Standard").N);
    }

    [Fact]
    public void Diagnostics_flag_an_extreme_participant_and_recommend_tests()
    {
        var sessions = new List<SessionRecord>();
        var baseCorrect = new[] { 17, 18, 19, 18, 17, 19, 18, 17, 19, 18 };
        for (var p = 0; p < baseCorrect.Length; p++)
            sessions.AddRange(CompleteParticipant($"P{p + 1:D3}", baseCorrect[p]));

        // P011 is complete but scores far below everyone on Standard 1-Back.
        var odd = CompleteParticipant("P011", 18);
        odd[0] = Session("P011", "Standard", 1, 3, 10);
        sessions.AddRange(odd);

        var report = new ResearchAnalysisService().Analyze(sessions, new AnalysisOptions());

        Assert.Contains(report.Outliers.Flagged, o =>
            o.ParticipantCode == "P011" && o.NBackLevel == 1 && o.TestType == "Standard" && o.GrubbsFlag && o.BoxPlotFlag);
        Assert.DoesNotContain(report.Outliers.Flagged, o => o.ParticipantCode != "P011" && o.GrubbsFlag);

        // Flagged values stay in the analysis.
        Assert.Equal(11, report.Descriptives.Single(d => d.NBackLevel == 1 && d.TestType == "Standard").N);

        Assert.NotEmpty(report.Assumptions.Pairwise);
        Assert.All(report.Assumptions.Pairwise, p =>
            Assert.Contains(p.Recommended, new[] { "Paired t-test", "Wilcoxon signed-rank" }));
        Assert.All(report.Assumptions.Omnibus, o => Assert.NotEmpty(o.Reasons));
        Assert.Equal(report.Omnibus.Count, report.Assumptions.Omnibus.Count);

        // 12 variables need more than 13 participants: the full profile is reported as not computable.
        var full = report.Outliers.Multivariate.Single(m => m.Df == 12);
        Assert.False(full.Computed);
    }

    [Fact]
    public void Key_findings_name_the_best_test_type_from_the_data()
    {
        var sessions = new List<SessionRecord>();
        var noise = new[] { 0, 1, -1, 2, 0, -2, 1, 0, -1, 1, 2, 0 };
        for (var p = 0; p < 12; p++)
            foreach (var level in TestTypes.Levels)
                for (var t = 0; t < TestTypes.All.Length; t++)
                {
                    var bonus = TestTypes.All[t] == "Gamified" ? 4 : 0;
                    var correct = Math.Clamp(15 - level + bonus + (noise[(p + t + level) % noise.Length] > 0 ? 1 : 0), 0, 20);
                    sessions.Add(Session($"P{p + 1:D3}", TestTypes.All[t], level, correct, 10));
                }

        var findings = new ResearchAnalysisService().Analyze(sessions, new AnalysisOptions()).KeyFindings;

        Assert.Equal("Gamified", findings.BestTestType);
        Assert.Equal(1, findings.Ranking.Single(r => r.TestType == "Gamified").Rank);
        Assert.True(findings.BestIsSignificant);
        Assert.Contains("Gamified", findings.Headline);
        Assert.Contains(findings.Items, i => i.Kind == "levels" && i.Text.StartsWith("Accuracy decreased"));
    }

    [Fact]
    public void Key_findings_report_too_little_data()
    {
        var sessions = CompleteParticipant("P001", 18);
        var findings = new ResearchAnalysisService().Analyze(sessions, new AnalysisOptions()).KeyFindings;

        Assert.Null(findings.BestTestType);
        Assert.Empty(findings.Ranking);
    }

    [Fact]
    public void Delays_are_estimated_from_save_times_and_reaction_times()
    {
        var start = new DateTime(2026, 12, 15, 18, 9, 27, DateTimeKind.Utc);
        var delays = DelayAnalysis.EstimateDelays(new (int, DateTime, double?)[]
        {
            (1, start, 4710),
            (2, start.AddMilliseconds(11954), 11281),
            (3, start.AddMilliseconds(12954), null),   // no reaction time
            (4, start.AddMilliseconds(13954), 1200),   // longer than the interval: not usable
            (6, start.AddMilliseconds(16954), 500)     // trial 5 is missing
        });

        Assert.Equal(new[] { 2 }, delays.Keys);
        Assert.Equal(673, delays[2], 6);
    }

    [Theory]
    [InlineData("Spatial-Gamified", "Spatial Gamified")]
    [InlineData(" spatial_gamified ", "Spatial Gamified")]
    [InlineData("standard", "Standard")]
    [InlineData("Unknown", null)]
    public void Test_type_names_are_normalised(string input, string? expected)
        => Assert.Equal(expected, TestTypes.Normalize(input));
}
