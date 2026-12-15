import { useNavigate } from "react-router-dom";
import { useState } from "react";

function Register() {
  const navigate = useNavigate();

  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");
  const [success, setSuccess] = useState("");

  const handleRegister = async (e) => {
    e.preventDefault();
    setError("");
    setSuccess("");

    const form = e.currentTarget;
    const formData = new FormData(form);

    const firstName = (formData.get("firstName") || "").toString().trim();
    const lastName = (formData.get("lastName") || "").toString().trim();
    const email = (formData.get("email") || "").toString().trim();
    const username = (formData.get("username") || "").toString().trim();
    const password = (formData.get("password") || "").toString();
    const passwordRepeat = (formData.get("passwordRepeat") || "").toString();

    if (!firstName || !lastName || !email || !username || !password) {
      setError("Please fill in all the fields.");
      return;
    }

    if (username.length > 21) {
      setError("Username can be at most 21 characters long.");
      return;
    }

    if (password !== passwordRepeat) {
      setError("Passwords do not match.");
      return;
    }

    if (password.length < 8) {
      setError("Password must be at least 8 characters long.");
      return;
    }

    setLoading(true);

    try {
      const apiUrl =
        import.meta.env.VITE_API_URL || import.meta.env.VITE_API_URL;;

      const response = await fetch(`${apiUrl}/api/auth/register`, {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
        },
        body: JSON.stringify({
          fullName: `${firstName} ${lastName}`.trim(),
          username,
          email,
          password,
        }),
      });

      const data = await response.json().catch(() => ({}));

      if (!response.ok) {
        const validationErrors = data.errors
          ? Object.values(data.errors).flat().join(" ")
          : "";

        throw new Error(
          validationErrors ||
            data.message ||
            data.title ||
            `Registration failed. HTTP ${response.status}`
        );
      }

      setSuccess(
        `${data.fullName || `${firstName} ${lastName}`} for account created.`
      );

      form.reset();
    } catch (err) {
      setError(
        err.message ||
          "Failed to connect to the server. Check if the API is running."
      );
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="register-page">
      <div className="register-card">
        <div className="register-logo">S</div>

        <span className="register-badge">SYNNB ACCOUNT</span>

        <h1>Create Account</h1>

        <p className="register-description">
          Enter your information to join the SynNB platform.
        </p>

        <form onSubmit={handleRegister}>
          <div className="register-row">
            <div className="form-group">
              <label htmlFor="register-firstName">First Name</label>
              <input
                id="register-firstName"
                type="text"
                name="firstName"
                placeholder="First Name"
                maxLength={100}
                required
              />
            </div>

            <div className="form-group">
              <label htmlFor="register-lastName">Last Name</label>
              <input
                id="register-lastName"
                type="text"
                name="lastName"
                placeholder="Last Name"
                maxLength={100}
                required
              />
            </div>
          </div>

          <div className="form-group">
            <label htmlFor="register-email">Email</label>
            <input
              id="register-email"
              type="email"
              name="email"
              placeholder="example@email.com"
              maxLength={256}
              autoComplete="email"
              required
            />
          </div>

          <div className="form-group">
            <label htmlFor="register-username">Username</label>
            <input
              id="register-username"
              type="text"
              name="username"
              placeholder="Username"
              maxLength={21}
              autoComplete="username"
              required
            />
          </div>

          <div className="form-group">
            <label htmlFor="register-password">Password</label>
            <input
              id="register-password"
              type="password"
              name="password"
              placeholder="At least 8 characters"
              minLength={8}
              autoComplete="new-password"
              required
            />
          </div>

          <div className="form-group">
            <label htmlFor="register-passwordRepeat">Confirm Password</label>
            <input
              id="register-passwordRepeat"
              type="password"
              name="passwordRepeat"
              placeholder="Confirm your password"
              minLength={8}
              autoComplete="new-password"
              required
            />
          </div>

          <label className="checkbox-row">
            <input type="checkbox" required />
            <span>
              I agree to the Terms of Service and Privacy Policy.
            </span>
          </label>

          {error && (
            <p role="alert" style={{ color: "red" }}>
              {error}
            </p>
          )}

          {success && (
            <p role="status" style={{ color: "green" }}>
              {success}
            </p>
          )}

          <button
            type="submit"
            className="register-button"
            disabled={loading}
          >
            {loading ? "Saving..." : "Sign Up"}
          </button>
        </form>

        <div className="register-login">
          Already have an account?
          <button type="button" onClick={() => navigate("/login")}>
            Log In
          </button>
        </div>

        <button
          type="button"
          className="register-back"
          onClick={() => navigate("/")}
        >
          ← Back to Home
        </button>
      </div>
    </div>
  );
}
export default Register;