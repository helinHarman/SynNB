import { useNavigate, useLocation } from "react-router-dom";
import { useState, useEffect } from "react";
import createStimulus from "./CreateStimulus.jsx";

import StandardTest from "./tests/StandartTest.jsx";
import SpatialTest from "./tests/SpatialTest.jsx";
import Gamified from "./tests/GamifiedTest.jsx";
import SpatialGamified from "./tests/SpatialGamifiedTest.jsx";

import {
  saveTrialResult,
  completeTestSession,
} from "../services/api.js";

import {
  startTest,
  startQuestion,
  endQuestion,
  endTest,
  resetTest,
  getQuestionResults,
} from "../utils/timeTracker.js";

function Test() {
  const location = useLocation();
  const navigate = useNavigate();

  const testSessionId = location.state?.testSessionId;
  const testType = location.state?.testType;
  const nBackLevel = Number(location.state?.nBackLevel) || 1;
  const participantId = location.state?.participantId || "anonymous";

  const isSpatial =
    testType === "spatial" || testType === "spatial_gamified";

  const isGamified =
    testType === "gamified" || testType === "spatial_gamified";

  const [stimuli] = useState(() =>
    createStimulus(isSpatial, nBackLevel)
  );

  const [score, setScore] = useState(0);
  const [trial, setTrial] = useState(1);
  const [correctCount, setCorrectCount] = useState(0);
  const [wrongCount, setWrongCount] = useState(0);
  const [answered, setAnswered] = useState(null);
  const [saving, setSaving] = useState(false);
  const [saveError, setSaveError] = useState("");
  const [exitSignal, setExitSignal] = useState(0);
  const [trialKey, setTrialKey] = useState(0);

  const isPracticeTrial = trial <= nBackLevel;
  const answeredTrial = trial - nBackLevel;
  const currentStimulus = stimuli[trial - 1];

  const isTarget =
    !isPracticeTrial &&
    currentStimulus === stimuli[trial - 1 - nBackLevel];

  // Bileşen ilk yüklendiğinde test oturumunu ve zamanlayıcıyı başlat
  useEffect(() => {
    resetTest();
    startTest();

    // Eğer pratik denemesi yoksa (veya ilk aşamadaysa) ilk sorunun süresini başlat
    if (trial > nBackLevel) {
      startQuestion(`trial-${trial}`);
    }

    return () => {
      // Bileşen unmount olduğunda test zamanlayıcısını sıfırlayabiliriz
      resetTest();
    };
  }, []);

  const getTestTitle = () => {
    const titles = {
      standard: "Standard N-Back",
      spatial: "Spatial N-Back",
      gamified: "Gamified N-Back",
      spatial_gamified: "Spatial Gamified",
    };

    return titles[testType] || "N-Back Test";
  };

  // Sonraki uyaranı göster ve sıradaki sorunun süresini başlat
  const goToNextTrial = () => {
    const nextTrial = trial + 1;

    setAnswered(null);
    setSaveError("");
    setTrialKey((previous) => previous + 1);
    setTrial(nextTrial);

    // Eğer pratik aşaması bittiyse ve sırada hala soru varsa yeni sorunun kronometresini başlat
    if (nextTrial > nBackLevel && nextTrial <= stimuli.length) {
      try {
        startQuestion(`trial-${nextTrial}`);
      } catch (err) {
        console.error("Error starting question timer:", err);
      }
    }
  };

  // Testi tamamla
  const finishTest = async (
    finalScore,
    finalCorrect,
    finalWrong,
    timingResult
  ) => {
    if (!timingResult) {
      throw new Error("Test timing result is missing.");
    }

    const durationMs = timingResult.totalDurationMs;

    console.log("SAVED TEST DURATION:", durationMs);

    await completeTestSession(testSessionId, durationMs);

    navigate("/test-result", {
      state: {
        participantId,
        testType,
        nBackLevel,
        score: finalScore,
        totalTrials: stimuli.length,
        correctCount: finalCorrect,
        wrongCount: finalWrong,
        totalDurationMs: durationMs,
        totalResponseTimeMs: timingResult.totalResponseTimeMs,
        averageResponseTimeMs: timingResult.averageResponseTimeMs,
        questionResults: timingResult.questions,
      },
    });
  };

  // Cevabı kaydet ve otomatik ilerle
  const saveAnswerAndAdvance = async (
    answer,
    isCorrect,
    updatedScore,
    updatedCorrect,
    updatedWrong,
    responseTimeMs,
    timingResult = null
  ) => {
    try {
      setSaving(true);
      setSaveError("");

      if (!testSessionId) {
        throw new Error("Test session not found. Restart the test.");
      }

      await saveTrialResult({
        testSessionId,
        trialNumber: answeredTrial,
        stimulus: String(currentStimulus),
        isTarget,
        isCorrect,
        response: answer,
        reactionTimeMs: responseTimeMs,
      });

      // Son deneme ise sonuç ekranına geç
      if (trial === stimuli.length) {
        await finishTest(
          updatedScore,
          updatedCorrect,
          updatedWrong,
          timingResult
        );
        return;
      }

      // Kayıt başarılıysa sonraki soruya geç
      goToNextTrial();
    } catch (error) {
      setSaveError(
        error.message || "The attempt could not be saved."
      );
    } finally {
      setSaving(false);
    }
  };

  // Kullanıcı cevabını işle
  const handleAnswer = async (answer) => {
    if (answered !== null || saving) return;

    const isCorrect = (answer === "match") === isTarget;

    const updatedScore = isCorrect ? score + 10 : score;
    const updatedCorrect = isCorrect ? correctCount + 1 : correctCount;
    const updatedWrong = isCorrect ? wrongCount : wrongCount + 1;

    const questionId = `trial-${trial}`;
    let responseTimeMs = 0;
    let timingResult = null;

    try {
      // Soru süresini bitir
      endQuestion(questionId);
      const questionResults = getQuestionResults();
      const currentResult = questionResults.find(
        (item) => item.questionId === questionId
      );
      responseTimeMs = currentResult?.responseTimeMs ?? 0;
    } catch (error) {
      console.error("QUESTION TIMER ERROR:", error);
      setSaveError("Question timer error: " + error.message);
      return;
    }

    // Eğer son denemeyse test kronometresini de durdur
    if (trial === stimuli.length) {
      try {
        timingResult = endTest();
        console.log("FINAL TIMING RESULT:", timingResult);
      } catch (error) {
        console.error("TEST TIMER ERROR:", error);
        setSaveError("Test timer error: " + error.message);
        return;
      }
    }

    setAnswered({
      answer,
      isCorrect,
      responseTimeMs,
      timingResult,
    });

    setScore(updatedScore);
    setCorrectCount(updatedCorrect);
    setWrongCount(updatedWrong);

    if (testType === "spatial_gamified") {
      setExitSignal((previous) => previous + 1);
    }

    await saveAnswerAndAdvance(
      answer,
      isCorrect,
      updatedScore,
      updatedCorrect,
      updatedWrong,
      responseTimeMs,
      timingResult
    );
  };

  // Kayıt başarısız olursa aynı cevabı tekrar kaydet
  const handleRetry = async () => {
    if (!answered || saving) return;

    await saveAnswerAndAdvance(
      answered.answer,
      answered.isCorrect,
      score,
      correctCount,
      wrongCount,
      answered.responseTimeMs,
      answered.timingResult
    );
  };

  // Örnek (pratik) denemeleri ilerlet
  const handlePracticeNext = () => {
    if (trial >= stimuli.length) return;

    const nextTrial = trial + 1;

    // Eğer son örnek denemeden çıkıp gerçek teste başlıyorsak ilk gerçek sorunun kronometresini başlat
    if (trial === nBackLevel) {
      try {
        startQuestion(`trial-${nextTrial}`);
      } catch (err) {
        console.error("Error starting first test question timer:", err);
      }
    }

    setTrial(nextTrial);
    setTrialKey((previous) => previous + 1);
  };

  const renderStimulus = () => {
    switch (testType) {
      case "standard":
        return <StandardTest stimulus={currentStimulus} />;

      case "spatial":
        return <SpatialTest stimulus={currentStimulus} />;

      case "gamified":
        return (
          <Gamified
            stimulus={currentStimulus}
            trialKey={trialKey}
            exitSignal={exitSignal}
          />
        );

      case "spatial_gamified":
        return (
          <SpatialGamified
            stimulus={currentStimulus}
            trialKey={trialKey}
            exitSignal={exitSignal}
          />
        );

      default:
        return <p>Test type not found.</p>;
    }
  };

  return (
    <div className="test-screen">
      <header className="test-navbar">
        <div className="test-brand">
          <div className="test-brand-icon">S</div>
          <span>SynNB</span>
        </div>

        <div className="test-mode-title">{getTestTitle()}</div>
        <div className="test-level">{nBackLevel}-Back</div>
      </header>

      <main className="test-main">
        <div className="test-top-info">
          <div>
            <span>Participant</span>
            <strong>{participantId}</strong>
          </div>

          <div>
            <span>Trial</span>
            <strong>
              {isPracticeTrial ? 0 : answeredTrial} / {stimuli.length - nBackLevel}
            </strong>
          </div>
        </div>

        {isGamified && (
          <div className="game-info">
            <div className="game-stat">
              <span>SCORE</span>
              <strong>{score}</strong>
            </div>

            <div className="game-stat">
              <span>LEVEL</span>
              <strong>{nBackLevel}</strong>
            </div>
          </div>
        )}

        <div className="test-instruction">
          <span>MISSION</span>
          <p>
            {isSpatial
              ? `${nBackLevel} does my step match my previous position?`
              : `${nBackLevel} does my step match the previous stimulus?`}
          </p>
        </div>

        <div className="stimulus-area">
          {renderStimulus()}
        </div>

        <div className="answer-section">
          {isPracticeTrial ? (
            <>
              <p>
                Sample stimulus {trial} / {nBackLevel}. Examine the stimulus; do not respond yet.
              </p>

              <button
                className="answer-button"
                onClick={handlePracticeNext}
              >
                {trial === nBackLevel
                  ? "Start the Test →"
                  : "Next Example →"}
              </button>
            </>
          ) : (
            <>
              <p>
                Does this stimulus match the stimulus from {nBackLevel} steps back?
              </p>

              <div className="answer-buttons">
                <button
                  className="answer-button match"
                  disabled={answered !== null || saving}
                  onClick={() => handleAnswer("match")}
                >
                  <span>✓</span>
                  MATCH
                </button>

                <button
                  className="answer-button no-match"
                  disabled={answered !== null || saving}
                  onClick={() => handleAnswer("no-match")}
                >
                  <span>×</span>
                  NO MATCH
                </button>
              </div>

              {saving && (
                <p className="saving-message">
                  Response is being saved...
                </p>
              )}

              {saveError && (
                <div className="answer-feedback">
                  <p role="alert" style={{ color: "red" }}>
                    {saveError}
                  </p>

                  <button
                    className="answer-button"
                    disabled={saving}
                    onClick={handleRetry}
                  >
                    Try Again
                  </button>
                </div>
              )}
            </>
          )}
        </div>

        <div className="test-progress">
          <div className="progress-header">
            <span>Progress</span>
            <span>
              {isPracticeTrial ? 0 : answeredTrial} / {stimuli.length - nBackLevel}
            </span>
          </div>

          <div className="progress-track">
            <div
              className="progress-value"
              style={{
                width: `${(Math.max(0, answeredTrial) / (stimuli.length - nBackLevel)) * 100}%`,
              }}
            />
          </div>
        </div>

        <div className="test-top-info">
          <div>
            <span>Correct</span>
            <strong>{correctCount}</strong>
          </div>

          <div>
            <span>Wrong</span>
            <strong>{wrongCount}</strong>
          </div>
        </div>

        <button
          className="exit-test"
          onClick={() =>
            navigate("/level", {
              state: { participantId, testType },
            })
          }
        >
          Exit Test
        </button>
      </main>
    </div>
  );
}

export default Test;