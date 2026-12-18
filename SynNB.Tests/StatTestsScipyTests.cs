using System.Text.Json;
using SynNB.Api.Services.Statistics;

// scipy_reference_cases.json, generate_reference_cases.py ile SciPy'den üretilir.
// Her test C# sonucunu SciPy sonucu ile karşılaştırır.
public class StatTestsScipyTests
{
    private static readonly JsonElement Cases = JsonDocument
        .Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "scipy_reference_cases.json")))
        .RootElement;

    private static double[] Arr(JsonElement e) => e.EnumerateArray().Select(x => x.GetDouble()).ToArray();

    private static double[,] Matrix(JsonElement e)
    {
        var rows = e.EnumerateArray().Select(Arr).ToArray();
        var m = new double[rows.Length, rows[0].Length];
        for (var i = 0; i < rows.Length; i++)
            for (var j = 0; j < rows[0].Length; j++)
                m[i, j] = rows[i][j];
        return m;
    }

    private static void Close(double expected, double? actual, double relTol = 1e-6, double absTol = 1e-10)
    {
        Assert.NotNull(actual);
        var diff = Math.Abs(expected - actual!.Value);
        Assert.True(diff <= absTol || diff <= relTol * Math.Abs(expected),
            $"expected {expected}, got {actual}");
    }

    [Fact]
    public void Wilcoxon_matches_scipy()
    {
        foreach (var c in Cases.GetProperty("wilcoxon").EnumerateArray())
        {
            var r = StatTests.Wilcoxon(Arr(c.GetProperty("a")), Arr(c.GetProperty("b")));
            Close(c.GetProperty("stat").GetDouble(), r.Statistic);
            Close(c.GetProperty("p").GetDouble(), r.PValue);
        }
    }

    [Fact]
    public void PairedTTest_matches_scipy()
    {
        foreach (var c in Cases.GetProperty("ttest").EnumerateArray())
        {
            var r = StatTests.PairedTTest(Arr(c.GetProperty("a")), Arr(c.GetProperty("b")));
            Close(c.GetProperty("t").GetDouble(), r.T);
            Close(c.GetProperty("p").GetDouble(), r.PValue);
            Close(c.GetProperty("dz").GetDouble(), r.CohenDz);
        }
    }

    [Fact]
    public void Friedman_matches_scipy()
    {
        foreach (var c in Cases.GetProperty("friedman").EnumerateArray())
        {
            var r = StatTests.Friedman(Matrix(c.GetProperty("m")));
            Close(c.GetProperty("chi2").GetDouble(), r.ChiSquare);
            Close(c.GetProperty("p").GetDouble(), r.PValue);
        }
    }

    [Fact]
    public void RepeatedMeasuresAnova_matches_reference()
    {
        foreach (var c in Cases.GetProperty("anova").EnumerateArray())
        {
            var r = StatTests.RepeatedMeasuresAnova(Matrix(c.GetProperty("m")));
            Close(c.GetProperty("f").GetDouble(), r.F);
            Close(c.GetProperty("p").GetDouble(), r.PValue);
            Close(c.GetProperty("eta").GetDouble(), r.PartialEtaSquared);
        }
    }

    [Fact]
    public void Describe_uses_sample_standard_deviation()
    {
        var d = StatTests.Describe(new double[] { 90, 85, 75, 95 });
        Assert.Equal(86.25, d.Mean!.Value, 10);
        Assert.Equal(87.5, d.Median!.Value, 10);
        Assert.Equal(8.539125638299666, d.StdDev!.Value, 10);
        Assert.Equal(75, d.Min);
        Assert.Equal(95, d.Max);
    }

    [Fact]
    public void Bonferroni_caps_at_one()
    {
        Assert.Equal(0.06, StatTests.Bonferroni(0.01, 6)!.Value, 10);
        Assert.Equal(1.0, StatTests.Bonferroni(0.5, 6));
        Assert.Null(StatTests.Bonferroni(null, 6));
    }
}
