import { SERIES_COLORS } from "./chartTheme.js";

// Varsayım kontrolleri / test önerileri ve aykırı değer bileşenleri.
// Tüm hesaplamalar API'den gelir (analysis.assumptions, analysis.outliers).

function num(value, digits = 3) {
  if (value === null || value === undefined || !Number.isFinite(Number(value))) return "—";
  return Number(value).toLocaleString("en-US", { maximumFractionDigits: digits });
}

function pValue(value) {
  if (value === null || value === undefined) return "—";
  return value < 0.001 ? "< .001" : Number(value).toFixed(3);
}

function Check({ ok, yes = "Met", no = "Violated" }) {
  if (ok === null || ok === undefined) return <span className="rp-muted">—</span>;
  return ok ? <span className="rp-sig rp-sig-yes">{yes}</span> : <span className="rp-sig rp-sig-warn">{no}</span>;
}

function Recommendation({ value }) {
  const parametric = value === "Paired t-test" || value === "Repeated measures ANOVA";
  const corrected = value === "RM-ANOVA (Greenhouse-Geisser)";
  const className = parametric ? "rp-rec-param" : corrected ? "rp-rec-corr" : value === "Not enough data" ? "rp-rec-none" : "rp-rec-nonparam";
  return <span className={`rp-rec ${className}`}>{value}</span>;
}

function TypeCell({ type }) {
  return (
    <span className="rp-type">
      {SERIES_COLORS[type] && <span className="rp-legend-swatch" style={{ background: SERIES_COLORS[type] }} />}
      {type}
    </span>
  );
}

function Block({ title, description, actions, children }) {
  return (
    <section className="researcher-results-section rp-section">
      <div className="researcher-section-header">
        <div>
          <h2>{title}</h2>
          {description && <p>{description}</p>}
        </div>
        {actions && <div className="rp-actions">{actions}</div>}
      </div>
      <div className="rp-section-body">{children}</div>
    </section>
  );
}

function scopeTitle(scope, level) {
  if (scope === "level") return `${level}-Back: test types`;
  if (scope === "test-types") return "Test types (mean of levels)";
  return "N-Back levels (mean of test types)";
}

export function AssumptionsPanel({ analysis, exportButton }) {
  const a = analysis.assumptions;
  const metricName = analysis.unit === "%" ? "accuracy" : "reaction time";

  const groups = [];
  a.pairwise.forEach((row) => {
    const key = `${row.scope}-${row.nBackLevel ?? ""}`;
    let group = groups.find((g) => g.key === key);
    if (!group) {
      group = { key, title: scopeTitle(row.scope, row.nBackLevel), rows: [] };
      groups.push(group);
    }
    group.rows.push(row);
  });

  return (
    <>
      <Block
        title="Warnings"
        description={`Points to keep in mind before interpreting the ${metricName} results.`}
      >
        {a.warnings.map((w) => (
          <div key={w.message} className={w.severity === "warning" ? "rp-alert rp-alert-warn" : "rp-note"}>
            {w.severity === "warning" && <strong>Warning: </strong>}
            {w.message}
          </div>
        ))}
      </Block>

      <Block
        title="Which test to report"
        description="Omnibus comparisons. Normality (Shapiro-Wilk per condition) and sphericity (Mauchly) decide between repeated measures ANOVA, its Greenhouse-Geisser correction and the Friedman test."
        actions={exportButton("assumptions-omnibus")}
      >
        <div className="researcher-table-wrapper">
          <table className="researcher-table rp-stat-table">
            <thead>
              <tr>
                <th>Comparison</th>
                <th>N</th>
                <th>Lowest Shapiro p</th>
                <th>Mauchly W</th>
                <th>Mauchly p</th>
                <th>Sphericity</th>
                <th>GG ε</th>
                <th>ANOVA p (GG)</th>
                <th>Recommended</th>
              </tr>
            </thead>
            <tbody>
              {a.omnibus.map((o) => (
                <tr key={o.label}>
                  <td className="rp-left">{o.label}</td>
                  <td>{o.n}</td>
                  <td>
                    {pValue(o.minConditionShapiroP)}
                    {o.leastNormalCondition && <span className="rp-muted"> ({o.leastNormalCondition})</span>}
                  </td>
                  <td>{num(o.sphericity.mauchlyW)}</td>
                  <td>{pValue(o.sphericity.pValue)}</td>
                  <td>
                    <Check ok={o.sphericityMet} />
                  </td>
                  <td>{num(o.sphericity.greenhouseGeisserEpsilon)}</td>
                  <td>{pValue(o.greenhouseGeisserP)}</td>
                  <td>
                    <Recommendation value={o.recommended} />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <ul className="rp-reasons">
          {a.omnibus.map((o) => (
            <li key={o.label}>
              <strong>{o.label}:</strong> {o.reasons.join(" ")}
            </li>
          ))}
        </ul>
      </Block>

      {groups.map((group) => (
        <Block
          key={group.key}
          title={`Pairwise test choice · ${group.title}`}
          description="Shapiro-Wilk on the paired differences (B − A). Normal differences with N ≥ 10 → paired t-test; otherwise Wilcoxon signed-rank."
          actions={group.key === groups[0].key ? exportButton("assumptions-pairwise") : null}
        >
          <div className="researcher-table-wrapper">
            <table className="researcher-table rp-stat-table">
              <thead>
                <tr>
                  <th>Comparison (A vs B)</th>
                  <th>N</th>
                  <th>Shapiro W</th>
                  <th>Shapiro p</th>
                  <th>Differences</th>
                  <th>Zero diffs</th>
                  <th>Recommended</th>
                  <th className="rp-left">Why</th>
                </tr>
              </thead>
              <tbody>
                {group.rows.map((p) => (
                  <tr key={`${p.conditionA}-${p.conditionB}`}>
                    <td className="rp-left">
                      {p.conditionA} <span className="rp-muted">vs</span> {p.conditionB}
                    </td>
                    <td>{p.n}</td>
                    <td>{num(p.shapiroW)}</td>
                    <td>{pValue(p.shapiroP)}</td>
                    <td>
                      <Check ok={p.differencesNormal} yes="Normal" no="Not normal" />
                    </td>
                    <td>{p.zeroDifferences}</td>
                    <td>
                      <Recommendation value={p.recommended} />
                    </td>
                    <td className="rp-left rp-why">{p.reasons.join(" ")}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Block>
      ))}

      <Block
        title="Distribution per condition"
        description={`Shapiro-Wilk normality, skewness${analysis.unit === "%" ? " and ceiling / floor share" : ""} for each condition.`}
      >
        <div className="researcher-table-wrapper">
          <table className="researcher-table rp-stat-table">
            <thead>
              <tr>
                <th>N-Back</th>
                <th>Test type</th>
                <th>N</th>
                <th>Shapiro W</th>
                <th>Shapiro p</th>
                <th>Normality</th>
                <th>Skewness</th>
                {analysis.unit === "%" && <th>At 100%</th>}
                {analysis.unit === "%" && <th>At 0%</th>}
              </tr>
            </thead>
            <tbody>
              {a.conditions.map((c) => (
                <tr key={`${c.nBackLevel}-${c.testType}`}>
                  <td>{c.nBackLevel}-Back</td>
                  <td className="rp-left">
                    <TypeCell type={c.testType} />
                  </td>
                  <td>{c.n}</td>
                  <td>{num(c.shapiroW)}</td>
                  <td>{pValue(c.shapiroP)}</td>
                  <td>
                    <Check ok={c.normal} yes="Normal" no="Not normal" />
                  </td>
                  <td>{num(c.skewness, 2)}</td>
                  {analysis.unit === "%" && <td>{num(c.ceilingPercent, 0)}%</td>}
                  {analysis.unit === "%" && <td>{num(c.floorPercent, 0)}%</td>}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Block>
    </>
  );
}

export function OutliersPanel({ analysis, exportButton }) {
  const o = analysis.outliers;
  const unit = analysis.unit;
  const methods = (row) =>
    [row.zFlag && "z", row.grubbsFlag && "Grubbs", row.boxPlotFlag && "Box plot"].filter(Boolean);

  return (
    <>
      <Block
        title="How outliers are detected"
        description="Values are flagged, never removed automatically."
      >
        <div className="rp-sample rp-methods">
          <div>
            <span>z-score (univariate)</span>
            <strong>|z| &gt; {o.zThreshold}</strong>
            <p>Standardised distance from the condition mean (p &lt; .001, two-sided).</p>
          </div>
          <div>
            <span>Grubbs test (t-based)</span>
            <strong>α = {o.grubbsAlpha}</strong>
            <p>Tests the most extreme value against a t-distribution, repeated until none is left. Suitable for small N.</p>
          </div>
          <div>
            <span>Mahalanobis distance (χ²)</span>
            <strong>p &lt; {o.mahalanobisAlpha}</strong>
            <p>Unusual participant profiles across several conditions, compared with χ²(df = number of conditions).</p>
          </div>
        </div>
        {o.notes.map((note) => (
          <div className="rp-note" key={note}>
            {note}
          </div>
        ))}
      </Block>

      <Block
        title="Flagged values"
        description={`Participant × condition values flagged by at least one univariate rule (${unit === "%" ? "accuracy" : "reaction time"}).`}
        actions={exportButton("outliers")}
      >
        {o.flagged.length === 0 ? (
          <div className="rp-chart-empty">No value is flagged by the z-score, Grubbs or box-plot rules.</div>
        ) : (
          <div className="researcher-table-wrapper">
            <table className="researcher-table rp-stat-table">
              <thead>
                <tr>
                  <th>Participant</th>
                  <th>N-Back</th>
                  <th>Test type</th>
                  <th>Value</th>
                  <th>z</th>
                  <th>Grubbs G (critical)</th>
                  <th>Flagged by</th>
                </tr>
              </thead>
              <tbody>
                {o.flagged.map((f) => (
                  <tr key={`${f.participantCode}-${f.nBackLevel}-${f.testType}`}>
                    <td className="rp-left">
                      <strong>{f.participantCode}</strong>
                    </td>
                    <td>{f.nBackLevel}-Back</td>
                    <td className="rp-left">
                      <TypeCell type={f.testType} />
                    </td>
                    <td>
                      {num(f.value, 2)} {unit}
                    </td>
                    <td>{num(f.zScore, 2)}</td>
                    <td>
                      {f.grubbsG == null ? "—" : `${num(f.grubbsG, 2)} (${num(f.grubbsCritical, 2)})`}
                    </td>
                    <td>
                      {methods(f).map((m) => (
                        <span key={m} className={`rp-sig ${m === "Box plot" ? "" : "rp-sig-warn"} rp-tag`}>
                          {m}
                        </span>
                      ))}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Block>

      <Block
        title="Multivariate outliers (Mahalanobis distance)"
        description="Participants whose pattern across conditions is unusual, even if no single value is extreme."
        actions={exportButton("mahalanobis")}
      >
        <div className="rp-grid-2 rp-maha-grid">
          {o.multivariate.map((set) => (
            <div key={set.label} className="rp-maha">
              <h3>{set.label}</h3>
              <p className="rp-muted">
                N = {set.n} · df = {set.df} · critical χ² = {num(set.criticalValue, 2)}
              </p>
              {!set.computed ? (
                <div className="rp-note">{set.message}</div>
              ) : (
                <table className="researcher-table rp-stat-table">
                  <thead>
                    <tr>
                      <th>Participant</th>
                      <th>D²</th>
                      <th>p</th>
                      <th>Result</th>
                    </tr>
                  </thead>
                  <tbody>
                    {set.rows.slice(0, 5).map((r) => (
                      <tr key={r.participantCode}>
                        <td className="rp-left">{r.participantCode}</td>
                        <td>{num(r.dSquared, 2)}</td>
                        <td>{pValue(r.pValue)}</td>
                        <td>
                          <Check ok={!r.flag} yes="OK" no="Outlier" />
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}
              {set.computed && set.rows.length > 5 && (
                <p className="rp-muted rp-small">Top 5 of {set.rows.length} by distance. Full list in the CSV export.</p>
              )}
            </div>
          ))}
        </div>
      </Block>

      <Block title="Summary per condition" description="Largest |z| and number of flags in each condition.">
        <div className="researcher-table-wrapper">
          <table className="researcher-table rp-stat-table">
            <thead>
              <tr>
                <th>N-Back</th>
                <th>Test type</th>
                <th>N</th>
                <th>Max |z|</th>
                <th>Max possible |z|</th>
                <th>z flags</th>
                <th>Grubbs flags</th>
                <th>Box-plot flags</th>
              </tr>
            </thead>
            <tbody>
              {o.conditions.map((c) => (
                <tr key={`${c.nBackLevel}-${c.testType}`}>
                  <td>{c.nBackLevel}-Back</td>
                  <td className="rp-left">
                    <TypeCell type={c.testType} />
                  </td>
                  <td>{c.n}</td>
                  <td>{num(c.maxAbsZ, 2)}</td>
                  <td>{num(c.maxPossibleZ, 2)}</td>
                  <td>{c.zFlags}</td>
                  <td>{c.grubbsFlags}</td>
                  <td>{c.boxPlotFlags}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Block>
    </>
  );
}

// Güncel veriden üretilen sözlü özet: en iyi test türü, anlamlılık ve seviye etkisi.
export function KeyFindingsPanel({ findings, unit, title = "Key findings", actions, compact = false }) {
  if (!findings) return null;
  const format = (v) => (unit === "%" ? `${num(v, 1)}%` : `${num(v, 0)} ms`);
  const verdict =
    findings.bestIsSignificant === true
      ? { label: "Statistically supported", className: "rp-sig-yes" }
      : findings.bestTestType
        ? { label: "Not statistically conclusive", className: "rp-sig-warn" }
        : null;

  return (
    <Block
      title={title}
      description={`Written automatically from the current data and filters (${findings.direction}).`}
      actions={actions}
    >
      <div className="rp-findings">
        <div className="rp-findings-head">
          <p className="rp-findings-headline">{findings.headline}</p>
          {verdict && <span className={`rp-sig ${verdict.className}`}>{verdict.label}</span>}
        </div>

        {findings.ranking.length > 0 && (
          <ol className="rp-ranking" aria-label="Test types ranked by mean">
            {findings.ranking.map((r) => (
              <li key={r.testType} className={r.rank === 1 ? "rp-ranking-top" : undefined}>
                <span className="rp-ranking-pos">{r.rank}</span>
                <TypeCell type={r.testType} />
                <strong>{format(r.mean)}</strong>
              </li>
            ))}
          </ol>
        )}

        {compact ? (
          <p className="rp-muted rp-small">Test results and details: Statistical Analysis tab.</p>
        ) : (
          <ul className="rp-findings-list">
            {findings.items.map((item) => (
              <li key={item.kind} className={item.kind === "caution" ? "rp-findings-caution" : undefined}>
                {item.significant === true && <span className="rp-sig rp-sig-yes">Significant</span>}
                {item.significant === false && <span className="rp-sig rp-sig-no">Not significant</span>}
                <span>{item.text}</span>
              </li>
            ))}
          </ul>
        )}
      </div>
    </Block>
  );
}
