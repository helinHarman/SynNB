import { useNavigate } from "react-router-dom";
import { useState } from "react";



function Participant() {
  const navigate = useNavigate()
  const [showAnonymousForm, setShowAnonymousForm] = useState(false)
  const [fullName, setFullName] = useState("")
  const [error, setError] = useState("")
  const [loading, setLoading] = useState(false)

  const startAnonymousTest = async (e) => {
    e.preventDefault()
    setError("")

    const name = fullName.trim()

    if (!name) {
      setError("Please enter your first and last name.")
      return
    }

    setLoading(true)

    try {
      const apiUrl = import.meta.env.VITE_API_URL || "http://localhost:5128"

      const response = await fetch(`${apiUrl}/api/participants`, {
        method: "POST",
        headers: {
          "Content-Type": "application/json"
        },
        body: JSON.stringify({ fullName: name })
      })

      const data = await response.json().catch(() => ({}))

      if (!response.ok) {
        throw new Error(data.message || "Participant registration failed.")
      }

      navigate("/test-selection", {
        state: {
          participantId: data.id,
          participantCode: data.participantCode,
          participantName: data.fullName,
          userType: data.userType
        }
      })
    } catch (err) {
      setError(err.message || "Failed to connect to the server. Please check if the API is running.")
    } finally {
      setLoading(false)
    }
  }

  return (
    <div className="participant-page">
      <div className="participant-card">
        <div className="participant-logo">S</div>

        <div className="participant-badge">
          SYNNB TEST PLATFORM
        </div>

        <h1>Welcome to SynNB</h1>

        <p className="participant-description">
          To begin the working memory tests,
          choose how you would like to proceed.
        </p>

        <div className="account-options">
          <button
            className="account-option"
            onClick={() => navigate("/login")}
          >
            <div className="option-icon login-icon">→</div>
            <div className="option-content">
              <strong>Log In</strong>
              <span>Continue with your account and track your results.</span>
            </div>
            <div className="option-arrow">→</div>
          </button>

          <button
            className="account-option"
            onClick={() => navigate("/register")}
          >
            <div className="option-icon login-icon">→</div>
            <div className="option-content">
              <strong>Sign Up</strong>
              <span>Create a new account and save your progress.</span>
            </div>
            <div className="option-arrow">→</div>
          </button>

          <button
            className="account-option anonymous-option"
            onClick={() => {
              setShowAnonymousForm(true)
              setError("")
            }}
          >
            <div className="option-icon anonymous-icon">◌</div>
            <div className="option-content">
              <strong>Continue as Anonymous</strong>
              <span>Join the test without creating an account.</span>
            </div>
            <div className="option-arrow">→</div>
          </button>
        </div>

        {showAnonymousForm && (
          <form onSubmit={startAnonymousTest}>
            <div className="anonymous-name-form">
              <label htmlFor="anonymousFullName">Full Name</label>
              <input
                id="anonymousFullName"
                type="text"
                value={fullName}
                onChange={(e) => setFullName(e.target.value)}
                placeholder="Enter your full name"
                maxLength={100}
                autoComplete="name"
                required
                disabled={loading}
              />

              {error && (
                <p role="alert" className="anonymous-error">
                  {error}
                </p>
              )}

              <button type="submit" disabled={loading}>
                {loading ? "Saving..." : "Start Test"}
              </button>
            </div>
          </form>
        )}

        <div className="participant-info">
          <div className="info-icon">i</div>
          <p>
            You can also participate in the tests without creating an account.
            In anonymous participation, your results will be saved with a participant code.
          </p>
        </div>

        <button
          className="back-home-button"
          onClick={() => navigate("/")}
        >
          ← Back to Home
        </button>
      </div>
    </div>
  )
}
export default Participant