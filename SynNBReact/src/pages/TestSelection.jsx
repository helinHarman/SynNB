
import { useNavigate, useLocation } from "react-router-dom";

function TestSelection() {
  const navigate = useNavigate();
  const location = useLocation();

  const participantId =
    location.state?.participantId || "anonymous";

  const selectTest = (testType) => {
    navigate("/level", {
      state: {
        participantId,
        testType,
      },
    });
  };

  // Kullanıcı giriş durumuna göre geri yönlendir
  const handleBack = () => {
    const savedUser = localStorage.getItem("synnbUser");

    if (savedUser) {
      try {
        const user = JSON.parse(savedUser);

        if (user && (user.id || user.Id)) {
          navigate("/");
          return;
        }
      } catch {
        localStorage.removeItem("synnbUser");
      }
    }

    navigate("/participant");
  };

  return (
    <div className="selection-page">
      <div className="selection-container">

        {/* Header */}
        <div className="selection-header">
          <div className="selection-logo">
            S
          </div>

          <div className="selection-badge">
            STEP 01 / 02
          </div>

          <h1>
            Select Your Test
          </h1>

          <p>
            Continue by selecting one of the working memory tasks.
          </p>
        </div>

        {/* Test Cards */}
        <div className="selection-cards">

          {/* Standard */}
          <button
            className="selection-card"
            onClick={() => selectTest("standard")}
          >
            <div className="selection-card-top">
              <div className="selection-number standard-number">
                01
              </div>

              <div className="selection-arrow">
                →
              </div>
            </div>

            <h2>
              Standard
            </h2>

            <p>
              Traditional N-Back task structure.
              Track the stimuli and determine whether
              they match the previous position.
            </p>

            <div className="selection-tag">
              Basic N-Back
            </div>
          </button>

          {/* Spatial */}
          <button
            className="selection-card"
            onClick={() => selectTest("spatial")}
          >
            <div className="selection-card-top">
              <div className="selection-number spatial-number">
                02
              </div>

              <div className="selection-arrow">
                →
              </div>
            </div>

            <h2>
              Spatial
            </h2>

            <p>
              Complete the N-Back task by tracking the positions on a 3×3 spatial grid.
            </p>

            <div className="selection-tag">
              Spatial N-Back
            </div>
          </button>

          {/* Spatial Gamified */}
          <button
            className="selection-card featured-selection"
            onClick={() => selectTest("spatial_gamified")}
          >
            <div className="featured-selection-label">
              FEATURED
            </div>

            <div className="selection-card-top">
              <div className="selection-number gamified-number">
                03
              </div>

              <div className="selection-arrow">
                →
              </div>
            </div>

            <h2>
              Spatial Gamified
            </h2>

            <p>
              Experience the spatial N-Back task, complete with scoring,
              levels, and gamified feedback mechanics.
            </p>

            <div className="selection-tag">
              Spatial + Gamification
            </div>
          </button>

          {/* Gamified */}
          <button
            className="selection-card"
            onClick={() => selectTest("gamified")}
          >
            <div className="selection-card-top">
              <div className="selection-number game-number">
                04
              </div>

              <div className="selection-arrow">
                →
              </div>
            </div>

            <h2>
              Gamified
            </h2>

            <p>
              Complete the N-Back task with scoring, progress tracking,
              and gamified feedback.
            </p>

            <div className="selection-tag">
              Gamified N-Back
            </div>
          </button>

        </div>

        {/* Bottom information */}
        <div className="selection-footer">
          <div className="selection-info-icon">
            i
          </div>

          <p>
            Each test offers a different task structure.
            Once you have made your selection, you can
            determine your N-Back level.
          </p>
        </div>

        {/* Back Button */}
        <button
          className="selection-back"
          onClick={handleBack}
        >
          ← Go Back
        </button>

      </div>
    </div>
  );
}

export default TestSelection;
