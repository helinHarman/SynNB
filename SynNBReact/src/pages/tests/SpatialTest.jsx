import "./SpatialTest.css";

function SpatialTest({ stimulus }) {
  const activeIndex = Number(stimulus);

  return (
    <div className="spatial-stimulus">
      <div className="spatial-stimulus-label">
        CURRENT STIMULUS
      </div>

      <div className="spatial-letter-grid">
        {Array.from({ length: 9 }, (_, index) => (
          <div
            key={index}
            className={
              index === activeIndex
                ? "spatial-letter-cell active"
                : "spatial-letter-cell"
            }
          >
            {index === activeIndex && (
              <span className="spatial-letter">
                A
              </span>
            )}
          </div>
        ))}
      </div>

      <div className="spatial-stimulus-hint">
        Remember the position of the letter.
      </div>
    </div>
  );
}

export default SpatialTest;