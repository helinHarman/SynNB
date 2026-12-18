using System.Text.Json;
using SynNB.Api.Services.Statistics;

// assumption_reference_cases.json, generate_assumption_cases.py ile SciPy / pingouin'den üretilir.
public class AssumptionTestsReferenceTests
{
    private static readonly JsonElement Cases = JsonDocument
        .Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assumption_reference_cases.json")))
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

    private static void Close(double expected, double? actual, double relTol = 1e-5, double absTol = 1e-9)
    {
        Assert.NotNull(actual);
        var diff = Math.Abs(expected - actual!.Value);
        Assert.True(diff <= absTol || diff <= relTol * Math.Abs(expected), $"expected {expected}, got {actual}");
    }

    [Fact]
    public void ShapiroWilk_matches_scipy()
    {
        foreach (var c in Cases.GetProperty("shapiro").EnumerateArray())
        {
            var r = AssumptionTests.ShapiroWilk(Arr(c.GetProperty("x")));
            Close(c.GetProperty("w").GetDouble(), r.W);
            Close(c.GetProperty("p").GetDouble(), r.PValue);
        }
    }

    [Fact]
    public void Sphericity_matches_pingouin()
    {
        foreach (var c in Cases.GetProperty("sphericity").EnumerateArray())
        {
            var r = AssumptionTests.Sphericity(Matrix(c.GetProperty("m")));
            Close(c.GetProperty("w").GetDouble(), r.MauchlyW);
            Close(c.GetProperty("chi2").GetDouble(), r.ChiSquare);
            Assert.Equal(c.GetProperty("df").GetInt32(), r.Df);
            Close(c.GetProperty("p").GetDouble(), r.PValue);
            Close(c.GetProperty("gg").GetDouble(), r.GreenhouseGeisserEpsilon);
        }
    }

    [Fact]
    public void Grubbs_matches_reference()
    {
        foreach (var c in Cases.GetProperty("grubbs").EnumerateArray())
        {
            var expected = c.GetProperty("outliers").EnumerateArray().ToList();
            var actual = AssumptionTests.Grubbs(Arr(c.GetProperty("x")));
            Assert.Equal(expected.Count, actual.Count);
            for (var i = 0; i < expected.Count; i++)
            {
                Assert.Equal(expected[i].GetProperty("index").GetInt32(), actual[i].Index);
                Close(expected[i].GetProperty("g").GetDouble(), actual[i].G);
                Close(expected[i].GetProperty("crit").GetDouble(), actual[i].Critical);
            }
        }
    }

    [Fact]
    public void Mahalanobis_matches_numpy()
    {
        foreach (var c in Cases.GetProperty("mahalanobis").EnumerateArray())
        {
            var r = AssumptionTests.Mahalanobis(Matrix(c.GetProperty("m")));
            Assert.NotNull(r);
            var d2 = Arr(c.GetProperty("d2"));
            var p = Arr(c.GetProperty("p"));
            for (var i = 0; i < d2.Length; i++)
            {
                Close(d2[i], r![i].DSquared);
                Close(p[i], r[i].PValue);
            }
        }
    }

    [Fact]
    public void Skewness_matches_scipy()
    {
        foreach (var c in Cases.GetProperty("skew").EnumerateArray())
        {
            Close(c.GetProperty("skew").GetDouble(), AssumptionTests.Skewness(Arr(c.GetProperty("x"))));
        }
    }
}
