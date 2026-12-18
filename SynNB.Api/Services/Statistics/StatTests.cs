using MathNet.Numerics;
using MathNet.Numerics.Distributions;

namespace SynNB.Api.Services.Statistics;

// SynNB araştırma analizlerinde kullanılan istatistiksel testler.
// Sonuçlar SciPy (scipy.stats) varsayılan ayarlarıyla aynı olacak şekilde yazıldı;
// SynNB.Tests projesindeki testler SciPy çıktısıyla karşılaştırır.

public record DescriptiveStats(
    int N,
    double? Mean,
    double? Median,
    double? StdDev,
    double? Min,
    double? Max);

public record WilcoxonResult(
    int N,
    int NonZeroN,
    double? Statistic,
    double? PValue,
    string Method);

public record PairedTTestResult(
    int N,
    double? MeanDifference,
    double? StdDevDifference,
    double? T,
    int? Df,
    double? PValue,
    double? CohenDz);

public record FriedmanResult(
    int N,
    int K,
    double? ChiSquare,
    int Df,
    double? PValue,
    double? KendallW);

public record RmAnovaResult(
    int N,
    int K,
    double? F,
    int DfNum,
    int DfDen,
    double? PValue,
    double? PartialEtaSquared);

public static class StatTests
{
    private const int ExactPermutationLimit = 13;
    private const int ExactDistributionLimit = 50;

    public static DescriptiveStats Describe(IReadOnlyList<double> values)
    {
        if (values.Count == 0)
        {
            return new DescriptiveStats(0, null, null, null, null, null);
        }

        var sorted = values.OrderBy(v => v).ToArray();
        var n = sorted.Length;
        var mean = sorted.Average();

        var median = n % 2 == 1
            ? sorted[n / 2]
            : (sorted[n / 2 - 1] + sorted[n / 2]) / 2.0;

        // Örneklem standart sapması (ddof = 1), pandas .std() ile aynı.
        double? sd = n > 1
            ? Math.Sqrt(sorted.Sum(v => (v - mean) * (v - mean)) / (n - 1))
            : null;

        return new DescriptiveStats(n, mean, median, sd, sorted[0], sorted[^1]);
    }

    // scipy.stats.rankdata(method="average")
    public static double[] AverageRanks(IReadOnlyList<double> values, out List<int> tieGroupSizes)
    {
        var n = values.Count;
        var order = Enumerable.Range(0, n).OrderBy(i => values[i]).ToArray();
        var ranks = new double[n];
        tieGroupSizes = new List<int>();

        var start = 0;
        while (start < n)
        {
            var end = start;
            while (end + 1 < n && values[order[end + 1]] == values[order[start]])
            {
                end++;
            }

            var averageRank = (start + end) / 2.0 + 1.0;
            for (var i = start; i <= end; i++)
            {
                ranks[order[i]] = averageRank;
            }

            tieGroupSizes.Add(end - start + 1);
            start = end + 1;
        }

        return ranks;
    }

    // scipy.stats.wilcoxon(x, y) varsayılanları:
    // zero_method="wilcox", correction=False, alternative="two-sided", method="auto".
    // auto: eşitlik/sıfır yoksa ve n <= 50 ise kesin dağılım; eşitlik veya sıfır varsa
    // ve n <= 13 ise tüm işaret permütasyonları; aksi hâlde normal yaklaşım.
    public static WilcoxonResult Wilcoxon(IReadOnlyList<double> x, IReadOnlyList<double> y)
    {
        if (x.Count != y.Count)
        {
            throw new ArgumentException("Eşleştirilmiş örneklemler aynı uzunlukta olmalı.");
        }

        var n = x.Count;
        var diffs = new double[n];
        for (var i = 0; i < n; i++)
        {
            diffs[i] = x[i] - y[i];
        }

        var nonZero = diffs.Where(d => d != 0).ToArray();
        var zeroCount = n - nonZero.Length;
        var m = nonZero.Length;

        if (m == 0)
        {
            return new WilcoxonResult(n, 0, null, null, "not-computable");
        }

        var ranks = AverageRanks(nonZero.Select(Math.Abs).ToArray(), out var ties);
        var rPlus = 0.0;
        var rMinus = 0.0;
        for (var i = 0; i < m; i++)
        {
            if (nonZero[i] > 0) rPlus += ranks[i];
            else rMinus += ranks[i];
        }

        var statistic = Math.Min(rPlus, rMinus);
        var hasTies = ties.Any(t => t > 1);

        double p;
        string method;

        if (n <= ExactDistributionLimit && !hasTies && zeroCount == 0)
        {
            method = "exact";
            var counts = SignedRankCounts(m);
            var total = Math.Pow(2, m);
            var stat = (int)Math.Round(rPlus);
            var cdf = 0.0;
            for (var s = 0; s <= stat && s < counts.Length; s++) cdf += counts[s];
            var sf = 0.0;
            for (var s = stat; s < counts.Length; s++) sf += counts[s];
            p = Math.Min(1.0, 2.0 * Math.Min(cdf, sf) / total);
        }
        else if (n <= ExactPermutationLimit)
        {
            method = "exact-permutation";
            // Sıfır olmayan farkların işaretleri tüm olası kombinasyonlarla çevrilir.
            var combinations = 1 << m;
            var tolerance = 1e-14 * Math.Max(1.0, Math.Abs(rPlus));
            var less = 0;
            var greater = 0;
            for (var mask = 0; mask < combinations; mask++)
            {
                var sum = 0.0;
                for (var i = 0; i < m; i++)
                {
                    if ((mask & (1 << i)) != 0) sum += ranks[i];
                }

                if (sum <= rPlus + tolerance) less++;
                if (sum >= rPlus - tolerance) greater++;
            }

            p = Math.Min(1.0, 2.0 * Math.Min(less, greater) / (double)combinations);
        }
        else
        {
            method = "normal-approximation";
            var mean = m * (m + 1) / 4.0;
            var tieCorrection = ties.Sum(t => (double)t * t * t - t);
            var se = Math.Sqrt((m * (m + 1.0) * (2.0 * m + 1.0) - tieCorrection / 2.0) / 24.0);
            var z = (rPlus - mean) / se;
            p = Math.Min(1.0, 2.0 * Normal.CDF(0, 1, -Math.Abs(z)));
        }

        return new WilcoxonResult(n, m, statistic, p, method);
    }

    // 1..m sıra toplamlarının olası her değeri için kombinasyon sayısı.
    private static double[] SignedRankCounts(int m)
    {
        var max = m * (m + 1) / 2;
        var counts = new double[max + 1];
        counts[0] = 1;
        for (var k = 1; k <= m; k++)
        {
            for (var s = max; s >= k; s--)
            {
                counts[s] += counts[s - k];
            }
        }

        return counts;
    }

    // Eşleştirilmiş t-testi. Fark = b - a; t ve Cohen's dz bu yönde raporlanır.
    public static PairedTTestResult PairedTTest(IReadOnlyList<double> a, IReadOnlyList<double> b)
    {
        if (a.Count != b.Count)
        {
            throw new ArgumentException("Eşleştirilmiş örneklemler aynı uzunlukta olmalı.");
        }

        var n = a.Count;
        if (n < 2)
        {
            return new PairedTTestResult(n, null, null, null, null, null, null);
        }

        var diffs = Enumerable.Range(0, n).Select(i => b[i] - a[i]).ToArray();
        var mean = diffs.Average();
        var sd = Math.Sqrt(diffs.Sum(d => (d - mean) * (d - mean)) / (n - 1));
        var df = n - 1;

        if (sd == 0)
        {
            return new PairedTTestResult(n, mean, 0, null, df, null, null);
        }

        var t = mean / (sd / Math.Sqrt(n));
        var p = 2.0 * StudentT.CDF(0, 1, df, -Math.Abs(t));

        return new PairedTTestResult(n, mean, sd, t, df, Math.Min(1.0, p), mean / sd);
    }

    // scipy.stats.friedmanchisquare (eşitlik düzeltmeli). Satır = katılımcı, sütun = koşul.
    public static FriedmanResult Friedman(double[,] data)
    {
        var n = data.GetLength(0);
        var k = data.GetLength(1);
        var df = k - 1;

        if (n < 2 || k < 3)
        {
            return new FriedmanResult(n, k, null, df, null, null);
        }

        var rankSums = new double[k];
        var tieSum = 0.0;

        for (var i = 0; i < n; i++)
        {
            var row = Enumerable.Range(0, k).Select(j => data[i, j]).ToArray();
            var ranks = AverageRanks(row, out var ties);
            for (var j = 0; j < k; j++) rankSums[j] += ranks[j];
            tieSum += ties.Sum(t => (double)t * t * t - t);
        }

        var c = 1.0 - tieSum / (k * (k * k - 1.0) * n);
        if (c <= 0)
        {
            // Her katılımcıda tüm koşullar eşit: test tanımsız.
            return new FriedmanResult(n, k, null, df, null, null);
        }

        var ssbn = rankSums.Sum(r => r * r);
        var chi2 = (12.0 / (k * n * (k + 1.0)) * ssbn - 3.0 * n * (k + 1.0)) / c;
        var p = chi2 <= 0 ? 1.0 : SpecialFunctions.GammaUpperRegularized(df / 2.0, chi2 / 2.0);

        return new FriedmanResult(n, k, chi2, df, p, chi2 / (n * (k - 1.0)));
    }

    // Tek yönlü tekrarlı ölçümler ANOVA (küresellik düzeltmesi yok).
    public static RmAnovaResult RepeatedMeasuresAnova(double[,] data)
    {
        var n = data.GetLength(0);
        var k = data.GetLength(1);
        var dfNum = k - 1;
        var dfDen = (n - 1) * (k - 1);

        if (n < 2 || k < 2)
        {
            return new RmAnovaResult(n, k, null, dfNum, dfDen, null, null);
        }

        var grand = 0.0;
        var condMeans = new double[k];
        var subjMeans = new double[n];

        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j < k; j++)
            {
                grand += data[i, j];
                condMeans[j] += data[i, j];
                subjMeans[i] += data[i, j];
            }
        }

        grand /= n * k;
        for (var j = 0; j < k; j++) condMeans[j] /= n;
        for (var i = 0; i < n; i++) subjMeans[i] /= k;

        var ssCond = n * condMeans.Sum(m => (m - grand) * (m - grand));
        var ssSubj = k * subjMeans.Sum(m => (m - grand) * (m - grand));
        var ssTotal = 0.0;
        for (var i = 0; i < n; i++)
            for (var j = 0; j < k; j++)
                ssTotal += (data[i, j] - grand) * (data[i, j] - grand);

        var ssError = ssTotal - ssCond - ssSubj;

        if (ssError <= 1e-12 * Math.Max(1.0, ssTotal))
        {
            return new RmAnovaResult(n, k, null, dfNum, dfDen, null,
                ssCond > 0 ? 1.0 : null);
        }

        var f = (ssCond / dfNum) / (ssError / dfDen);
        var p = f <= 0 ? 1.0 : SpecialFunctions.BetaRegularized(dfDen / 2.0, dfNum / 2.0, dfDen / (dfDen + dfNum * f));
        var eta = ssCond / (ssCond + ssError);

        return new RmAnovaResult(n, k, f, dfNum, dfDen, p, eta);
    }

    public static double? Bonferroni(double? p, int comparisons)
        => p.HasValue ? Math.Min(1.0, p.Value * comparisons) : null;
}
