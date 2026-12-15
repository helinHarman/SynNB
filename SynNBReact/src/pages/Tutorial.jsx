
import { useState } from "react";
import { useLocation, useNavigate } from "react-router-dom";

import StandardTest from "./tests/StandartTest.jsx";
import SpatialTest from "./tests/SpatialTest.jsx";
import GamifiedTest from "./tests/GamifiedTest.jsx";
import SpatialGamified from "./tests/SpatialGamifiedTest.jsx";

import "./Tutorial.css";

const EXAMPLES = {
  1: ["A", "B", "A", "C", "C"],
  2: ["A", "B", "C", "A", "C", "D"],
  3: ["A", "B", "C", "D", "A", "B", "D"],
};

const SPATIAL_EXAMPLES = {
  1: [0, 4, 0, 2, 2],
  2: [0, 4, 8, 0, 8, 3],
  3: [0, 1, 2, 3, 0, 1, 3],
};

function getPositionLabel(position) {
  const row = Math.floor(position / 3) + 1;
  const column = (position % 3) + 1;
  return `${row}. satır, ${column}. sütun`;
}

function SpatialMiniGrid({ position }) {
  return (
    <div
      style={{
        display: "grid",
        gridTemplateColumns: "repeat(3, 34px)",
        gap: "4px",
        justifyContent: "center",
        margin: "12px auto",
      }}
    >
      {Array.from({ length: 9 }, (_, index) => (
        <div
          key={index}
          style={{
            width: "34px",
            height: "34px",
            borderRadius: "7px",
            background:
              index === position ? "#7c3aed" : "#e2d3fb",
            border:
              index === position
                ? "2px solid #6d28d9"
                : "1px solid #d8c4f5",
            boxSizing: "border-box",
          }}
        />
      ))}
    </div>
  );
}

function Tutorial() {
  const location = useLocation();
  const navigate = useNavigate();

  const testType = location.state?.testType || "standard";

  const isGamified = testType === "gamified";
  const isSpatial = testType === "spatial";
  const isSpatialGamified =
    testType === "spatial_gamified" ||
    testType === "spatial-gamified" ||
    testType === "spatialGamified";

  const isSpatialMode = isSpatial || isSpatialGamified;

  const nBackLevel = Math.min(
    3,
    Math.max(1, Number(location.state?.nBackLevel) || 1)
  );

  const participantId =
    location.state?.participantId || "anonymous";

  const sequence = isSpatialMode
    ? SPATIAL_EXAMPLES[nBackLevel]
    : EXAMPLES[nBackLevel];

  const [phase, setPhase] = useState("intro");
  const [previewIndex, setPreviewIndex] = useState(0);
  const [questionIndex, setQuestionIndex] = useState(0);
  const [answer, setAnswer] = useState(null);
  const [correctCount, setCorrectCount] = useState(0);

  const currentIndex = nBackLevel + questionIndex;

  const currentStimulus = sequence[currentIndex];
  const previousStimulus =
    sequence[currentIndex - nBackLevel];

  const isTarget = currentStimulus === previousStimulus;

  const isCorrect =
    answer !== null && (answer === "match") === isTarget;

  const renderStimulus = (stimulus, key = 0) => {
    if (isSpatialGamified) {
      return (
        <SpatialGamified
          stimulus={stimulus}
          trialKey={key}
        />
      );
    }

    if (isGamified) {
      return (
        <GamifiedTest
          stimulus={stimulus}
          trialKey={key}
        />
      );
    }

    if (isSpatial) {
      return <SpatialTest stimulus={stimulus} />;
    }

    return <StandardTest stimulus={stimulus} />;
  };

  const startPractice = () => {
    setPhase("practice");
    setQuestionIndex(0);
    setAnswer(null);
  };

  const handleAnswer = (selectedAnswer) => {
    if (answer !== null) return;

    setAnswer(selectedAnswer);

    if ((selectedAnswer === "match") === isTarget) {
      setCorrectCount((count) => count + 1);
    }
  };

  const nextQuestion = () => {
    if (questionIndex < 3) {
      setQuestionIndex((index) => index + 1);
      setAnswer(null);
    } else {
      setPhase("complete");
    }
  };

  const startTest = () => {
    navigate("/test", {
      state: {
        ...location.state,
        testType,
        nBackLevel,
        participantId,
      },
    });
  };

  const modeName = isSpatialGamified
    ? "Spatial Gamified"
    : isGamified
    ? "Gamified"
    : isSpatial
    ? "Spatial"
    : "Standard";

  const stimulusName = isSpatialMode
    ? "konum"
    : isGamified
    ? "araba ve harf"
    : "harf";

  const introDescription = isSpatialGamified
    ? "Track the position the car enters within the 3×3 parking area. Compare each new position with the position from N steps prior."
    : isGamified
    ? "Observe the letters and their colors on the cars that appear on the screen. Compare each new stimulus with the letter that appeared N steps earlier."
    : isSpatial
    ? "In this section, you will learn to track positions that appear on a 3×3 grid and compare them with the position from N steps back."
    : "In this section, you will learn how to follow the letters and compare them with the letter that appeared N steps earlier.";

  return (
    <div className="tutorial-page">
      <header className="tutorial-navbar">
        <div className="tutorial-brand">
          <div className="tutorial-brand-icon">S</div>
          <span>SynNB</span>
        </div>

        <span className="tutorial-mode">
          {modeName.toUpperCase()} N-BACK
        </span>

        <div className="tutorial-navbar-right">
          <span className="tutorial-level">
            {nBackLevel}-Back
          </span>

          <button
            className="tutorial-skip-button"
            onClick={startTest}
          >
            Skip Tutorial →
          </button>
        </div>
      </header>

      <main className="tutorial-main">
        <div className="tutorial-heading">
          <span className="tutorial-eyebrow">
            PRE-TEST PREPARATION
          </span>

          <h1>{modeName} N-Back Tutorial</h1>

          <p>{introDescription}</p>
        </div>

        <div className="tutorial-progress">
          <div
            className={`tutorial-progress-step ${
              phase === "intro" || phase === "preview"
                ? "active"
                : "done"
            }`}
          >
            1. Learn
          </div>

          <div
            className={`tutorial-progress-step ${
              phase === "practice" ? "active" : ""
            }`}
          >
            2. Exercise
          </div>

          <div
            className={`tutorial-progress-step ${
              phase === "complete" ? "active" : ""
            }`}
          >
            3. Complete
          </div>
        </div>

        {/* INTRO */}
        {phase === "intro" && (
          <section className="tutorial-card">
            <div className="tutorial-section-label">
              HOW TO PLAY?
            </div>

            <h2>
              {isSpatialGamified
                ? "Your task is to keep in mind the location where the car is parked."
                : isGamified
                ? "Your task is to follow the letters on the cars."
                : isSpatial
                ? "Your task is to keep the positions on the screen in your memory."
                : "Your task is to keep the letters in your memory."}
            </h2>

            <div className="tutorial-rule">
              <div className="tutorial-rule-number">01</div>

              <div>
                <strong>
                  {isSpatialGamified
                    ? "Examine where the car is parked."
                    : isGamified
                    ? "Examine the cars carefully."
                    : isSpatial
                    ? "Examine the locations carefully."
                    : "Examine the letters carefully."}
                </strong>

                <p>
                  {isSpatialGamified
                    ? "The car will enter a different parking spot within the 3×3 parking area each time."
                    : isGamified
                    ? "Cars in different colors, with letters on them, will appear on the screen."
                    : isSpatial
                    ? "On a 3×3 grid, one cell will be highlighted at a time."
                    : "Different letters will be shown on the screen, one after another."}
                </p>
              </div>
            </div>

            <div className="tutorial-rule">
              <div className="tutorial-rule-number">02</div>

              <div>
                <strong>{nBackLevel} take a step back</strong>

                <p>
                  {isSpatialMode
                    ? `Compare the car's current parking position with its position ${nBackLevel} steps ago.`
                    : `Compare the new letter with the letter shown ${nBackLevel} steps ago.`}
                </p>
              </div>
            </div>

            <div className="tutorial-rule">
              <div className="tutorial-rule-number">03</div>

              <div>
                <strong>Select your answer</strong>

                <p>
                  {isSpatialMode
                    ? "If the parking spot is the same, press MATCH; if it is different, press NO MATCH."
                    : "If the letters are the same, press MATCH; if they are different, press NO MATCH."}
                </p>
              </div>
            </div>

            <div className="tutorial-example">
              <div>
                <span>EXAMPLE</span>

                <strong>
                  {isSpatialGamified
                    ? "1-Back of reverse parking spaces"
                    : isSpatial
                    ? "1-Back location comparison"
                    : isGamified
                    ? "1-Back comparison of cars and letters"
                    : "1-Back character comparison"}
                </strong>
              </div>

                    {isSpatialGamified ? (
                <div className="tutorial-gamified-example">
                    {renderStimulus(0, 0)}
                </div>
                ) : isSpatial ? (
                <div
                    style={{
                    display: "flex",
                    justifyContent: "center",
                    alignItems: "center",
                    gap: "35px",
                    flexWrap: "wrap",
                    margin: "12px 0",
                    }}
                >
                    <div style={{ textAlign: "center" }}>
                    <span>Previous</span>
                    <SpatialMiniGrid position={0} />
                    </div>

                    <div style={{ textAlign: "center" }}>
                    <span>Current</span>
                    <SpatialMiniGrid position={0} />
                    </div>
                </div>
              ) : isGamified ? (
                <div className="tutorial-gamified-example">
                  {renderStimulus("A", 0)}
                </div>
              ) : (
                <div className="tutorial-example-letters">
                  <span>A</span>
                  <span>B</span>
                  <span className="highlight">B</span>
                </div>
              )}

              <p>
                {isSpatialGamified
                  ? "Since the car enters the same parking space during both stimuli, the answer should be MATCH."
                  : isSpatial
                  ? "Since both stimuli appear in the same cell (top left), the answer should be MATCH."
                  : isGamified
                  ? "When the same letter is shown again, the answer should be MATCH. The color of the car also changes along with the letter."
                  : "Since the final letter B is the same as the preceding letter B, the answer should be MATCH."}
              </p>
            </div>

            <button
              className="tutorial-primary-button"
              onClick={() => setPhase("preview")}
            >
              See Examples <span>→</span>
            </button>
          </section>
        )}

        {/* PREVIEW */}
        {phase === "preview" && (
          <section className="tutorial-card">
            <div className="tutorial-section-label">
              PREPARE YOUR MEMORY
            </div>

            <h2>
              {isSpatialMode
                ? `Track the first ${nBackLevel} park positions.`
                : `Follow the first ${nBackLevel} character.`}
            </h2>

            <p className="tutorial-description">
              These are the initial stimuli needed for making comparisons. You do not need to provide a response at this stage.
            </p>

            <div className="tutorial-stimulus">
              <div className="tutorial-stimulus-counter">
                INITIAL STIMULUS {previewIndex + 1} / {nBackLevel}
              </div>

              {renderStimulus(
                sequence[previewIndex],
                previewIndex
              )}
            </div>

            <div className="tutorial-preview-dots">
              {Array.from({ length: nBackLevel }, (_, index) => (
                <span
                  key={index}
                  className={index <= previewIndex ? "active" : ""}
                />
              ))}
            </div>

            <button
              className="tutorial-primary-button"
              onClick={() => {
                if (previewIndex < nBackLevel - 1) {
                  setPreviewIndex((index) => index + 1);
                } else {
                  startPractice();
                }
              }}
            >
              {previewIndex < nBackLevel - 1
                ? "Next Stimulus →"
                : "Start Practicing →"}
            </button>
          </section>
        )}

        {/* PRACTICE */}
        {phase === "practice" && (
          <section className="tutorial-card">
            <div className="tutorial-section-label">
              INTERACTIVE EXERCISE
            </div>

            <div className="tutorial-question-header">
              <h2>
                {isSpatialGamified
                  ? "Did the car pull into the same parking spot?"
                  : isSpatial
                  ? "Does this location match?"
                  : isGamified
                  ? "Does this car match?"
                  : "Does this letter match?"}
              </h2>

              <span>Example {questionIndex + 1} / 4</span>
            </div>

            <p className="tutorial-description">
              {isSpatialMode
                ? `Compare the current parking position with the position from ${nBackLevel} steps ago.`
                : `Compare the current letter with the letter from ${nBackLevel} steps back.`}
            </p>

            <div className="tutorial-stimulus">
              <div className="tutorial-stimulus-counter">
                CURRENT STIMULUS
              </div>

              {renderStimulus(currentStimulus, questionIndex)}
            </div>

            <div className="tutorial-comparison">
              <span>
                {nBackLevel} previous step {stimulusName}
              </span>

              <strong>
                {isSpatialMode
                  ? getPositionLabel(previousStimulus)
                  : previousStimulus}
              </strong>
            </div>

            {answer === null ? (
              <div className="tutorial-answer-buttons">
                <button
                  className="tutorial-answer-button match"
                  onClick={() => handleAnswer("match")}
                >
                  MATCH
                </button>

                <button
                  className="tutorial-answer-button no-match"
                  onClick={() => handleAnswer("no-match")}
                >
                  NO MATCH
                </button>
              </div>
            ) : (
              <div
                className={`tutorial-feedback ${
                  isCorrect ? "correct" : "incorrect"
                }`}
              >
                <strong>
                  {isCorrect ? "Correct Answer!" : "Wrong answer."}
                </strong>

                <p>
                  {isSpatialMode
                    ? isTarget
                      ? `The car parked in the same position as it did ${nBackLevel} step(s) ago (${getPositionLabel(currentStimulus)}). The correct answer is MATCH.`
                      : `Previous position ${getPositionLabel(previousStimulus)}, current position ${getPositionLabel(currentStimulus)}. Correct answer: NO MATCH.`
                    : isTarget
                    ? `This letter is the same as the letter ${nBackLevel} steps back: ${currentStimulus}. The correct answer is MATCH.`
                    : `This letter is different from the letter ${nBackLevel} step(s) back (${previousStimulus}). The correct answer is NO MATCH.`}
                </p>

                <button
                  className="tutorial-primary-button"
                  onClick={nextQuestion}
                >
                  {questionIndex < 3
                    ? "Next Example →"
                    : "Finish the exercise →"}
                </button>
              </div>
            )}
          </section>
        )}

        {/* COMPLETE */}
        {phase === "complete" && (
          <section className="tutorial-card tutorial-complete">
            <div className="tutorial-complete-icon">✓</div>

            <div className="tutorial-section-label">
              TUTORIAL COMPLETED
            </div>

            <h2>You are now ready for the test.</h2>

            <p>
              In the exercises, you gave {correctCount} / 4 correct answers. In the actual test...{" "}
              {isSpatialMode
                ? "the locations where the car is parked"
                : isGamified
                ? "the letters on the car"
                : isSpatial
                ? "locations"
                : "letters"}{" "}
              You will follow.
            </p>

            <div className="tutorial-final-reminder">
              <strong>Don't Forget</strong>

              <span>
                If it is the same as the one {nBackLevel} step(s) back — {isSpatialMode ? "by position" : "by letter"} — then it is a MATCH;
if it is different, it is a NO MATCH.
              </span>
            </div>

            <button
              className="tutorial-primary-button"
              onClick={startTest}
            >
              Start the Real Test <span>→</span>
            </button>
          </section>
        )}
      </main>
    </div>
  );
}

export default Tutorial;
