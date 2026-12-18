import { API_URL } from "../config";
import { useLocation, useNavigate } from "react-router-dom";
import { useEffect, useState } from "react";

function Login() {
  const navigate = useNavigate()
  const location = useLocation()
  const destination = location.state?.from?.pathname || "/profile"

  // Already logged in? Redirect away from the login page.
  // navigate() must run in an effect, not during render.
  useEffect(() => {
    if (localStorage.getItem("synnbUser")) {
      navigate(destination, { replace: true })
    }
  }, [navigate, destination])

  const [loading, setLoading] = useState(false)
  const [error, setError] = useState("")

  const handleLogin = async (e) => {
    e.preventDefault()
    setError("")

    const formData = new FormData(e.currentTarget)
    const login = formData.get("login").trim()
    const password = formData.get("password")

    setLoading(true)

    try {
      const response = await fetch(`${API_URL}/api/auth/login`, {
        method: "POST",
        headers: {
          "Content-Type": "application/json"
        },
        body: JSON.stringify({
          login,
          password
        })
      })

      const data = await response.json().catch(() => ({}))

      if (!response.ok) {
        throw new Error(
          data.message || "Login failed. Check your information."
        )
      }

      const user = {
        id: data.id,
        username: data.username,
        name: data.fullName,
        email: data.email,
        isResearcher: data.isResearcher === true,
        token: data.token,
        tokenExpiresAtUtc: data.tokenExpiresAtUtc
      }

      localStorage.setItem("synnbUser", JSON.stringify(user))

      navigate(location.state?.from ? destination : "/", { replace: true })
    } catch (err) {
      setError(
        err.message || "Failed to connect to the server. Check if the API is running."
      )
    } finally {
      setLoading(false)
    }
  }

  return (
    <div className="register-page">
      <div className="register-card">
        <div className="register-logo">S</div>

        <span className="register-badge">SYNNB ACCOUNT</span>

        <h1>Welcome Back</h1>

        {location.state?.reason === "researcher-login" && (
          <p className="register-description">
            Please log in to open the Researcher Panel.
          </p>
        )}

        <p className="register-description">
          Log in to your account to continue to SynNB.
        </p>

        <form onSubmit={handleLogin}>
          <div className="form-group">
            <label>Email or Username</label>
            <input
              type="text"
              name="login"
              placeholder="Email or username"
              autoComplete="username"
              required
            />
          </div>

          <div className="form-group">
            <label>Password</label>
            <input
              type="password"
              name="password"
              placeholder="Password"
              autoComplete="current-password"
              required
            />
          </div>

          <div className="login-options">
            <label className="checkbox-row">
              <input type="checkbox" />
              <span>Remember me</span>
            </label>

            <button
            type="button"
            className="forgot-password"
            onClick={() => navigate("/forgot-password")}
          >
            Forgot Password?
          </button>
          </div>

          {error && (
            <p role="alert" style={{ color: "red" }}>
              {error}
            </p>
          )}

          <button
            type="submit"
            className="register-button"
            disabled={loading}
          >
            {loading ? "Logging in..." : "Log In"}
          </button>
        </form>

        <div className="register-login">
          Don't have an account?
          <button
            type="button"
            onClick={() => navigate("/register")}
          >
            Register
          </button>
        </div>

        <button
          type="button"
          className="register-back"
          onClick={() => navigate("/participant")}
        >
          ← Back
        </button>
      </div>
    </div>
  )
}
export default Login