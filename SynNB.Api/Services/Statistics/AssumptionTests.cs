using MathNet.Numerics;
using MathNet.Numerics.Distributions;
using MathNet.Numerics.LinearAlgebra;

namespace SynNB.Api.Services.Statistics;

// Varsayım kontrolleri ve aykırı değer testleri.
// Shapiro-Wilk scipy.stats.shapiro ile, Mauchly / Greenhouse-Geisser pingouin ile,
// Grubbs ve Mahalanobis SciPy dağılımlarıyla karşılaştırılarak doğrulanır (SynNB.Tests).

public record ShapiroResult(int N, double? W, double? PValue);

public record SphericityResult(
    int N,
    int K,
    double? MauchlyW,
    double? ChiSquare,
    int Df,
    double? PValue,
    double? GreenhouseGeisserEpsilon);

public record GrubbsOutlier(int Index, double Value, double G, double Critical, double PValue);

public record MahalanobisResult(int Index, double DSquared, double PValue);

public static class AssumptionTests
{
    // Royston (1992/1995) AS R94 algoritması: scipy.stats.shapiro ile aynı.
    public static ShapiroResult ShapiroWilk(IReadOnlyList<double> values)
    {
        var n = values.Count;
        if (n < 3 || n > 5000)
        {
            return new ShapiroResult(n, null, null);
        }

        var x = values.OrderBy(v => v).ToArray();
        var range = x[^1] - x[0];
        if (range <= 0)
        {
            // Tüm değerler eşit: normallik testi tanımsız.
            return new ShapiroResult(n, null, null);
        }

        var nn2 = n / 2;
        var a = new double[nn2 + 1]; // 1 tabanlı

        double[] c1 = { 0.0, 0.221157, -0.147981, -2.07119, 4.434685, -2.706056 };
        double[] c2 = { 0.0, 0.042981, -0.293762, -1.752461, 5.682633, -3.582633 };
        double[] c3 = { 0.544, -0.39978, 0.025054, -6.714e-4 };
        double[] c4 = { 1.3822, -0.77857, 0.062767, -0.0020322 };
        double[] c5 = { -1.5861, -0.31082, -0.083751, 0.0038915 };
        double[] c6 = { -0.4803, -0.082676, 0.0030302 };
        double[] g = { -2.273, 0.459 };

        double an = n;

        if (n == 3)
        {
            a[1] = Math.Sqrt(0.5);
        }
        else
        {
            var an25 = an + 0.25;
            var m = new double[nn2 + 1];
            var summ2 = 0.0;
            for (var i = 1; i <= nn2; i++)
            {
                m[i] = Normal.InvCDF(0, 1, (i - 0.375) / an25);
                summ2 += m[i] * m[i];
            }

            summ2 *= 2.0;
            var ssumm2 = Math.Sqrt(summ2);
            var rsn = 1.0 / Math.Sqrt(an);
            var a1 = Poly(c1, rsn) - m[1] / ssumm2;

            int i1;
            double fac;
            if (n > 5)
            {
                i1 = 3;
                var a2 = -m[2] / ssumm2 + Poly(c2, rsn);
                fac = Math.Sqrt((summ2 - 2.0 * m[1] * m[1] - 2.0 * m[2] * m[2]) /
                                (1.0 - 2.0 * a1 * a1 - 2.0 * a2 * a2));
                a[2] = a2;
            }
            else
            {
                i1 = 2;
                fac = Math.Sqrt((summ2 - 2.0 * m[1] * m[1]) / (1.0 - 2.0 * a1 * a1));
            }

            a[1] = a1;
            for (var i = i1; i <= nn2; i++)
            {
                a[i] = -m[i] / fac;
            }
        }

        var mean = x.Average();
        var ssq = x.Sum(v => (v - mean) * (v - mean));
        var numerator = 0.0;
        for (var i = 1; i <= nn2; i++)
        {
            numerator += a[i] * (x[n - i] - x[i - 1]);
        }

        var w = numerator * numerator / ssq;
        if (w > 1.0) w = 1.0;

        double pw;
        if (n == 3)
        {
            const double pi6 = 1.90985931710274; // 6 / pi
            const double stqr = 1.04719755119660; // asin(sqrt(3/4))
            pw = Math.Max(0.0, pi6 * (Math.Asin(Math.Sqrt(w)) - stqr));
            return new ShapiroResult(n, w, Math.Min(1.0, pw));
        }

        var w1 = Math.Log(1.0 - w);
        var xx = Math.Log(an);
        double mu, sigma, y;

        if (n <= 11)
        {
            var gamma = Poly(g, an);
            if (w1 >= gamma)
            {
                return new ShapiroResult(n, w, 1e-99);
            }

            y = -Math.Log(gamma - w1);
            mu = Poly(c3, an);
            sigma = Math.Exp(Poly(c4, an));
        }
        else
        {
            mu = Poly(c5, xx);
            sigma = Math.Exp(Poly(c6, xx));
            y = w1;
        }

        pw = 1.0 - Normal.CDF(mu, sigma, y);
        return new ShapiroResult(n, w, pw);
    }

    // c[0] + c[1]x + c[2]x² + ...
    private static double Poly(double[] c, double x)
    {
        var result = 0.0;
        for (var i = c.Length - 1; i >= 0; i--)
        {
            result = result * x + c[i];
        }

        return result;
    }

    // Mauchly küresellik testi ve Greenhouse-Geisser epsilon (pingouin.sphericity ile aynı).
    // Satır = katılımcı, sütun = koşul.
    public static SphericityResult Sphericity(double[,] data)
    {
        var n = data.GetLength(0);
        var k = data.GetLength(1);
        var p = k - 1;
        var df = p * (p + 1) / 2 - 1;

        if (k < 2 || n < 3)
        {
            return new SphericityResult(n, k, null, null, Math.Max(df, 0), null, null);
        }

        if (k == 2)
        {
            // İki koşulda küresellik her zaman sağlanır.
            return new SphericityResult(n, k, 1.0, 0.0, 0, 1.0, 1.0);
        }

        var s = ContrastCovariance(data);
        var trace = s.Trace();
        if (trace <= 0)
        {
            return new SphericityResult(n, k, null, null, df, null, null);
        }

        var eigen = s.Evd(Symmetricity.Symmetric).EigenValues.Select(e => e.Real).ToArray();
        var sumEig = eigen.Sum();
        var gg = sumEig * sumEig / (p * eigen.Sum(e => e * e));

        var w = eigen.Aggregate(1.0, (acc, e) => acc * e) / Math.Pow(trace / p, p);
        if (w <= 0 || n <= p)
        {
            return new SphericityResult(n, k, w <= 0 ? 0.0 : w, null, df, null, Math.Min(1.0, gg));
        }

        // R mauchly.test ile aynı: ikinci dereceden düzeltmeli χ² yaklaşımı.
        double dfResid = n - 1;
        var f = 1.0 - (2.0 * p * p + p + 2.0) / (6.0 * p * dfResid);
        var w2 = (p + 2.0) * (p - 1.0) * (p - 2.0) * (2.0 * p * p * p + 6.0 * p * p + 3.0 * k + 2.0) /
                 (288.0 * Math.Pow(dfResid * p * f, 2));
        var chi2 = -dfResid * f * Math.Log(w);
        var p1 = SpecialFunctions.GammaUpperRegularized(df / 2.0, Math.Max(chi2, 0) / 2.0);
        var p2 = SpecialFunctions.GammaUpperRegularized((df + 4) / 2.0, Math.Max(chi2, 0) / 2.0);
        var pValue = Math.Clamp(p1 + w2 * (p2 - p1), 0.0, 1.0);

        return new SphericityResult(n, k, w, chi2, df, pValue, Math.Min(1.0, gg));
    }

    // Ortonormal (Helmert) kontrastlar üzerinden kovaryans matrisi (k-1 boyut).
    private static Matrix<double> ContrastCovariance(double[,] data)
    {
        var n = data.GetLength(0);
        var k = data.GetLength(1);
        var contrasts = Matrix<double>.Build.Dense(k, k - 1);
        for (var j = 1; j < k; j++)
        {
            var norm = Math.Sqrt(j * (j + 1.0));
            for (var i = 0; i < j; i++) contrasts[i, j - 1] = 1.0 / norm;
            contrasts[j, j - 1] = -j / norm;
        }

        var y = Matrix<double>.Build.DenseOfArray(data) * contrasts;
        return Covariance(y);
    }

    private static Matrix<double> Covariance(Matrix<double> m)
    {
        var n = m.RowCount;
        var means = m.ColumnSums() / n;
        var centered = m.Clone();
        for (var i = 0; i < n; i++)
            for (var j = 0; j < m.ColumnCount; j++)
                centered[i, j] -= means[j];

        return centered.TransposeThisAndMultiply(centered) / (n - 1);
    }

    // Grubbs testi (iki yönlü, t dağılımına dayalı), aykırı değer kalmayana kadar tekrarlanır.
    public static List<GrubbsOutlier> Grubbs(IReadOnlyList<double> values, double alpha = 0.05)
    {
        var outliers = new List<GrubbsOutlier>();
        var remaining = values.Select((v, i) => (Value: v, Index: i)).ToList();

        while (remaining.Count >= 3)
        {
            var n = remaining.Count;
            var mean = remaining.Average(r => r.Value);
            var sd = Math.Sqrt(remaining.Sum(r => (r.Value - mean) * (r.Value - mean)) / (n - 1));
            if (sd <= 0) break;

            var candidate = remaining.OrderByDescending(r => Math.Abs(r.Value - mean)).First();
            var gStat = Math.Abs(candidate.Value - mean) / sd;

            var tCrit = StudentT.InvCDF(0, 1, n - 2, 1.0 - alpha / (2.0 * n));
            var gCrit = (n - 1) / Math.Sqrt(n) * Math.Sqrt(tCrit * tCrit / (n - 2 + tCrit * tCrit));

            var denominator = (n - 1.0) * (n - 1.0) - n * gStat * gStat;
            double pValue;
            if (denominator <= 0)
            {
                pValue = 0.0;
            }
            else
            {
                var t = Math.Sqrt(n * (n - 2.0) * gStat * gStat / denominator);
                pValue = Math.Min(1.0, 2.0 * n * (1.0 - StudentT.CDF(0, 1, n - 2, t)));
            }

            if (gStat <= gCrit) break;

            outliers.Add(new GrubbsOutlier(candidate.Index, candidate.Value, gStat, gCrit, pValue));
            remaining.Remove(candidate);
        }

        return outliers;
    }

    // Her satırın (katılımcının) Mahalanobis uzaklığının karesi ve χ²(df = sütun sayısı) p değeri.
    // Kovaryans tekilse sözde ters (pseudo-inverse) kullanılır; n > sütun sayısı + 1 gerekir.
    public static List<MahalanobisResult>? Mahalanobis(double[,] data)
    {
        var n = data.GetLength(0);
        var p = data.GetLength(1);
        if (p < 1 || n <= p + 1)
        {
            return null;
        }

        var m = Matrix<double>.Build.DenseOfArray(data);
        var cov = Covariance(m);
        var inverse = cov.Rank() == p ? cov.Inverse() : cov.PseudoInverse();
        var means = m.ColumnSums() / n;

        var result = new List<MahalanobisResult>();
        for (var i = 0; i < n; i++)
        {
            var d = m.Row(i) - means;
            var d2 = d * inverse * d;
            var pValue = SpecialFunctions.GammaUpperRegularized(p / 2.0, Math.Max(d2, 0) / 2.0);
            result.Add(new MahalanobisResult(i, d2, pValue));
        }

        return result;
    }

    // Örneklem çarpıklığı (scipy.stats.skew, bias=False).
    public static double? Skewness(IReadOnlyList<double> values)
    {
        var n = values.Count;
        if (n < 3) return null;
        var mean = values.Average();
        var m2 = values.Sum(v => Math.Pow(v - mean, 2)) / n;
        if (m2 <= 0) return null;
        var m3 = values.Sum(v => Math.Pow(v - mean, 3)) / n;
        var g1 = m3 / Math.Pow(m2, 1.5);
        return Math.Sqrt(n * (n - 1.0)) / (n - 2.0) * g1;
    }
}
