import { useNavigate } from "react-router-dom";
import { useState } from "react";

function Home() {
  const navigate = useNavigate()
  const [loggedInUser, setLoggedInUser] = useState(() => {
    const savedUser = localStorage.getItem("synnbUser")

    return savedUser ? JSON.parse(savedUser) : null
  })

  const [showTutorial, setShowTutorial] = useState(false)
  const [tutorialStep, setTutorialStep] = useState(0)
  const [tutorialAnswer, setTutorialAnswer] = useState(null)

  const tutorialSequence = ["A", "B", "B", "C", "C", "D", "E", "E", "F", "G"]

  const handleTutorialAnswer = (answer) => {
    if (tutorialStep === 0) return

  const current = tutorialSequence[tutorialStep]
  const previous = tutorialSequence[tutorialStep - 1]

  const correct =
    (answer === "match" && current === previous) ||
    (answer === "no-match" && current !== previous)

  setTutorialAnswer(correct ? "correct" : "wrong")

  setTimeout(() => {
    if (tutorialStep < tutorialSequence.length - 1) {
      setTutorialStep(tutorialStep + 1)
      setTutorialAnswer(null)
    } else {
      setShowTutorial(false)
      setTutorialStep(0)
      setTutorialAnswer(null)
    }
  }, 900)
}

const startTutorial = () => {
  setTutorialStep(0)
  setTutorialAnswer(null)
  setShowTutorial(true)
}

  return (
    <div className="home-page">

      {/* Navbar */}
      <nav className="navbar">
        <div className="nav-inner">

          <div className="brand">
            <div className="brand-icon">S</div>
            <span>SynNB</span>
          </div>

          <div className="nav-links">
  <a href="#home">Home Page</a>
  <a href="#tests">Tests</a>
  <a href="#how-it-works">How It Works?</a>

  <button
    className="nav-tutorial-button"
    onClick={startTutorial}
  >
    Tutorial
  </button>
  <button
  className="nav-research-button"
  onClick={() => navigate("/researcher")}
>
  Researcher Panel
</button>


</div>

          <div className="nav-actions">

  {loggedInUser ? (
    <button
      className="nav-user-button"
      onClick={() => navigate("/profile")}
    >
      <span className="nav-user-avatar">
        {loggedInUser.name.charAt(0)}
      </span>

      <span>
        {loggedInUser.name.split(" ")[0]}
      </span>
    </button>
  ) : (
    <button
      className="nav-login-button"
      onClick={() => navigate("/login")}
    >
      Sign In
    </button>
  )}

  <button
    className="nav-button"
    onClick={() =>
      loggedInUser
        ? navigate("/test-selection", {
            state: {
              participantId: loggedInUser.username
            }
          })
        : navigate("/participant")
    }
  >
    Start Test
  </button>

</div>

        </div>
      </nav>


      {/* Hero */}
      <main>

        <section className="hero" id="home">

          <div className="hero-content">

            <div className="hero-badge">
              WORKING MEMORY PLATFORM
            </div>

            <h1>
              Working Memory
              <span> Better Diagnosis</span>
            </h1>

            <p>
              SynNB is an interactive cognitive testing platform designed to 
              assess working memory performance through various N-Back tasks.
            </p>

            <div className="hero-buttons">

              <button
  className="primary-button"
  onClick={() =>
    loggedInUser
      ? navigate("/test-selection", {
          state: {
            participantId: loggedInUser.username
          }
        })
      : navigate("/participant")
  }
>
  Start Test
</button>

              

            </div>

          </div>


          {/* Hero visual */}
          <div className="hero-visual">

            <div className="brain-card">

              <div className="brain-icon">
                S
              </div>

              <div className="brain-title">
                SynNB
              </div>

              <div className="brain-subtitle">
                Working Memory Platform
              </div>

              <div className="mini-grid">

                <div></div>
                <div></div>
                <div></div>

                <div></div>
                <div className="active"></div>
                <div></div>

                <div></div>
                <div></div>
                <div></div>

              </div>

            </div>

          </div>

        </section>


        {/* Test Types */}
        <section className="tests-section" id="tests">

          <div className="section-heading">

            <span>TEST MODELS</span>

            <h2>
              Discover Different N-Back Experiences
            </h2>

            <p>
              SynNB combines standard and gamified approaches
              with various task structures.
            </p>

          </div>


          <div className="test-cards">

            {/* Standard */}
            <div className="test-card">

              <div className="test-card-icon standard-icon">
                01
              </div>

              <h3>Standard</h3>

              <p>
                A basic test that assesses working memory performance through the traditional N-Back structure.
              </p>

              <div className="test-tag">
                Standard N-Back
              </div>

            </div>


            {/* Spatial */}
            <div className="test-card">

              <div className="test-card-icon spatial-icon">
                02
              </div>

              <h3>Spatial</h3>

              <p>
                A spatial N-Back task that focuses on the locations of stimuli.
              </p>

              <div className="test-tag">
                Spatial N-Back
              </div>

            </div>


            {/* Spatial Gamified */}
            <div className="test-card featured-card">

              <div className="featured-label">
                FEATURED
              </div>

              <div className="test-card-icon gamified-icon">
                03
              </div>

              <h3>Spatial Gamified</h3>

              <p>
                It combines the spatial N-Back task with scoring, 
                leveling, and feedback mechanics.
              </p>

              <div className="test-tag">
                Spatial + Gamification
              </div>

            </div>


            {/* Gamified */}
            <div className="test-card">

              <div className="test-card-icon game-icon">
                04
              </div>

              <h3>Gamified</h3>

              <p>
                It presents the N-Back task with a gamified progression and
                scoring system.
              </p>

              <div className="test-tag">
                Gamified N-Back
              </div>

            </div>

          </div>

        </section>


        {/* How it works */}
        <section
          className="how-section"
          id="how-it-works"
        >

          <div className="section-heading">

            <span>HOW IT WORKS?</span>

            <h2>
              The test process is quite simple.
            </h2>

            <p>
              Choose a test type, set your N-Back level, and start the test.
            </p>

          </div>


          <div className="steps">

            <div className="step">

              <div className="step-number">
                01
              </div>

              <h3>Participant Information</h3>

              <p>
                Before starting the test, you will enter basic participant information.
              </p>

            </div>


            <div className="step">

              <div className="step-number">
                02
              </div>

              <h3>Choose Your Test</h3>

              <p>
                Select one of the following tests: Standard, Spatial, Gamified, or Spatial Gamified.
              </p>

            </div>


            <div className="step">

              <div className="step-number">
                03
              </div>

              <h3>Set Your N-Back Level</h3>

              <p>
                Choose one of the following levels: 1-Back, 2-Back, or 3-Back
                to start the test.
              </p>

            </div>

          </div>


          <div className="final-cta">

            <h2>
              Start with SynNB
            </h2>

            <p>
              You can start the working memory test experience right away.
            </p>

            <button
  className="primary-button"
  onClick={() =>
    loggedInUser
      ? navigate("/test-selection", {
          state: {
            participantId: loggedInUser.username
          }
        })
      : navigate("/participant")
  }
>
  Start Test
</button>

          </div>

        </section>

      </main>


      {/* Tutorial Modal */}

      {showTutorial && (
        <div className="tutorial-overlay">

          <div className="tutorial-modal">

            {/* Close Button */}

            <button
              className="tutorial-close"
              onClick={() => setShowTutorial(false)}
            >
              ×
            </button>


            {/* Header */}

            <div className="tutorial-modal-header">

              <div>

                <span className="tutorial-label">
                  SHORT TUTORIAL
                </span>

                <h2>
                  How Does the N-Back Work?
                </h2>

                <p>
                  Remember the previous stimulus and compare it with the new stimulus.
                </p>

              </div>

              <div className="tutorial-progress-count">
                {tutorialStep + 1} / {tutorialSequence.length}
              </div>

            </div>


            {/* Progress Bar */}

            <div className="tutorial-progress-bar">

              <div
                style={{
                  width: `${((tutorialStep + 1) / tutorialSequence.length) * 100}%`
                }}
              />

            </div>


            {/* Game Area */}

            <div className="tutorial-game-area">

              <div className="tutorial-instruction">

                {tutorialStep === 0
                  ? "Remember the first letter."
                  : "Compare it with the previous letter."}

              </div>


              <div
                className={`tutorial-stimulus ${
                  tutorialAnswer === "correct"
                    ? "correct"
                    : tutorialAnswer === "wrong"
                    ? "wrong"
                    : ""
                }`}
              >
                {tutorialSequence[tutorialStep]}
              </div>

            </div>


            {/* Feedback */}

            <div className="tutorial-feedback">

              {tutorialStep === 0 && (
                <>
                  <strong>
                    First Stimulus
                  </strong>

                  <span>
                    Remember the displayed letter.
                    We will compare it with the next letter.
                  </span>

                  <button
                    className="tutorial-continue-button"
                    onClick={() => setTutorialStep(1)}
                  >
                    Continue →
                  </button>
                </>
              )}


              {tutorialStep > 0 && tutorialAnswer === null && (
                <>
                  <strong>
                    Is this letter the same as the previous one?
                  </strong>

                  <span>
                    If it is same <b>Match</b>,
                    if it is not same <b>No Match</b> seç.
                  </span>
                </>
              )}


              {tutorialAnswer === "correct" && (
                <div className="tutorial-result correct-result">
                  ✓ Correct answer
                </div>
              )}


              {tutorialAnswer === "wrong" && (
                <div className="tutorial-result wrong-result">
                  ✕ Wrong answer
                </div>
              )}

            </div>


            {/* Answer Buttons */}

            {tutorialStep > 0 && (
              <div className="tutorial-answer-buttons">

                <button
                  className="tutorial-match-button"
                  onClick={() => handleTutorialAnswer("match")}
                  disabled={tutorialAnswer !== null}
                >
                  ✓ Match
                </button>

                <button
                  className="tutorial-no-match-button"
                  onClick={() => handleTutorialAnswer("no-match")}
                  disabled={tutorialAnswer !== null}
                >
                  ✕ No Match
                </button>

              </div>
            )}


            {/* Tutorial Rules */}

            <div className="tutorial-rule">

              <div>
                <span>1</span>
                <p>
                  See the stimulus
                </p>
              </div>

              <div>
                <span>2</span>
                <p>
                  Remember the previous one
                </p>
              </div>

              <div>
                <span>3</span>
                <p>
                  Compare
                </p>
              </div>

            </div>

          </div>

        </div>
      )}


      {/* Footer */}

      <footer className="footer">

        <div className="footer-inner">

          <div>

            <div className="footer-brand">
              SynNB
            </div>

            <p>
              Working Memory Platform
            </p>

          </div>

          <div className="footer-links">

            <a href="#home">
              Home
            </a>

            <a href="#tests">
              Tests
            </a>

            <a href="#how-it-works">
              How It Works
            </a>

          </div>

        </div>


        <div className="footer-bottom">
          © 2026 SynNB. Graduation Project.
        </div>

      </footer>

    </div>
  )

}
export default Home