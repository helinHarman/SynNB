
import { useLayoutEffect, useRef, useState } from "react";
import "./SpatialGamified.css";

function SpatialGamified({
  stimulus,
  trialKey = 0,
  exitSignal = 0,
}) {
  const activeIndex = Math.max(
    0,
    Math.min(8, Number(stimulus) || 0)
  );

  const gridRef = useRef(null);
  const cellRefs = useRef([]);
  const previousExitSignal = useRef(exitSignal);

  const [carPosition, setCarPosition] = useState(null);
  const [exiting, setExiting] = useState(false);

  // Aracın konumlarını hesapla.
  useLayoutEffect(() => {
    const grid = gridRef.current;
    const targetCell = cellRefs.current[activeIndex];

    if (!grid || !targetCell) return;

    const calculatePosition = () => {
      const gridRect = grid.getBoundingClientRect();
      const targetRect = targetCell.getBoundingClientRect();

      setCarPosition({
        startX: -55,
        startY:
          targetRect.top +
          targetRect.height / 2 -
          gridRect.top,
        targetX:
          targetRect.left +
          targetRect.width / 2 -
          gridRect.left,
        targetY:
          targetRect.top +
          targetRect.height / 2 -
          gridRect.top,
        garageX: gridRect.width + 80,
      });
    };

    calculatePosition();

    const observer = new ResizeObserver(calculatePosition);
    observer.observe(grid);

    return () => observer.disconnect();
  }, [activeIndex]);

  // Her yeni denemede çıkış durumunu sıfırla.
  useLayoutEffect(() => {
    setExiting(false);
  }, [trialKey]);

  // Exit sinyali değiştiğinde çıkış animasyonunu başlat.
  useLayoutEffect(() => {
    const changed =
      previousExitSignal.current !== exitSignal;

    previousExitSignal.current = exitSignal;

    if (changed) {
      setExiting(true);
    }
  }, [exitSignal]);

  return (
    <div className="spatial-game-scene">
      <div className="spatial-game-heading">
        PARKING CHALLENGE
      </div>

      <div className="parking-board">
        <div className="parking-garage parking-garage-left">
          <div className="garage-sign">GARAGE</div>
          <div className="garage-door">
            <span>▥</span>
          </div>
          <span className="garage-label">ENTRANCE</span>
        </div>

        <div className="parking-road">
          <span>ENTRANCE</span>
          <span className="road-arrow">➜</span>
        </div>

        <div className="parking-grid" ref={gridRef}>
          {Array.from({ length: 9 }, (_, index) => (
            <div
              key={index}
              ref={(element) => {
                cellRefs.current[index] = element;
              }}
              className={`parking-cell ${
                index === activeIndex ? "parking-active" : ""
              }`}
            >
              <span className="parking-number">
                {index + 1}
              </span>
            </div>
          ))}

          {carPosition && (
            <div
              key={trialKey}
              className={`parking-car ${
                exiting
                  ? "parking-car-exiting"
                  : "parking-car-entering"
              }`}
              style={{
                "--start-x": `${carPosition.startX}px`,
                "--start-y": `${carPosition.startY}px`,
                "--target-x": `${carPosition.targetX}px`,
                "--target-y": `${carPosition.targetY}px`,
                "--garage-x": `${carPosition.garageX}px`,
              }}
            >
              <div className="parking-window" />

              

              <span className="parking-taillights" />
            </div>
          )}
        </div>

        <div className="parking-road">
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
        MEMORY THE VEHICLE'S LOCATION
      </p>
    </div>
  );
}

export default SpatialGamified;
