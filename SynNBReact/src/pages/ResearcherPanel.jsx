import { useCallback, useEffect, useMemo, useState } from "react";
import { useNavigate } from "react-router-dom";
import {
  BoxPlotChart,
  GroupedColumnChart,
  LevelLineChart,
} from "../components/researcher/Charts.jsx";
import { LEVELS, SERIES_COLORS, TEST_TYPES } from "../components/researcher/chartTheme.js";
import { AssumptionsPanel, KeyFindingsPanel, OutliersPanel } from "../components/researcher/DiagnosticsPanels.jsx";
import { DelaysPanel } from "../components/researcher/DelaysPanel.jsx";
import {
  downloadExport,
  getAnalysis,
  getDelays,
  getSessionDetail,
  getSessions,
  UnauthorizedError,
} from "../services/researcherApi.js";
import "./ResearcherPanel.css";

// Researcher Panel: veriler ve tüm istatistikler API'den gelir (/api/researcher/*).
// Bu bileşen yalnızca filtreleme, sıralama ve görüntüleme yapar.

const TABS = [
  { id: "overview", label: "Overview" },
  { id: "results", label: "Participant Results" },
  { id: "statistics", label: "Statistical Analysis" },
  { id: "assumptions", label: "Assumptions & Test Choice" },
  { id: "outliers", label: "Outliers" },
  { id: "delays", label: "Delays" },
  { id: "export", label: "Export" },
];

const SESSION_RULES = [
  { id: "first", label: "First completed session" },
  { id: "last", label: "Last completed session" },
  { id: "mean", label: "Mean of all sessions" },
];

const METRICS = [
  { id: "accuracy", label: "Accuracy (%)" },
  { id: "reactionTime", label: "Reaction time (ms)" },
];

function formatNumber(value, digits = 1) {
  if (value === null || value === undefined || !Number.isFinite(Number(value))) return "—";
  return Number(value).toLocaleString("en-US", { maximumFractionDigits: digits });
}

function formatP(value) {
  if (value === null || value === undefined) return "—";
  return value < 0.001 ? "< .001" : Number(value).toFixed(3);
}

function formatDate(value) {
  if (!value) return "—";
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? "—" : date.toLocaleDateString("en-GB");
}

function formatDateTime(value) {
  if (!value) return "—";
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? "—" : date.toLocaleString("en-GB");
}

function formatDuration(ms) {
  if (ms === null || ms === undefined || !Number.isFinite(Number(ms)) || ms < 0) return "—";
  const total = Math.round(Number(ms) / 1000);
  const minutes = Math.floor(total / 60);
  const seconds = total % 60;
  return minutes > 0 ? `${minutes} min ${seconds} s` : `${seconds} s`;
}

function omnibusLabel(o) {
  if (o.scope === "level") return `${o.nBackLevel}-Back: four test types`;
  if (o.scope === "test-types") return "Test types (mean of levels)";
  return "N-Back levels (mean of test types)";
}

function SignificanceBadge({ value }) {
  if (value === null || value === undefined) return <span className="rp-muted">—</span>;
  return value ? (
    <span className="rp-sig rp-sig-yes">Significant</span>
  ) : (
    <span className="rp-sig">Not significant</span>
  );
}

function TypeLabel({ type }) {
  return (
    <span className="rp-type">
      {SERIES_COLORS[type] && (
        <span className="rp-legend-swatch" style={{ background: SERIES_COLORS[type] }} />
      )}
      {type}
    </span>
  );
}

function StatCard({ label, value, info }) {
  return (
    <div className="researcher-stat-card">
      <span className="researcher-stat-label">{label}</span>
      <strong>{value}</strong>
      <span className="researcher-stat-info">{info}</span>
    </div>
  );
}

function Section({ title, description, actions, children }) {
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

function ExportButton({ label, path, params, onError }) {
  const [busy, setBusy] = useState(false);

  const handleClick = async () => {
    setBusy(true);
    try {
      await downloadExport(path, params);
    } catch (err) {
      onError(err);
    } finally {
      setBusy(false);
    }
  };

  return (
    <button type="button" className="researcher-clear-button" onClick={handleClick} disabled={busy}>
      {busy ? "Preparing…" : label}
    </button>
  );
}

function PairwiseTable({ rows, title, description }) {
  return (
    <Section title={title} description={description}>
      <div className="researcher-table-wrapper">
        <table className="researcher-table rp-stat-table">
          <thead>
            <tr>
              <th rowSpan="2">Comparison (A vs B)</th>
              <th rowSpan="2">N</th>
              <th rowSpan="2">Mean diff (B − A)</th>
              <th colSpan="4">Wilcoxon signed-rank</th>
              <th colSpan="5">Paired samples t-test</th>
            </tr>
            <tr>
              <th>W</th>
              <th>p</th>
              <th>p (Bonf.)</th>
              <th>Result</th>
              <th>t (df)</th>
              <th>p</th>
              <th>p (Bonf.)</th>
              <th>Cohen&apos;s dz</th>
              <th>Result</th>
            </tr>
          </thead>
          <tbody>
            {rows.map((p) => (
              <tr key={`${p.conditionA}-${p.conditionB}`}>
                <td className="rp-left">
                  {p.conditionA} <span className="rp-muted">vs</span> {p.conditionB}
                </td>
                <td>{p.n}</td>
                <td>{formatNumber(p.meanDifference, 2)}</td>
                <td>{formatNumber(p.wilcoxonW, 1)}</td>
                <td>{formatP(p.wilcoxon.pValue)}</td>
                <td>{formatP(p.wilcoxon.pBonferroni)}</td>
                <td>
                  <SignificanceBadge value={p.wilcoxon.significant} />
                </td>
                <td>
                  {formatNumber(p.t, 3)} {p.df != null && <span className="rp-muted">({p.df})</span>}
                </td>
                <td>{formatP(p.tTest.pValue)}</td>
                <td>{formatP(p.tTest.pBonferroni)}</td>
                <td>{formatNumber(p.cohenDz, 2)}</td>
                <td>
                  <SignificanceBadge value={p.tTest.significant} />
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </Section>
  );
}

function ResearcherPanel() {
  const navigate = useNavigate();

  const [tab, setTab] = useState("overview");
  const [dateFrom, setDateFrom] = useState("");
  const [dateTo, setDateTo] = useState("");
  const [sessionRule, setSessionRule] = useState("first");
  const [metric, setMetric] = useState("accuracy");

  // Her yanıt, hangi istek için geldiğini gösteren bir anahtarla saklanır;
  // anahtar güncel istekle eşleşmiyorsa veri yükleniyor demektir.
  const [overviewState, setOverviewState] = useState({ key: null, summary: null, accuracy: null, reactionTime: null });
  const [resultsState, setResultsState] = useState({ key: null, rows: [] });
  const [testFilter, setTestFilter] = useState("All");
  const [levelFilter, setLevelFilter] = useState("All");
  const [participantFilter, setParticipantFilter] = useState("");
  const [debouncedParticipant, setDebouncedParticipant] = useState("");
  const [sortBy, setSortBy] = useState("date");

  const [selectedSessionId, setSelectedSessionId] = useState(null);
  const [detailState, setDetailState] = useState({ id: null, data: null });

  const [delayState, setDelayState] = useState({ key: null, report: null });

  const [error, setError] = useState("");
  const [refreshKey, setRefreshKey] = useState(0);

  const handleError = useCallback(
    (err) => {
      if (err?.name === "AbortError") return;
      if (err instanceof UnauthorizedError) {
        navigate("/login", {
          replace: true,
          state: { from: { pathname: "/researcher" }, reason: "researcher-login" },
        });
        return;
      }
      setError(err?.message || "Something went wrong while loading data.");
    },
    [navigate]
  );

  const dateParams = useMemo(() => ({ from: dateFrom, to: dateTo }), [dateFrom, dateTo]);

  const resultFilters = useMemo(
    () => ({
      ...dateParams,
      testType: testFilter,
      nBackLevel: levelFilter,
      participant: debouncedParticipant.trim(),
    }),
    [dateParams, testFilter, levelFilter, debouncedParticipant]
  );

  const analysisParams = useMemo(() => ({ ...dateParams, sessionRule }), [dateParams, sessionRule]);

  useEffect(() => {
    const timer = setTimeout(() => setDebouncedParticipant(participantFilter), 300);
    return () => clearTimeout(timer);
  }, [participantFilter]);

  const overviewKey = `${JSON.stringify(analysisParams)}#${refreshKey}`;
  const resultsKey = `${JSON.stringify(resultFilters)}#${refreshKey}`;

  // Özet kartlar + iki ölçüt için analizler.
  useEffect(() => {
    const controller = new AbortController();

    Promise.all([
      getSessions(dateParams, controller.signal),
      getAnalysis({ ...analysisParams, metric: "accuracy" }, controller.signal),
      getAnalysis({ ...analysisParams, metric: "reactionTime" }, controller.signal),
    ])
      .then(([sessions, accuracy, reactionTime]) =>
        setOverviewState({ key: overviewKey, summary: sessions.summary, accuracy, reactionTime })
      )
      .catch((err) => {
        if (controller.signal.aborted) return;
        setOverviewState((previous) => ({ ...previous, key: overviewKey }));
        handleError(err);
      });

    return () => controller.abort();
  }, [overviewKey, dateParams, analysisParams, handleError]);

  // Sonuç tablosu (filtreler API'de uygulanır).
  useEffect(() => {
    const controller = new AbortController();

    getSessions(resultFilters, controller.signal)
      .then((data) =>
        setResultsState({ key: resultsKey, rows: Array.isArray(data.results) ? data.results : [] })
      )
      .catch((err) => {
        if (controller.signal.aborted) return;
        setResultsState((previous) => ({ ...previous, key: resultsKey }));
        handleError(err);
      });

    return () => controller.abort();
  }, [resultsKey, resultFilters, handleError]);

  // Tahmini gecikmeler: yalnızca sekme açıkken yüklenir.
  const delayKey = `${JSON.stringify(dateParams)}#${refreshKey}`;
  const delaysOpen = tab === "delays";

  useEffect(() => {
    if (!delaysOpen) return undefined;

    const controller = new AbortController();

    getDelays(dateParams, controller.signal)
      .then((report) => setDelayState({ key: delayKey, report }))
      .catch((err) => {
        if (!controller.signal.aborted) handleError(err);
      });

    return () => controller.abort();
  }, [delaysOpen, delayKey, dateParams, handleError]);

  // Oturum ayrıntısı.
  useEffect(() => {
    if (selectedSessionId === null) return undefined;

    const controller = new AbortController();

    getSessionDetail(selectedSessionId, controller.signal)
      .then((data) => setDetailState({ id: selectedSessionId, data }))
      .catch((err) => {
        if (controller.signal.aborted) return;
        setSelectedSessionId(null);
        handleError(err);
      });

    return () => controller.abort();
  }, [selectedSessionId, handleError]);

  const overviewLoading = overviewState.key !== overviewKey;
  const resultsLoading = resultsState.key !== resultsKey;
  const results = resultsState.rows;
  const summary = overviewState.summary;
  const analyses = { accuracy: overviewState.accuracy, reactionTime: overviewState.reactionTime };
  const detail = detailState.id === selectedSessionId ? detailState.data : null;
  const detailLoading = selectedSessionId !== null && detailState.id !== selectedSessionId;

  const sortedResults = useMemo(() => {
    const value = (v, fallback) => (v === null || v === undefined ? fallback : v);

    return [...results].sort((a, b) => {
      switch (sortBy) {
        case "accuracy-desc":
          return value(b.accuracyPercent, -1) - value(a.accuracyPercent, -1);
        case "accuracy-asc":
          return value(a.accuracyPercent, 101) - value(b.accuracyPercent, 101);
        case "reaction-asc":
          return value(a.averageReactionTimeMs, Infinity) - value(b.averageReactionTimeMs, Infinity);
        case "reaction-desc":
          return value(b.averageReactionTimeMs, -1) - value(a.averageReactionTimeMs, -1);
        case "date-asc":
          return new Date(a.startedAtUtc) - new Date(b.startedAtUtc);
        default:
          return new Date(b.startedAtUtc) - new Date(a.startedAtUtc);
      }
    });
  }, [results, sortBy]);

  const activeAnalysis = analyses[metric];
  const accuracy = analyses.accuracy;
  const reaction = analyses.reactionTime;
  const statParams = { ...analysisParams, metric };

  const clearResultFilters = () => {
    setTestFilter("All");
    setLevelFilter("All");
    setParticipantFilter("");
    setSortBy("date");
  };

  const renderOverview = () => (
    <>
      <div className="researcher-stats rp-stats-6">
        <StatCard
          label="Participants"
          value={formatNumber(summary?.totalParticipants, 0)}
          info="With at least one completed test"
        />
        <StatCard label="Completed tests" value={formatNumber(summary?.completedTests, 0)} info="Completed sessions" />
        <StatCard
          label="Total trials"
          value={formatNumber(summary?.totalTrials, 0)}
          info="Scored trials (practice excluded)"
        />
        <StatCard
          label="Overall accuracy"
          value={summary?.overallAccuracyPercent == null ? "—" : `${formatNumber(summary.overallAccuracyPercent)}%`}
          info={`${formatNumber(summary?.totalCorrect, 0)} correct / ${formatNumber(summary?.totalErrors, 0)} errors`}
        />
        <StatCard
          label="Avg. reaction time"
          value={summary?.averageReactionTimeMs == null ? "—" : `${formatNumber(summary.averageReactionTimeMs, 0)} ms`}
          info="Mean of session averages"
        />
        <StatCard
          label="Avg. test duration"
          value={formatDuration(summary?.averageDurationMs)}
          info="First scored trial to last answer"
        />
      </div>

      <div className="rp-grid-2">
        <KeyFindingsPanel findings={accuracy?.keyFindings} unit="%" title="Key findings: accuracy" compact />
        <KeyFindingsPanel findings={reaction?.keyFindings} unit="ms" title="Key findings: reaction time" compact />
      </div>

      {summary?.sessionsWithDataNotes > 0 && (
        <div className="rp-note">
          {summary.sessionsWithDataNotes} session(s) had data corrections (duplicate trial records or test type
          spelling). They are marked “corrected” in Participant Results.
        </div>
      )}

      <div className="rp-grid-2">
        <Section title="Accuracy by test type" description="Mean accuracy per test type and N-Back level.">
          <GroupedColumnChart rows={accuracy?.descriptives ?? []} unit="%" valueLabel="accuracy" />
        </Section>
        <Section title="Reaction time by test type" description="Mean reaction time per test type and N-Back level.">
          <GroupedColumnChart rows={reaction?.descriptives ?? []} unit="ms" valueLabel="reaction time" />
        </Section>
        <Section title="Accuracy across levels" description="How accuracy changes from 1-Back to 3-Back.">
          <LevelLineChart rows={accuracy?.descriptives ?? []} unit="%" valueLabel="accuracy" />
        </Section>
        <Section title="Reaction time across levels" description="How reaction time changes from 1-Back to 3-Back.">
          <LevelLineChart rows={reaction?.descriptives ?? []} unit="ms" valueLabel="reaction time" />
        </Section>
      </div>
    </>
  );

  const renderResults = () => (
    <Section
      title="Participant results"
      description="Completed test sessions. Accuracy and reaction time are calculated from the trial records."
      actions={
        <ExportButton label="Export filtered CSV" path="sessions.csv" params={resultFilters} onError={handleError} />
      }
    >
      <div className="researcher-filters">
        <div className="researcher-filter-field">
          <label htmlFor="participantFilter">Participant</label>
          <input
            id="participantFilter"
            type="text"
            placeholder="e.g., P001"
            value={participantFilter}
            onChange={(e) => setParticipantFilter(e.target.value)}
          />
        </div>
        <div className="researcher-filter-field">
          <label htmlFor="testFilter">Test type</label>
          <select id="testFilter" value={testFilter} onChange={(e) => setTestFilter(e.target.value)}>
            <option value="All">All tests</option>
            {TEST_TYPES.map((type) => (
              <option key={type} value={type}>
                {type}
              </option>
            ))}
          </select>
        </div>
        <div className="researcher-filter-field">
          <label htmlFor="levelFilter">N-Back level</label>
          <select id="levelFilter" value={levelFilter} onChange={(e) => setLevelFilter(e.target.value)}>
            <option value="All">All levels</option>
            {LEVELS.map((level) => (
              <option key={level} value={level}>
                {level}-Back
              </option>
            ))}
          </select>
        </div>
        <div className="researcher-filter-field">
          <label htmlFor="sortBy">Sort by</label>
          <select id="sortBy" value={sortBy} onChange={(e) => setSortBy(e.target.value)}>
            <option value="date">Newest first</option>
            <option value="date-asc">Oldest first</option>
            <option value="accuracy-desc">Highest accuracy</option>
            <option value="accuracy-asc">Lowest accuracy</option>
            <option value="reaction-asc">Fastest reaction time</option>
            <option value="reaction-desc">Slowest reaction time</option>
          </select>
        </div>
        <button type="button" className="researcher-clear-button" onClick={clearResultFilters}>
          Clear filters
        </button>
      </div>

      <div className="researcher-result-count">
        {resultsLoading ? "Loading test results…" : `${sortedResults.length} test results`}
      </div>

      <div className="researcher-table-wrapper">
        <table className="researcher-table">
          <thead>
            <tr>
              <th>Participant</th>
              <th>Test type</th>
              <th>N-Back</th>
              <th>Accuracy</th>
              <th>Correct / Errors</th>
              <th>Avg. reaction</th>
              <th>Duration</th>
              <th>Date</th>
              <th>Details</th>
            </tr>
          </thead>
          <tbody>
            {sortedResults.map((r) => (
              <tr key={r.id}>
                <td>
                  <strong>{r.participantCode}</strong>
                  {r.dataNotes?.length > 0 && (
                    <span className="rp-flag" title={r.dataNotes.join("\n")}>
                      corrected
                    </span>
                  )}
                </td>
                <td>
                  <TypeLabel type={r.testType} />
                </td>
                <td>
                  <span className="researcher-level">{r.nBackLevel}-Back</span>
                </td>
                <td>
                  <span className="researcher-accuracy">
                    {r.accuracyPercent == null ? "—" : `${formatNumber(r.accuracyPercent)}%`}
                  </span>
                </td>
                <td>
                  {r.correctCount} / {r.errorCount}
                </td>
                <td>{r.averageReactionTimeMs == null ? "—" : `${formatNumber(r.averageReactionTimeMs, 0)} ms`}</td>
                <td>{formatDuration(r.totalDurationMs)}</td>
                <td>{formatDate(r.startedAtUtc)}</td>
                <td>
                  <button type="button" className="researcher-detail-button" onClick={() => setSelectedSessionId(r.id)}>
                    Details
                  </button>
                </td>
              </tr>
            ))}
            {!resultsLoading && sortedResults.length === 0 && (
              <tr>
                <td colSpan="9" className="researcher-empty">
                  No completed test sessions match the selected filters.
                </td>
              </tr>
            )}
          </tbody>
        </table>
      </div>
    </Section>
  );

  const renderStatistics = () => {
    if (!activeAnalysis) {
      return <div className="researcher-state-message">Loading analysis…</div>;
    }

    const a = activeAnalysis;
    const unit = a.unit;

    return (
      <>
        <KeyFindingsPanel
          findings={a.keyFindings}
          unit={unit}
          actions={
            <ExportButton
              label="Export CSV"
              path="analysis.csv"
              params={{ ...statParams, table: "key-findings" }}
              onError={handleError}
            />
          }
        />

        <Section
          title="Sample"
          description={`Measure: ${METRICS.find((m) => m.id === a.metric)?.label} · Repeated sessions: ${
            SESSION_RULES.find((r) => r.id === a.sessionRule)?.label
          } · α = ${a.alpha}`}
        >
          <div className="rp-sample">
            <div>
              <span>Participants with data</span>
              <strong>{a.sample.participantsWithData}</strong>
            </div>
            <div>
              <span>Completed all {a.sample.totalConditions} conditions</span>
              <strong>{a.sample.participantsWithAllConditions}</strong>
            </div>
            <div>
              <span>Conditions with repeated sessions</span>
              <strong>{a.sample.cellsWithMultipleSessions}</strong>
            </div>
          </div>
          {a.notes.map((note) => (
            <div className="rp-note" key={note}>
              {note}
            </div>
          ))}
          {a.sample.incompleteParticipants.length > 0 && (
            <details className="rp-details">
              <summary>Participants with missing conditions ({a.sample.incompleteParticipants.length})</summary>
              <ul>
                {a.sample.incompleteParticipants.map((p) => (
                  <li key={p.participantCode}>
                    <strong>{p.participantCode}</strong>: {p.completedCells}/{a.sample.totalConditions} completed.
                    Missing: {p.missingConditions.join(", ")}
                  </li>
                ))}
              </ul>
            </details>
          )}
        </Section>

        <Section
          title="Descriptive statistics"
          description="One value per participant and condition."
          actions={
            <ExportButton
              label="Export CSV"
              path="analysis.csv"
              params={{ ...statParams, table: "descriptives" }}
              onError={handleError}
            />
          }
        >
          <div className="researcher-table-wrapper">
            <table className="researcher-table rp-stat-table">
              <thead>
                <tr>
                  <th>N-Back</th>
                  <th>Test type</th>
                  <th>N</th>
                  <th>Mean</th>
                  <th>Median</th>
                  <th>SD</th>
                  <th>Min</th>
                  <th>Max</th>
                  <th>Correct (mean)</th>
                  <th>Errors (mean)</th>
                </tr>
              </thead>
              <tbody>
                {a.descriptives.map((d) => (
                  <tr key={`${d.nBackLevel}-${d.testType}`}>
                    <td>{d.nBackLevel}-Back</td>
                    <td className="rp-left">
                      <TypeLabel type={d.testType} />
                    </td>
                    <td>{d.n}</td>
                    <td>{formatNumber(d.mean, 2)}</td>
                    <td>{formatNumber(d.median, 2)}</td>
                    <td>{formatNumber(d.stdDev, 2)}</td>
                    <td>{formatNumber(d.min, 2)}</td>
                    <td>{formatNumber(d.max, 2)}</td>
                    <td>{formatNumber(d.correctMean, 2)}</td>
                    <td>{formatNumber(d.errorMean, 2)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Section>

        <div className="rp-grid-2">
          <Section title="Comparison by test type" description={`Mean ${unit === "%" ? "accuracy" : "reaction time"} per condition.`}>
            <GroupedColumnChart rows={a.descriptives} unit={unit} valueLabel={a.metric} />
          </Section>
          <Section title="Distribution (box plot)" description="Median, quartiles and 1.5×IQR whiskers per condition.">
            <BoxPlotChart boxes={a.boxPlots} unit={unit} valueLabel={a.metric} />
          </Section>
        </div>

        <Section
          title="Friedman test and repeated measures ANOVA"
          description="Only participants with every compared condition are included (N)."
          actions={
            <ExportButton
              label="Export CSV"
              path="analysis.csv"
              params={{ ...statParams, table: "omnibus" }}
              onError={handleError}
            />
          }
        >
          <div className="researcher-table-wrapper">
            <table className="researcher-table rp-stat-table">
              <thead>
                <tr>
                  <th rowSpan="2">Comparison</th>
                  <th rowSpan="2">N</th>
                  <th colSpan="4">Friedman</th>
                  <th colSpan="4">Repeated measures ANOVA</th>
                </tr>
                <tr>
                  <th>χ² (df)</th>
                  <th>p</th>
                  <th>Kendall&apos;s W</th>
                  <th>Result</th>
                  <th>F (df)</th>
                  <th>p</th>
                  <th>Partial η²</th>
                  <th>Result</th>
                </tr>
              </thead>
              <tbody>
                {a.omnibus.map((o) => (
                  <tr key={o.label}>
                    <td className="rp-left">{omnibusLabel(o)}</td>
                    <td>{o.n}</td>
                    <td>
                      {formatNumber(o.friedman.chiSquare, 3)} <span className="rp-muted">({o.friedman.df})</span>
                    </td>
                    <td>{formatP(o.friedman.pValue)}</td>
                    <td>{formatNumber(o.friedman.kendallW, 3)}</td>
                    <td>
                      <SignificanceBadge value={o.friedmanSignificant} />
                    </td>
                    <td>
                      {formatNumber(o.anova.f, 3)}{" "}
                      <span className="rp-muted">
                        ({o.anova.dfNum}, {o.anova.dfDen})
                      </span>
                    </td>
                    <td>{formatP(o.anova.pValue)}</td>
                    <td>{formatNumber(o.anova.partialEtaSquared, 3)}</td>
                    <td>
                      <SignificanceBadge value={o.anovaSignificant} />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Section>

        <div className="rp-section-title">
          <div>
            <h2>Pairwise comparisons</h2>
            <p>
              Bonferroni-corrected p = raw p × number of comparisons in the table (capped at 1). A result is
              significant when the corrected p &lt; {a.alpha}.
            </p>
          </div>
          <ExportButton
            label="Export pairwise CSV"
            path="analysis.csv"
            params={{ ...statParams, table: "pairwise" }}
            onError={handleError}
          />
        </div>

        {LEVELS.map((level) => (
          <PairwiseTable
            key={level}
            rows={a.pairwise.filter((p) => p.scope === "level" && p.nBackLevel === level)}
            title={`${level}-Back: test types`}
            description="Six pairwise comparisons, Bonferroni × 6."
          />
        ))}
        <PairwiseTable
          rows={a.pairwise.filter((p) => p.scope === "test-types")}
          title="Test types (mean of the three levels)"
          description="Participants who completed all three levels of both test types. Bonferroni × 6."
        />
        <PairwiseTable
          rows={a.pairwise.filter((p) => p.scope === "levels")}
          title="N-Back levels (mean of the four test types)"
          description="Participants who completed all four test types at both levels. Bonferroni × 3."
        />
      </>
    );
  };

  const diagnosticsExport = (table) => (
    <ExportButton label="Export CSV" path="analysis.csv" params={{ ...statParams, table }} onError={handleError} />
  );

  const renderDiagnostics = (Panel) =>
    activeAnalysis ? (
      <Panel analysis={activeAnalysis} exportButton={diagnosticsExport} />
    ) : (
      <div className="researcher-state-message">Loading analysis…</div>
    );

  const renderDelays = () =>
    delayState.key === delayKey ? (
      <DelaysPanel
        report={delayState.report}
        summaryExport={
          <ExportButton label="Export CSV" path="delays.csv" params={dateParams} onError={handleError} />
        }
        trialsExport={
          <ExportButton label="Export trial-level CSV" path="trials.csv" params={dateParams} onError={handleError} />
        }
        onSelectSession={setSelectedSessionId}
      />
    ) : (
      !error && <div className="researcher-state-message">Loading delays…</div>
    );

  const renderExport = () => (
    <Section
      title="Export"
      description={`Files use the date range and repeated-session rule above. Analysis files use: ${
        METRICS.find((m) => m.id === metric)?.label
      }.`}
    >
      <div className="rp-export-grid">
        <div className="rp-export-card">
          <h3>Filtered session data</h3>
          <p>The Participant Results table with its current filters, one row per session.</p>
          <ExportButton label="Download CSV" path="sessions.csv" params={resultFilters} onError={handleError} />
        </div>
        <div className="rp-export-card">
          <h3>Estimated delays</h3>
          <p>Trial-level data with the estimated delay before each stimulus, and the delay summary per condition.</p>
          <div className="rp-actions">
            <ExportButton label="Trial data" path="trials.csv" params={dateParams} onError={handleError} />
            <ExportButton label="Delay summary" path="delays.csv" params={dateParams} onError={handleError} />
          </div>
        </div>
        <div className="rp-export-card">
          <h3>Analysis tables</h3>
          <p>Key findings, descriptive statistics, omnibus and pairwise tests, the participant × condition data matrix, assumption checks and outliers.</p>
          <div className="rp-actions">
            <ExportButton label="Key findings" path="analysis.csv" params={{ ...statParams, table: "key-findings" }} onError={handleError} />
            <ExportButton label="Descriptives" path="analysis.csv" params={{ ...statParams, table: "descriptives" }} onError={handleError} />
            <ExportButton label="Friedman / ANOVA" path="analysis.csv" params={{ ...statParams, table: "omnibus" }} onError={handleError} />
            <ExportButton label="Pairwise" path="analysis.csv" params={{ ...statParams, table: "pairwise" }} onError={handleError} />
            <ExportButton label="Data matrix" path="analysis.csv" params={{ ...statParams, table: "cells" }} onError={handleError} />
            <ExportButton label="Assumption checks" path="analysis.csv" params={{ ...statParams, table: "assumptions-pairwise" }} onError={handleError} />
            <ExportButton label="Outliers" path="analysis.csv" params={{ ...statParams, table: "outliers" }} onError={handleError} />
            <ExportButton label="Mahalanobis" path="analysis.csv" params={{ ...statParams, table: "mahalanobis" }} onError={handleError} />
          </div>
        </div>
        <div className="rp-export-card">
          <h3>Report</h3>
          <p>A printable report with the key findings, a chart and all test tables. Print it to PDF if needed.</p>
          <ExportButton label="Download report (HTML)" path="report.html" params={statParams} onError={handleError} />
        </div>
        <div className="rp-export-card">
          <h3>Save analysis results</h3>
          <p>The complete analysis output as JSON, with the date, settings and sample sizes it was run with.</p>
          <ExportButton label="Download JSON" path="analysis.json" params={statParams} onError={handleError} />
        </div>
      </div>
    </Section>
  );

  const session = detail?.session;

  return (
    <div className="researcher-page">
      <nav className="researcher-navbar">
        <div className="researcher-logo">
          <div className="researcher-logo-box">S</div>
          <span>SynNB</span>
        </div>
        <button className="researcher-home-button" onClick={() => navigate("/")}>
          ← Home
        </button>
      </nav>

      <main className="researcher-container">
        <div className="researcher-header">
          <span className="researcher-badge">RESEARCHER PANEL</span>
          <h1>Researcher Panel</h1>
          <p>Live results and statistical analyses from the SynNB database. Participants are shown with anonymous codes.</p>
        </div>

        <div className="rp-toolbar">
          <div className="researcher-filter-field">
            <label htmlFor="dateFrom">From</label>
            <input id="dateFrom" type="date" value={dateFrom} onChange={(e) => setDateFrom(e.target.value)} />
          </div>
          <div className="researcher-filter-field">
            <label htmlFor="dateTo">To</label>
            <input id="dateTo" type="date" value={dateTo} onChange={(e) => setDateTo(e.target.value)} />
          </div>
          <div className="researcher-filter-field">
            <label htmlFor="sessionRule">Repeated sessions</label>
            <select id="sessionRule" value={sessionRule} onChange={(e) => setSessionRule(e.target.value)}>
              {SESSION_RULES.map((r) => (
                <option key={r.id} value={r.id}>
                  {r.label}
                </option>
              ))}
            </select>
          </div>
          {["statistics", "assumptions", "outliers", "export"].includes(tab) && (
            <div className="researcher-filter-field">
              <label htmlFor="metric">Measure</label>
              <select id="metric" value={metric} onChange={(e) => setMetric(e.target.value)}>
                {METRICS.map((m) => (
                  <option key={m.id} value={m.id}>
                    {m.label}
                  </option>
                ))}
              </select>
            </div>
          )}
          <button
            type="button"
            className="researcher-clear-button"
            onClick={() => {
              setError("");
              setRefreshKey((k) => k + 1);
            }}
            disabled={overviewLoading || resultsLoading}
          >
            {overviewLoading || resultsLoading ? "Loading…" : "Refresh data"}
          </button>
        </div>

        <div className="rp-tabs" role="tablist">
          {TABS.map((t) => (
            <button
              key={t.id}
              type="button"
              role="tab"
              aria-selected={tab === t.id}
              className={`rp-tab ${tab === t.id ? "rp-tab-active" : ""}`}
              onClick={() => setTab(t.id)}
            >
              {t.label}
            </button>
          ))}
        </div>

        {error && (
          <div className="researcher-state-message researcher-error-message">
            <strong>Failed to load data</strong>
            <p>{error}</p>
            <button
              type="button"
              className="researcher-detail-button"
              onClick={() => {
                setError("");
                setRefreshKey((k) => k + 1);
              }}
            >
              Try again
            </button>
          </div>
        )}

        {tab === "overview" &&
          (overviewLoading && !summary ? <div className="researcher-state-message">Loading…</div> : renderOverview())}
        {tab === "results" && renderResults()}
        {tab === "statistics" && renderStatistics()}
        {tab === "assumptions" && renderDiagnostics(AssumptionsPanel)}
        {tab === "outliers" && renderDiagnostics(OutliersPanel)}
        {tab === "delays" && renderDelays()}
        {tab === "export" && renderExport()}
      </main>

      {selectedSessionId !== null && (
        <div
          className="researcher-modal-backdrop"
          onMouseDown={(e) => {
            if (e.target === e.currentTarget) setSelectedSessionId(null);
          }}
        >
          <section className="researcher-modal rp-modal" role="dialog" aria-modal="true" aria-labelledby="rp-modal-title">
            <div className="researcher-modal-header">
              <div>
                <span className="researcher-badge">SESSION DETAILS</span>
                <h2 id="rp-modal-title">
                  {session ? `${session.participantCode} · ${session.testType} · ${session.nBackLevel}-Back` : "Session"}
                </h2>
              </div>
              <button
                type="button"
                className="researcher-modal-close"
                onClick={() => setSelectedSessionId(null)}
                aria-label="Close detail window"
              >
                ×
              </button>
            </div>

            {detailLoading || !detail ? (
              <div className="researcher-state-message">Loading session…</div>
            ) : (
              <>
                <div className="researcher-detail-grid">
                  <div>
                    <span>Session ID</span>
                    <strong>{session?.id}</strong>
                  </div>
                  <div>
                    <span>Accuracy</span>
                    <strong>{formatNumber(session?.accuracyPercent)}%</strong>
                  </div>
                  <div>
                    <span>Correct / Errors</span>
                    <strong>
                      {session?.correctCount} / {session?.errorCount}
                    </strong>
                  </div>
                  <div>
                    <span>Avg. reaction (all / correct)</span>
                    <strong>
                      {formatNumber(session?.averageReactionTimeMs, 0)} / {formatNumber(session?.averageCorrectReactionTimeMs, 0)} ms
                    </strong>
                  </div>
                  <div>
                    <span>Hits / Misses</span>
                    <strong>
                      {detail.signalDetection.hits} / {detail.signalDetection.misses}
                    </strong>
                  </div>
                  <div>
                    <span>False alarms / Correct rejections</span>
                    <strong>
                      {detail.signalDetection.falseAlarms} / {detail.signalDetection.correctRejections}
                    </strong>
                  </div>
                  <div>
                    <span>Test duration</span>
                    <strong>{formatDuration(session?.totalDurationMs)}</strong>
                  </div>
                  <div>
                    <span>Started</span>
                    <strong>{formatDateTime(session?.startedAtUtc)}</strong>
                  </div>
                </div>

                {session?.dataNotes?.length > 0 && <div className="rp-note">{session.dataNotes.join(" ")}</div>}

                <div className="researcher-table-wrapper rp-trials">
                  <table className="researcher-table">
                    <thead>
                      <tr>
                        <th>Trial</th>
                        <th>Stimulus</th>
                        <th>Target</th>
                        <th>Response</th>
                        <th>Result</th>
                        <th>Reaction time</th>
                        <th>Est. delay before</th>
                      </tr>
                    </thead>
                    <tbody>
                      {detail.trials.map((t) => (
                        <tr key={t.trialNumber}>
                          <td>{t.trialNumber}</td>
                          <td>{t.stimulus}</td>
                          <td>{t.isTarget ? "Yes" : "No"}</td>
                          <td>{t.response ?? "—"}</td>
                          <td>{t.isCorrect == null ? "—" : t.isCorrect ? "Correct" : "Error"}</td>
                          <td>{t.reactionTimeMs == null ? "—" : `${formatNumber(t.reactionTimeMs, 0)} ms`}</td>
                          <td>{t.estimatedDelayMs == null ? "—" : `${formatNumber(t.estimatedDelayMs, 0)} ms`}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </>
            )}

            <button type="button" className="researcher-modal-done" onClick={() => setSelectedSessionId(null)}>
              Close
            </button>
          </section>
        </div>
      )}
    </div>
  );
}

export default ResearcherPanel;
