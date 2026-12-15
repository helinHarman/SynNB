
import { useLayoutEffect, useRef, useState } from "react";
import "./Gamified.css";

const COLORS = [
  { color: "#2589ed", light: "#a8d9ff", dark: "#0757a6" },
  { color: "#e74c3c", light: "#ffc0b8", dark: "#a82020" },
  { color: "#2ecc71", light: "#a8f0c5", dark: "#138443" },
  { color: "#f1c40f", light: "#fff0a3", dark: "#a77d00" },
  { color: "#9b59b6", light: "#dfb7f2", dark: "#63317d" },
  { color: "#f28c28", light: "#ffd1a0", dark: "#a94e0a" },
];

function getLetterStyle(stimulus) {
  const value = String(stimulus ?? "A").trim().toUpperCase();

  // Sayısal uyaran gelirse renk paletindeki konuma eşle.
  if (value !== "" && Number.isFinite(Number(value))) {
    const index =
      ((Math.trunc(Number(value)) % COLORS.length) + COLORS.length) %
      COLORS.length;

    return {
      letter: String.fromCharCode(65 + index),
      ...COLORS[index],
    };
  }

  // Harf gelirse harfi aynen koru.
  const letter = value || "A";
  const letterCode = letter.charCodeAt(0) - 65;

  const colorIndex =
    letterCode >= 0
      ? letterCode % COLORS.length
      : 0;

  return {
    letter,
    ...COLORS[colorIndex],
  };
}

function GamifiedTest({
  stimulus,
  trialKey = 0,
  exitSignal = 0,
}) {
  const activeLetter = getLetterStyle(stimulus);

  const sceneRef = useRef(null);
  const previousExitSignal = useRef(exitSignal);

  const [carPosition, setCarPosition] = useState(null);
  const [exiting, setExiting] = useState(false);

  useLayoutEffect(() => {
    const scene = sceneRef.current;
    if (!scene) return;

    const calculatePosition = () => {
      const rect = scene.getBoundingClientRect();

      setCarPosition({
        startX: -65,
        targetX: rect.width / 2,
        targetY: rect.height / 2,
        garageX: rect.width + 90,
      });
    };

    calculatePosition();

    const observer = new ResizeObserver(calculatePosition);
    observer.observe(scene);

    return () => observer.disconnect();
  }, []);

  useLayoutEffect(() => {
    setExiting(false);
  }, [trialKey]);

  useLayoutEffect(() => {
    const changed = previousExitSignal.current !== exitSignal;
    previousExitSignal.current = exitSignal;

    if (changed) {
      setExiting(true);
    }
  }, [exitSignal]);

  return (
    <div className="spatial-game-scene gamified-scene">
      <div className="spatial-game-heading">
        PARKING CHALLENGE
      </div>

      <div className="parking-board gamified-board">
        <div className="parking-garage parking-garage-left">
          <div className="garage-sign">GARAGE</div>
          <div className="garage-door">
            <span>▥</span>
          </div>
          <span className="garage-label">ENTRANCE</span>
        </div>

        <div className="parking-road gamified-road">
          <span>ENTRANCE</span>
          <span className="road-arrow">➜</span>
        </div>

        <div className="gamified-car-stage" ref={sceneRef}>
          <div className="gamified-stage-label">
            THE LETTER SHOWN
          </div>

          {carPosition && (
            <div
              key={trialKey}
              className={`parking-car gamified-car ${
                exiting
                  ? "parking-car-exiting"
                  : "parking-car-entering"
              }`}
              style={{
                "--start-x": `${carPosition.startX}px`,
                "--start-y": `${carPosition.targetY}px`,
                "--target-x": `${carPosition.targetX}px`,
                "--target-y": `${carPosition.targetY}px`,
                "--garage-x": `${carPosition.garageX}px`,
                "--car-color": activeLetter.color,
                "--car-light": activeLetter.light,
                "--car-dark": activeLetter.dark,

                background: `linear-gradient(
                  90deg,
                  ${activeLetter.dark},
                  ${activeLetter.color} 25%,
                  ${activeLetter.light} 50%,
                  ${activeLetter.color} 76%,
                  ${activeLetter.dark}
                )`,
                borderColor: activeLetter.light,
                boxShadow: `0 8px 18px ${activeLetter.dark}70,
                  inset 0 2px 3px #ffffff65,
                  inset 0 -4px 5px ${activeLetter.dark}80`,
              }}
            >
              <div className="parking-window" />

              <span className="gamified-car-letter">
                {activeLetter.letter}
              </span>

              <span className="parking-taillights" />
            </div>
          )}
        </div>

        <div className="parking-road gamified-road">
          <span className="road-arrow">➜</span>
          <span>EXIT</span>
        </div>

        <div className="parking-garage parking-garage-right">
          <div className="garage-sign">GARAGE</div>
          <div className="garage-door">
            <span>▥</span>
          </div>
          <span className="garage-label">EXIT</span>
        </div>
      </div>

      <p className="parking-caption">
        KEEP THE LETTER AND ITS COLOR IN YOUR MEMORY
      </p>
    </div>
  );
}

export default GamifiedTest;
