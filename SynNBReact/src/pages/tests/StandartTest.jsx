import "./StandartTest.css";

function StandardTest({ stimulus }) {
  return (
    <div className="standard-stimulus">
      <div className="standard-stimulus-label">
        CURRENT STIMULUS
      </div>

      <div className="standard-letter-card">
        <span className="standard-letter">{stimulus}</span>
      </div>

      <div className="standard-stimulus-hint">
        Examine the letter carefully.
      </div>
    </div>
  );
}

export default StandardTest;