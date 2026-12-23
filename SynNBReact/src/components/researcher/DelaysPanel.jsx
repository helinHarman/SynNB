import { useMemo, useState } from "react";
import { BoxPlotChart, GroupedColumnChart } from "./Charts.jsx";
import { SERIES_COLORS } from "./chartTheme.js";

// Uyaranlar arası tahmini gecikme sekmesi. Değerler API'den hazır gelir.

function ms(value) {
  if (value === null || value === undefined) return "—";
  return Number(value).toLocaleString("en-US", { maximumFractionDigits: 0 });
}

function Card({ label, value, info }) {
  return (
    <div className="researcher-stat-card">
      <span className="researcher-stat-label">{label}</span>
      <strong>{value}</strong>
      <span className="researcher-stat-info">{info}</span>
    </div>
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

function TypeCell({ type }) {
  return (
    <span className="rp-type">
      <span className="rp-legend-swatch" style={{ background: SERIES_COLORS[type] }} />
      {type}
    </span>
  );
}

function StatCells({ delay }) {
  return (
    <>
      <td>{ms(delay.mean)}</td>
      <td>{ms(delay.median)}</td>
      <td>{ms(delay.stdDev)}</td>
      <td>{ms(delay.min)}</td>
      <td>{ms(delay.max)}</td>
      <td>{ms(delay.p95)}</td>
    </>
  );
}

const STAT_HEADERS = ["Mean", "Median", "SD", "Min", "Max", "95th pct."];

const SORTS = {
  mean: (a, b) => (b.delay.mean ?? -1) - (a.delay.mean ?? -1),
  max: (a, b) => (b.delay.max ?? -1) - (a.delay.max ?? -1),
  date: (a, b) => new Date(b.startedAtUtc) - new Date(a.startedAtUtc),
};

export function DelaysPanel({ report, summaryExport, trialsExport, onSelectSession }) {
  const [sortBy, setSortBy] = useState("mean");
  const sessions = useMemo(() => [...report.sessions].sort(SORTS[sortBy]), [report, sortBy]);

  const { overall } = report;
  const conditions = report.rows.filter((r) => r.nBackLevel !== null && r.testType !== null);
  const chartRows = conditions.map((r) => ({
    nBackLevel: r.nBackLevel,
    testType: r.testType,
    mean: r.delay.mean,
    stdDev: r.delay.stdDev,
    n: r.delay.trials,
  }));

  return (
    <>
      <div className="rp-note">
        <strong>Estimated values.</strong> The delay is the time between an answer and the next stimulus, calculated
        from existing records: time between two saved answers − reaction time of the second answer. The save time is
        set on the server, so network variation is included, and the part caused by saving cannot be separated. The
        first scored trial of each session has no value.
      </div>

      <div className="researcher-stats rp-stats-6">
        <Card label="Median delay" value={`${ms(overall.median)} ms`} info="Half of the delays are shorter" />
        <Card label="Mean delay" value={`${ms(overall.mean)} ms`} info={`SD ${ms(overall.stdDev)} ms`} />
        <Card label="95th percentile" value={`${ms(overall.p95)} ms`} info="95% of the delays are shorter" />
        <Card label="Shortest delay" value={`${ms(overall.min)} ms`} info="Across all trials" />
        <Card label="Longest delay" value={`${ms(overall.max)} ms`} info="Across all trials" />
        <Card label="Delays" value={ms(overall.trials)} info={`From ${ms(report.sessions.length)} completed sessions`} />
      </div>

      <div className="rp-grid-2">
        <Block title="Mean delay by test type" description="Mean estimated delay per test type and N-Back level.">
          <GroupedColumnChart rows={chartRows} unit="ms" valueLabel="estimated delay" />
        </Block>
        <Block title="Distribution (box plot)" description="Each value is the mean delay of one session.">
          <BoxPlotChart boxes={report.boxPlots} unit="ms" valueLabel="estimated delay" />
        </Block>
      </div>

      <Block
        title="Delay by condition"
        description="Estimated delay in milliseconds, over all trials of all completed sessions."
        actions={summaryExport}
      >
        <div className="researcher-table-wrapper">
          <table className="researcher-table rp-stat-table">
            <thead>
              <tr>
                <th>N-Back</th>
                <th>Test type</th>
                <th>Sessions</th>
                <th>Delays</th>
                {STAT_HEADERS.map((h) => (
                  <th key={h}>{h}</th>
                ))}
              </tr>
            </thead>
            <tbody>
              {report.rows.map((r) => (
                <tr key={`${r.scope}-${r.nBackLevel}-${r.testType}`}>
                  <td>{r.nBackLevel === null ? "All levels" : `${r.nBackLevel}-Back`}</td>
                  <td className="rp-left">{r.testType === null ? "All test types" : <TypeCell type={r.testType} />}</td>
                  <td>{r.sessions}</td>
                  <td>{r.delay.trials}</td>
                  <StatCells delay={r.delay} />
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Block>

      <Block
        title="Delay by session"
        description="Open a session to see the delay before each trial."
        actions={trialsExport}
      >
        <div className="researcher-filters">
          <div className="researcher-filter-field">
            <label htmlFor="delaySort">Sort by</label>
            <select id="delaySort" value={sortBy} onChange={(e) => setSortBy(e.target.value)}>
              <option value="mean">Highest mean delay</option>
              <option value="max">Longest single delay</option>
              <option value="date">Newest first</option>
            </select>
          </div>
        </div>
        <div className="researcher-table-wrapper rp-delay-sessions">
          <table className="researcher-table rp-stat-table">
            <thead>
              <tr>
                <th>Participant</th>
                <th>Test type</th>
                <th>N-Back</th>
                <th>Date</th>
                {STAT_HEADERS.map((h) => (
                  <th key={h}>{h}</th>
                ))}
                <th>Details</th>
              </tr>
            </thead>
            <tbody>
              {sessions.map((s) => (
                <tr key={s.sessionId}>
                  <td>
                    <strong>{s.participantCode}</strong>
                  </td>
                  <td className="rp-left">
                    <TypeCell type={s.testType} />
                  </td>
                  <td>{s.nBackLevel}-Back</td>
                  <td>{new Date(s.startedAtUtc).toLocaleDateString("en-GB")}</td>
                  <StatCells delay={s.delay} />
                  <td>
                    <button
                      type="button"
                      className="researcher-detail-button"
                      onClick={() => onSelectSession(s.sessionId)}
                    >
                      Details
                    </button>
                  </td>
                </tr>
              ))}
              {sessions.length === 0 && (
                <tr>
                  <td colSpan="11" className="researcher-empty">
                    No completed test sessions in this date range.
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
      </Block>
    </>
  );
}
