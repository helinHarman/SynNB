import { useEffect, useMemo, useState } from "react";
import { useNavigate } from "react-router-dom";

const API_BASE_URL = (
  import.meta.env.VITE_API_URL ||
  "https://synnb-production.up.railway.app"
).replace(/\/$/, "");

const TEST_TYPES = [
  "Standard",
  "Spatial",
  "Gamified",
  "Spatial Gamified",
];

function formatDate(dateValue) {
  if (!dateValue) return "—";

  const date = new Date(dateValue);

  if (Number.isNaN(date.getTime())) return "—";

  return date.toLocaleDateString("tr-TR");
}

function formatNumber(value, maximumFractionDigits = 1) {
  if (
    value === null ||
    value === undefined ||
    !Number.isFinite(Number(value))
  ) {
    return "—";
  }

  return Number(value).toLocaleString("tr-TR", {
    maximumFractionDigits,
  });
}

function formatDuration(milliseconds) {
  if (
    milliseconds === null ||
    milliseconds === undefined ||
    !Number.isFinite(Number(milliseconds)) ||
    Number(milliseconds) < 0
  ) {
    return "—";
  }

  const totalSeconds = Math.floor(Number(milliseconds) / 1000);
  const hours = Math.floor(totalSeconds / 3600);
  const minutes = Math.floor((totalSeconds % 3600) / 60);
  const seconds = totalSeconds % 60;

  if (hours > 0) {
    return `${hours} sa ${minutes} dk ${seconds} sn`;
  }

  return `${minutes} dk ${seconds} sn`;
}

function ResearcherPanel() {
  const navigate = useNavigate();

  const [results, setResults] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  const [testFilter, setTestFilter] = useState("All");
  const [levelFilter, setLevelFilter] = useState("All");
  const [participantFilter, setParticipantFilter] = useState("");
  const [sortBy, setSortBy] = useState("date");
  const [selectedResult, setSelectedResult] = useState(null);

  const fetchResults = async (signal) => {
    setLoading(true);
    setError("");

    try {
      const response = await fetch(
        `${API_BASE_URL}/api/test-sessions/researcher`,
        { signal }
      );

      if (!response.ok) {
        const responseText = await response.text();
        throw new Error(
          responseText ||
            `The API request failed (${response.status}).`
        );
      }

      const data = await response.json();

      if (!Array.isArray(data.results)) {
        throw new Error(
          "The API response does not contain a valid results list."
        );
      }

      const normalizedResults = data.results.map((item) => {
        // API'den gelebilecek olası isimlendirme (camelCase, PascalCase) farklarını güvene alıyoruz.
        const rawReaction = item.averageReactionTimeMs ?? item.AverageReactionTimeMs ?? item.reactionTime ?? item.ReactionTime;
        const rawDuration = item.totalDurationMs ?? item.TotalDurationMs ?? item.duration ?? item.Duration;

        return {
          id: item.participantCode ?? "Anonymous",
          sessionId: item.id,
          test: item.testType ?? "Unknown",
          level: Number(item.nBackLevel ?? 0),

          accuracy:
            item.accuracyPercent == null
              ? null
              : Number(item.accuracyPercent),

          reaction: rawReaction == null ? null : Number(rawReaction),

          duration: rawDuration == null ? null : Number(rawDuration),

          trials: Number(item.totalTrials ?? 0),
          correct: Number(item.correctCount ?? 0),
          incorrect: Number(item.errorCount ?? 0),

          date: item.startedAtUtc ?? item.createdAt ?? null,
          completedAt: item.completedAtUtc ?? null,
        };
      });

      setResults(normalizedResults);
    } catch (err) {
      if (err.name === "AbortError") return;

      console.error("Researcher panel API error:", err);

      setError(
        err.message ||
          "Failed to load test results. Please check the API connection."
      );
    } finally {
      if (!signal?.aborted) {
        setLoading(false);
      }
    }
  };

  useEffect(() => {
    const controller = new AbortController();

    fetchResults(controller.signal);

    return () => controller.abort();
  }, []);

  const filteredResults = useMemo(() => {
    const filtered = results.filter((result) => {
      const matchesTest =
        testFilter === "All" || result.test === testFilter;

      const matchesLevel =
        levelFilter === "All" ||
        result.level === Number(levelFilter);

      const matchesParticipant = result.id
        .toLowerCase()
        .includes(participantFilter.trim().toLowerCase());

      return (
        matchesTest &&
        matchesLevel &&
        matchesParticipant
      );
    });

    return [...filtered].sort((a, b) => {
      if (sortBy === "accuracy") {
        return (b.accuracy ?? -1) - (a.accuracy ?? -1);
      }

      if (sortBy === "reaction") {
        const reactionA =
          a.reaction ?? Number.MAX_SAFE_INTEGER;

        const reactionB =
          b.reaction ?? Number.MAX_SAFE_INTEGER;

        return reactionA - reactionB;
      }

      if (sortBy === "duration") {
        const durationA =
          a.duration ?? Number.MAX_SAFE_INTEGER;

        const durationB =
          b.duration ?? Number.MAX_SAFE_INTEGER;

        return durationA - durationB;
      }

      return (
        new Date(b.date ?? 0).getTime() -
        new Date(a.date ?? 0).getTime()
      );
    });
  }, [
    results,
    testFilter,
    levelFilter,
    participantFilter,
    sortBy,
  ]);

  const stats = useMemo(() => {
    const completedTests = filteredResults.length;

    const participants = new Set(
      filteredResults.map((result) => result.id)
    ).size;

    const totalTrials = filteredResults.reduce(
      (sum, result) => sum + result.trials,
      0
    );

    const validAccuracies = filteredResults
      .map((result) => result.accuracy)
      .filter(
        (value) =>
          value !== null &&
          Number.isFinite(value)
      );

    const validReactions = filteredResults
      .map((result) => result.reaction)
      .filter(
        (value) =>
          value !== null &&
          Number.isFinite(value) &&
          value >= 0
      );

    const validDurations = filteredResults
      .map((result) => result.duration)
      .filter(
        (value) =>
          value !== null &&
          Number.isFinite(value) &&
          value >= 0
      );

    const averageAccuracy = validAccuracies.length
      ? validAccuracies.reduce(
          (sum, value) => sum + value,
          0
        ) / validAccuracies.length
      : null;

    const averageReaction = validReactions.length
      ? validReactions.reduce(
          (sum, value) => sum + value,
          0
        ) / validReactions.length
      : null;

    const averageDuration = validDurations.length
      ? validDurations.reduce(
          (sum, value) => sum + value,
          0
        ) / validDurations.length
      : null;

    return {
      completedTests,
      participants,
      totalTrials,
      averageAccuracy,
      averageReaction,
      averageDuration,
    };
  }, [filteredResults]);

  const clearFilters = () => {
    setTestFilter("All");
    setLevelFilter("All");
    setParticipantFilter("");
    setSortBy("date");
  };

  return (
    <div className="researcher-page">
      <nav className="researcher-navbar">
        <div className="researcher-logo">
          <div className="researcher-logo-box">S</div>
          <span>SynNB</span>
        </div>

        <button
          className="researcher-home-button"
          onClick={() => navigate("/")}
        >
          ← Home
        </button>
      </nav>

      <main className="researcher-container">
        <div className="researcher-header">
          <span className="researcher-badge">
            RESEARCHER PANEL
          </span>

          <h1>Researcher Panel</h1>

          <p>
            Review the completed test results and performance
            metrics of anonymous participants.
          </p>
        </div>

        <div className="researcher-stats">
          <div className="researcher-stat-card">
            <span className="researcher-stat-label">
              Participant Count
            </span>
            <strong>{stats.participants}</strong>
            <span className="researcher-stat-info">
              Unique participants
            </span>
          </div>

          <div className="researcher-stat-card">
            <span className="researcher-stat-label">
              Completed Tests
            </span>
            <strong>{stats.completedTests}</strong>
            <span className="researcher-stat-info">
              Completed sessions
            </span>
          </div>

          <div className="researcher-stat-card">
            <span className="researcher-stat-label">
              Total Trials
            </span>
            <strong>{stats.totalTrials}</strong>
            <span className="researcher-stat-info">
              Total trials
            </span>
          </div>

          <div className="researcher-stat-card">
            <span className="researcher-stat-label">
              Average Accuracy
            </span>
            <strong>
              {stats.averageAccuracy === null
                ? "—"
                : `${formatNumber(stats.averageAccuracy)}%`}
            </strong>
            <span className="researcher-stat-info">
              Average of test accuracy rates
            </span>
          </div>

          <div className="researcher-stat-card">
            <span className="researcher-stat-label">
              Average Reaction Time
            </span>
            <strong>
              {stats.averageReaction === null
                ? "—"
                : `${Math.round(stats.averageReaction)} ms`}
            </strong>
            <span className="researcher-stat-info">
              Average of recorded reaction times
            </span>
          </div>

          <div className="researcher-stat-card">
            <span className="researcher-stat-label">
              Average Test Duration
            </span>
            <strong>
              {stats.averageDuration === null
                ? "—"
                : formatDuration(stats.averageDuration)}
            </strong>
            <span className="researcher-stat-info">
              Average duration of completed tests
            </span>
          </div>
        </div>

        <section className="researcher-results-section">
          <div className="researcher-section-header">
            <div>
              <h2>Test Results</h2>
              <p>
                Filter by test type, level, and anonymous
                participant code.
              </p>
            </div>

            <button
              type="button"
              className="researcher-clear-button"
              onClick={() => fetchResults()}
              disabled={loading}
            >
              {loading ? "Loading..." : "Refresh Data"}
            </button>
          </div>

          <div className="researcher-filters">
            <div className="researcher-filter-field">
              <label htmlFor="participantFilter">
                Participant Code
              </label>

              <input
                id="participantFilter"
                type="text"
                placeholder="e.g., P001"
                value={participantFilter}
                onChange={(event) =>
                  setParticipantFilter(event.target.value)
                }
              />
            </div>

            <div className="researcher-filter-field">
              <label htmlFor="testFilter">Test Type</label>

              <select
                id="testFilter"
                value={testFilter}
                onChange={(event) =>
                  setTestFilter(event.target.value)
                }
              >
                <option value="All">All tests</option>

                {TEST_TYPES.map((type) => (
                  <option key={type} value={type}>
                    {type}
                  </option>
                ))}
              </select>
            </div>

            <div className="researcher-filter-field">
              <label htmlFor="levelFilter">
                N-Back Level
              </label>

              <select
                id="levelFilter"
                value={levelFilter}
                onChange={(event) =>
                  setLevelFilter(event.target.value)
                }
              >
                <option value="All">All levels</option>
                <option value="1">1-Back</option>
                <option value="2">2-Back</option>
                <option value="3">3-Back</option>
              </select>
            </div>

            <div className="researcher-filter-field">
              <label htmlFor="sortBy">Sort By</label>

              <select
                id="sortBy"
                value={sortBy}
                onChange={(event) =>
                  setSortBy(event.target.value)
                }
              >
                <option value="date">Most Recent Date</option>
                <option value="accuracy">Highest Accuracy</option>
                <option value="reaction">
                  Fastest Reaction Time
                </option>
                <option value="duration">
                  Shortest Test Duration
                </option>
              </select>
            </div>

            <button
              type="button"
              className="researcher-clear-button"
              onClick={clearFilters}
            >
              Clear Filters
            </button>
          </div>

          <div className="researcher-result-count">
            {loading
              ? "Loading test results..."
              : `${filteredResults.length} test results displayed`}
          </div>

          {error && (
            <div className="researcher-state-message researcher-error-message">
              <strong>Failed to load data</strong>
              <p>{error}</p>

              <button
                type="button"
                className="researcher-detail-button"
                onClick={() => fetchResults()}
              >
                Refresh Data
              </button>
            </div>
          )}

          {!error && loading && (
            <div className="researcher-state-message">
              Loading test results from API...
            </div>
          )}

          {!loading && !error && (
            <div className="researcher-table-wrapper">
              <table className="researcher-table">
                <thead>
                  <tr>
                    <th>Participant</th>
                    <th>Test</th>
                    <th>Level</th>
                    <th>Accuracy</th>
                    <th>Avg. Reaction</th>
                    <th>Test Duration</th>
                    <th>Date</th>
                    <th>Actions</th>
                  </tr>
                </thead>

                <tbody>
                  {filteredResults.map((result) => (
                    <tr key={result.sessionId}>
                      <td>
                        <strong>{result.id}</strong>
                      </td>

                      <td>{result.test}</td>

                      <td>
                        <span className="researcher-level">
                          {result.level}-Back
                        </span>
                      </td>

                      <td>
                        <span className="researcher-accuracy">
                          {result.accuracy === null
                            ? "—"
                            : `${formatNumber(result.accuracy)}%`}
                        </span>
                      </td>

                      <td>
                        {result.reaction === null
                          ? "—"
                          : `${Math.round(result.reaction)} ms`}
                      </td>

                      <td>
                        {formatDuration(result.duration)}
                      </td>

                      <td>{formatDate(result.date)}</td>

                      <td>
                        <button
                          type="button"
                          className="researcher-detail-button"
                          onClick={() =>
                            setSelectedResult(result)
                          }
                        >
                          Details
                        </button>
                      </td>
                    </tr>
                  ))}

                  {filteredResults.length === 0 && (
                    <tr>
                      <td
                        colSpan="8"
                        className="researcher-empty"
                      >
                        {results.length === 0
                          ? "No completed test sessions found."
                          : "No results found matching the selected filters."}
                      </td>
                    </tr>
                  )}
                </tbody>
              </table>
            </div>
          )}
        </section>
      </main>

      {selectedResult && (
        <div
          className="researcher-modal-backdrop"
          onMouseDown={(event) => {
            if (event.target === event.currentTarget) {
              setSelectedResult(null);
            }
          }}
        >
          <section
            className="researcher-modal"
            role="dialog"
            aria-modal="true"
            aria-labelledby="researcher-modal-title"
          >
            <div className="researcher-modal-header">
              <div>
                <span className="researcher-badge">
                  TEST DETAILS
                </span>

                <h2 id="researcher-modal-title">
                  {selectedResult.id}
                </h2>
              </div>

              <button
                type="button"
                className="researcher-modal-close"
                onClick={() => setSelectedResult(null)}
                aria-label="Close detail window"
              >
                ×
              </button>
            </div>

            <div className="researcher-detail-grid">
              <div>
                <span>Session ID</span>
                <strong>{selectedResult.sessionId}</strong>
              </div>

              <div>
                <span>Test Type</span>
                <strong>{selectedResult.test}</strong>
              </div>

              <div>
                <span>Level</span>
                <strong>{selectedResult.level}-Back</strong>
              </div>

              <div>
                <span>Accuracy</span>
                <strong>
                  {selectedResult.accuracy === null
                    ? "—"
                    : `${formatNumber(selectedResult.accuracy)}%`}
                </strong>
              </div>

              <div>
                <span>Avg. Reaction Time</span>
                <strong>
                  {selectedResult.reaction === null
                    ? "—"
                    : `${Math.round(selectedResult.reaction)} ms`}
                </strong>
              </div>

              <div>
                <span>Total Test Duration</span>
                <strong>
                  {formatDuration(selectedResult.duration)}
                </strong>
              </div>

              <div>
                <span>Total Trials</span>
                <strong>{selectedResult.trials}</strong>
              </div>

              <div>
                <span>Correct / Incorrect</span>
                <strong>
                  {selectedResult.correct} / {selectedResult.incorrect}
                </strong>
              </div>

              <div>
                <span>Test Date</span>
                <strong>{formatDate(selectedResult.date)}</strong>
              </div>

              <div>
                <span>Completion Date</span>
                <strong>
                  {formatDate(selectedResult.completedAt)}
                </strong>
              </div>
            </div>

            <p className="researcher-detail-note">
              The information shown is taken from a completed
              test session. An anonymous code is displayed
              instead of the participant ID.
            </p>

            <button
              type="button"
              className="researcher-modal-done"
              onClick={() => setSelectedResult(null)}
            >
              Close
            </button>
          </section>
        </div>
      )}
    </div>
  );
}

export default ResearcherPanel;