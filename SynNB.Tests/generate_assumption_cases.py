"""SynNB.Tests/assumption_reference_cases.json dosyasını üretir.

Shapiro-Wilk: scipy.stats.shapiro · Mauchly / Greenhouse-Geisser: pingouin.sphericity / epsilon
Grubbs: scipy.stats.t ile tekrarlı iki yönlü test · Mahalanobis: numpy + scipy.stats.chi2 · Skewness: scipy.stats.skew(bias=False)
Kullanım: python generate_assumption_cases.py assumption_reference_cases.json
"""
import json
import sys
import warnings

import numpy as np
import pandas as pd
import pingouin as pg
from scipy import stats

rng = np.random.default_rng(2026)
cases = {"shapiro": [], "sphericity": [], "grubbs": [], "mahalanobis": [], "skew": []}


def grubbs(values, alpha=0.05):
    idx = list(range(len(values)))
    vals = list(values)
    out = []
    while len(vals) >= 3:
        n = len(vals)
        mean = np.mean(vals)
        sd = np.std(vals, ddof=1)
        if sd <= 0:
            break
        j = int(np.argmax(np.abs(np.array(vals) - mean)))
        g = abs(vals[j] - mean) / sd
        t = stats.t.ppf(1 - alpha / (2 * n), n - 2)
        crit = (n - 1) / np.sqrt(n) * np.sqrt(t * t / (n - 2 + t * t))
        if g <= crit:
            break
        out.append({"index": idx[j], "g": g, "crit": crit})
        del vals[j]
        del idx[j]
    return out


for i in range(150):
    n = int(rng.integers(3, 60))
    kind = i % 3
    if kind == 0:
        x = rng.normal(80, 10, n)
    elif kind == 1:
        x = rng.integers(10, 21, n) * 5.0  # accuracy-like, ties
    else:
        x = rng.lognormal(6.5, 0.4, n)  # RT-like, skewed
    if np.ptp(x) == 0:
        continue
    w, p = stats.shapiro(x)
    cases["shapiro"].append({"x": x.tolist(), "w": float(w), "p": float(p)})
    cases["skew"].append({"x": x.tolist(), "skew": float(stats.skew(x, bias=False))})

for i in range(60):
    n = int(rng.integers(6, 30))
    k = [3, 4][i % 2]
    base = rng.normal(0, 1, (n, 1))
    m = rng.normal(70, 8, (n, k)) + base * rng.uniform(2, 10) + rng.normal(0, rng.uniform(0.5, 6), (n, k)) * np.arange(1, k + 1)
    df = pd.DataFrame(m)
    with warnings.catch_warnings():
        warnings.simplefilter("ignore")
        sph = pg.sphericity(df)
        eps = pg.epsilon(df, correction="gg")
    cases["sphericity"].append({"m": m.tolist(), "w": float(sph.W), "chi2": float(sph.chi2), "df": int(sph.dof),
                                "p": float(sph.pval), "gg": float(eps)})

for i in range(80):
    n = int(rng.integers(5, 40))
    x = rng.normal(75, 6, n)
    if i % 2 == 0:
        x[rng.integers(0, n)] += rng.choice([-1, 1]) * rng.uniform(15, 40)
    cases["grubbs"].append({"x": x.tolist(), "outliers": grubbs(x.tolist())})

for i in range(40):
    n = int(rng.integers(8, 40))
    p = [2, 3, 4][i % 3]
    if n <= p + 1:
        continue
    cov = np.eye(p) * 25 + 10
    x = rng.multivariate_normal(np.full(p, 70.0), cov, n)
    if i % 2 == 0:
        x[0] += rng.uniform(10, 25) * np.array([1, -1, 1, -1][:p])
    mean = x.mean(axis=0)
    inv = np.linalg.inv(np.cov(x, rowvar=False))
    d2 = np.einsum("ij,jk,ik->i", x - mean, inv, x - mean)
    cases["mahalanobis"].append({"m": x.tolist(), "d2": d2.tolist(), "p": stats.chi2.sf(d2, p).tolist()})

json.dump(cases, open(sys.argv[1], "w"))
print({k: len(v) for k, v in cases.items()})
