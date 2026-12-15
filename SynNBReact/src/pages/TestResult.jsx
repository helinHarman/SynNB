
import { useNavigate, useLocation } from "react-router-dom";

function TestResult() {
  const location = useLocation();
  const navigate = useNavigate();

  const {
    testType,
    nBackLevel,
    score,
    totalTrials,
    correctCount,
    wrongCount,
    totalDurationMs,
    averageResponseTimeMs
  } = location.state || {};

  // Milisaniyeyi dakika ve saniyeye dönüştür.
  const formatDuration = (milliseconds) => {
    if (
      milliseconds == null ||
      !Number.isFinite(Number(milliseconds))
    ) {
      return "Not available";
    }

    const totalSeconds = Math.floor(milliseconds / 1000);
    const minutes = Math.floor(totalSeconds / 60);
    const seconds = totalSeconds % 60;

    return `${minutes} min ${seconds} sec`;
  };

  return (
    <div className="result-page">
      <div className="result-card">

        <div className="result-icon">✓</div>

        <span className="result-badge">
          TEST COMPLETE
        </span>

        <h1>You Have Completed the Test</h1>

        <p>
          {testType} · {nBackLevel}-Back
        </p>

        <div className="result-score">
          <span>Score</span>
          <strong>{score ?? 0}</strong>
        </div>

        <div className="result-stats">
          <div className="result-stat correct">
            <span>Correct</span>
            <strong>{correctCount ?? 0}</strong>
          </div>

          <div className="result-stat wrong">
            <span>Wrong</span>
            <strong>{wrongCount ?? 0}</strong>
          </div>
        </div>

        <div className="result-info">
          <span>Total Trials</span>
          <strong>{totalTrials ?? 20}</strong>
        </div>

        <div className="result-info">
          <span>Test Duration</span>
          <strong>
            {formatDuration(totalDurationMs)}
          </strong>
        </div>

        <div className="result-info">
          <span>Average Response Time</span>
          <strong>
            {averageResponseTimeMs != null
              ? `${(averageResponseTimeMs / 1000).toFixed(2)} sec`
              : "Not available"}
          </strong>
        </div>

        <button
          className="result-home-button"
          onClick={() => navigate("/")}
        >
          Return to Home Page
        </button>

      </div>
    </div>
  );
}

export default TestResult;
