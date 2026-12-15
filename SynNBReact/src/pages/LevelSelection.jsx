import { useNavigate } from "react-router-dom";
import { useState } from "react";
import { useLocation } from "react-router-dom";
import { getOrCreateParticipant, createTestSession } from "../services/api.js";

function LevelSelection() {
  const navigate = useNavigate()
  const location = useLocation()

  const testType = location.state?.testType
  const participantId = location.state?.participantId || "anonymous"

  const [loading, setLoading] = useState(false)
  const [error, setError] = useState("")

  const selectLevel = async (level) => {
  if (loading) return;

  setLoading(true);
  setError("");

  try {
    const savedUser = localStorage.getItem("synnbUser");
    const user = savedUser ? JSON.parse(savedUser) : null;

    const userId = user?.id ?? user?.Id;
    const isLoggedIn = Number.isInteger(Number(userId)) &&
      Number(userId) > 0;

    const participantKey = isLoggedIn
      ? String(userId)
      : "anonymous";

    const fullName =
      user?.fullName ??
      user?.FullName ??
      user?.name ??
      "";

    const apiParticipantId = await getOrCreateParticipant(
      participantKey,
      fullName
    );

    const session = await createTestSession(
      apiParticipantId,
      testType,
      level
    );

    navigate("/tutorial", {
      state: {
        participantId: participantKey,
        apiParticipantId,
        testSessionId: session.id,
        testType,
        nBackLevel: level,
      },
    });
  } catch (err) {
    setError(
      err.message ||
      "Test could not be started. Check the API connection."
    );
  } finally {
    setLoading(false);
  }
};

  const getTestName = () => {
    if (testType === "standard") return "Standard"
    if (testType === "spatial") return "Spatial"
    if (testType === "spatial_gamified") return "Spatial Gamified"
    if (testType === "gamified") return "Gamified"

    return "N-Back"
  }

  return (
    <div className="level-page">
      <div className="level-container">
        <div className="level-header">
          <div className="level-logo">S</div>
          <div className="level-badge">STEP 02 / 02</div>

          <h1>Select Your Level</h1>

          <p>
            <strong>{getTestName()}</strong> For the test,
determine the N-Back level.
          </p>
        </div>

        <div className="selected-test">
          <span>Selected test</span>
          <strong>{getTestName()}</strong>
        </div>

        <div className="level-cards">
          <button
            className="level-card level-easy"
            disabled={loading}
            onClick={() => selectLevel(1)}
          >
            <div className="level-number">1</div>

            <div className="level-card-content">
              <div className="level-title-row">
                <h2>1-Back</h2>
                <span>BEGINNING</span>
              </div>

              <p>
                Compare the current stimulus with the previous stimulus.
              </p>
            </div>

            <div className="level-arrow">→</div>
          </button>

          <button
            className="level-card level-medium"
            disabled={loading}
            onClick={() => selectLevel(2)}
          >
            <div className="level-number">2</div>

            <div className="level-card-content">
              <div className="level-title-row">
                <h2>2-Back</h2>
                <span>MIDDLE</span>
              </div>

              <p>
                Compare the current stimulus with the stimulus from two steps back.
              </p>
            </div>

            <div className="level-arrow">→</div>
          </button>

          <button
            className="level-card level-hard"
            disabled={loading}
            onClick={() => selectLevel(3)}
          >
            <div className="level-number">3</div>

            <div className="level-card-content">
              <div className="level-title-row">
                <h2>3-Back</h2>
                <span>FORWARD</span>
              </div>

              <p>
                Compare the current stimulus with the stimulus from three steps back.
              </p>
            </div>

            <div className="level-arrow">→</div>
          </button>
        </div>

        <div className="level-info">
          <div className="level-info-icon">i</div>

          <p>
            As the N-Back level increases, the distance between the stimuli you need to remember also increases.
          </p>
        </div>

        {error && (
          <p role="alert" style={{ color: "red" }}>
            {error}
          </p>
        )}

        {loading && (
          <p>Preparing participant and test session...</p>
        )}

        <button
          className="level-back"
          disabled={loading}
          onClick={() =>
            navigate("/test-selection", {
              state: { participantId }
            })
          }
        >
          ← Return to Test Selection
        </button>
      </div>
    </div>
  )
}
export default LevelSelection