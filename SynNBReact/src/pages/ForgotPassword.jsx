
import { useState } from "react";
import { Link } from "react-router-dom";

const API_URL =
  import.meta.env.VITE_API_URL || "http://172.20.10.3:5128";

function ForgotPassword() {
  const [email, setEmail] = useState("");
  const [message, setMessage] = useState("");
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);

  const handleSubmit = async (e) => {
    e.preventDefault();

    setMessage("");
    setError("");
    setLoading(true);

    try {
      const response = await fetch(
        `${API_URL}/api/auth/forgot-password`,
        {
          method: "POST",
          headers: {
            "Content-Type": "application/json",
          },
          body: JSON.stringify({
            email: email.trim(),
          }),
        }
      );

      const data = await response.json().catch(() => ({}));

      if (!response.ok) {
        throw new Error(
          data.message ||
            "The request could not be sent. Please try again."
        );
      }

      setMessage(
        "If the email address is registered in our system, a password reset link has been sent."
      );
    } catch (err) {
      setError(
        err.message ||
          "Could not connect to the server. Please check your connection and try again."
      );
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="forgot-password-page">
      <div className="register-card">
        <div className="register-logo">S</div>

        <span className="register-badge">
          SYNNB ACCOUNT
        </span>

        <h1>Forgot Password?</h1>

        <p className="register-description">
          Forgot your password? No problem.
          Enter the email address associated with your account,
          and we’ll send you a link to reset your password.
        </p>

        <form onSubmit={handleSubmit}>
          <div className="form-group">
            <label htmlFor="forgot-email">
              Email Address
            </label>

            <input
              id="forgot-email"
              type="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              placeholder="example@mail.com"
              autoComplete="email"
              maxLength={256}
              required
            />
          </div>

          <button
            type="submit"
            className="register-button"
            disabled={loading}
          >
            {loading ? "Sending..." : "Send Reset Link"}
          </button>
        </form>

        {message && (
          <p
            role="status"
            className="reset-message success"
          >
            {message}
          </p>
        )}

        {error && (
          <p
            role="alert"
            className="reset-message error"
          >
            {error}
          </p>
        )}

        <p className="reset-footer">
          <Link to="/login">
            ← Back to Login
          </Link>
        </p>
      </div>
    </div>
  );
}

export default ForgotPassword;
