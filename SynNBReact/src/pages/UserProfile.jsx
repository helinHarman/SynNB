import { API_URL } from "../config";

import { useEffect, useState } from "react";
import { useNavigate } from "react-router-dom";
import {
  updateProfile,
  getUserTestHistory,
} from "../services/api.js";

function getStoredUser() {
  try {
    const savedUser = localStorage.getItem("synnbUser");

    if (!savedUser) return null;

    const parsed = JSON.parse(savedUser);

    return {
      id: parsed.id ?? parsed.Id,
      name:
        parsed.name ??
        parsed.fullName ??
        parsed.FullName ??
        "",
      username: parsed.username ?? parsed.Username ?? "",
      email: parsed.email ?? parsed.Email ?? "",
    };
  } catch {
    return null;
  }
}
function formatDuration(milliseconds) {
  if (milliseconds == null || !Number.isFinite(Number(milliseconds))) {
    return "—";
  }

  const totalSeconds = Math.floor(Number(milliseconds) / 1000);
  const minutes = Math.floor(totalSeconds / 60);
  const seconds = totalSeconds % 60;

  return `${minutes} min ${seconds} sec`;
}
function UserProfile() {
  const navigate = useNavigate();

  const [user, setUser] = useState(() => getStoredUser());

  // Profil düzenleme
  const [isEditing, setIsEditing] = useState(false);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");
  const [success, setSuccess] = useState("");

  // Şifre değiştirme
  const [showPasswordForm, setShowPasswordForm] = useState(false);
  const [currentPassword, setCurrentPassword] = useState("");
  const [newPassword, setNewPassword] = useState("");
  const [confirmNewPassword, setConfirmNewPassword] = useState("");
  const [passwordMessage, setPasswordMessage] = useState("");
  const [passwordError, setPasswordError] = useState(false);
  const [passwordLoading, setPasswordLoading] = useState(false);

  const [editForm, setEditForm] = useState(() => {
    const saved = getStoredUser();

    return {
      name: saved?.name ?? "",
      username: saved?.username ?? "",
      email: saved?.email ?? "",
    };
  });

  // Gerçek test geçmişi ve performans özeti
  const [testHistory, setTestHistory] = useState([]);
  const [performance, setPerformance] = useState({
    totalTests: 0,
    averageAccuracyPercent: 0,
    averageReactionTimeMs: null,
    totalTrials: 0,
  });
  const [historyLoading, setHistoryLoading] = useState(true);
  const [historyError, setHistoryError] = useState("");

  useEffect(() => {
    let cancelled = false;

    async function loadTestHistory() {
      const userId = Number(user?.id);

      if (!Number.isInteger(userId) || userId <= 0) {
        setHistoryError("User ID not found. Please log in again.");
        setHistoryLoading(false);
        return;
      }

      setHistoryLoading(true);
      setHistoryError("");

      try {
        const result = await getUserTestHistory(userId);

        if (cancelled) return;

        setTestHistory(
          Array.isArray(result?.history) ? result.history : []
        );

        setPerformance({
          totalTests: result?.summary?.totalTests ?? 0,
          averageAccuracyPercent:
            result?.summary?.averageAccuracyPercent ?? 0,
          averageReactionTimeMs:
            result?.summary?.averageReactionTimeMs ?? null,
          totalTrials: result?.summary?.totalTrials ?? 0,
        });
      } catch (err) {
        if (!cancelled) {
          setHistoryError(
            err.message || "Failed to load test history."
          );
        }
      } finally {
        if (!cancelled) {
          setHistoryLoading(false);
        }
      }
    }

    loadTestHistory();

    return () => {
      cancelled = true;
    };
  }, [user?.id]);

  // Profil düzenlemeyi aç
  const handleEdit = () => {
    setEditForm({
      name: user?.name ?? "",
      username: user?.username ?? "",
      email: user?.email ?? "",
    });

    setError("");
    setSuccess("");
    setIsEditing(true);
  };

  // Profil bilgilerini veritabanına kaydet
  const handleSave = async () => {
    setError("");
    setSuccess("");

    if (!user?.id) {
      setError("User ID not found. Please log in again.");
      return;
    }

    const fullName = editForm.name.trim();
    const username = editForm.username.trim();
    const email = editForm.email.trim().toLowerCase();

    if (!fullName || !username || !email) {
      setError("Please fill in all profile fields.");
      return;
    }

    if (fullName.length > 100) {
      setError("Full name can be at most 100 characters.");
      return;
    }

    if (username.length > 21) {
      setError("Username can be at most 21 characters.");
      return;
    }

    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
      setError("Please enter a valid email address.");
      return;
    }

    setSaving(true);

    try {
      const result = await updateProfile({
        id: user.id,
        fullName,
        username,
        email,
      });

      const updatedUser = {
        id: result.id ?? user.id,
        name: result.fullName ?? fullName,
        username: result.username ?? username,
        email: result.email ?? email,
      };

      setUser(updatedUser);

      let previousUser = {};
      try {
        previousUser = JSON.parse(localStorage.getItem("synnbUser")) || {};
      } catch {
        previousUser = {};
      }

      localStorage.setItem(
        "synnbUser",
        JSON.stringify({
          ...previousUser,
          id: updatedUser.id,
          fullName: updatedUser.name,
          name: updatedUser.name,
          username: updatedUser.username,
          email: updatedUser.email,
        })
      );

      setEditForm({
        name: updatedUser.name,
        username: updatedUser.username,
        email: updatedUser.email,
      });

      setIsEditing(false);
      setSuccess("Profile updated.");
    } catch (err) {
      setError(err.message || "Failed to update profile.");
    } finally {
      setSaving(false);
    }
  };

  // Profil düzenlemesini iptal et
  const handleCancel = () => {
    setEditForm({
      name: user?.name ?? "",
      username: user?.username ?? "",
      email: user?.email ?? "",
    });

    setError("");
    setIsEditing(false);
  };

  // Şifre formunu açıp kapat
  const togglePasswordForm = () => {
    setShowPasswordForm((previous) => !previous);
    setCurrentPassword("");
    setNewPassword("");
    setConfirmNewPassword("");
    setPasswordMessage("");
    setPasswordError(false);
  };

  // Şifreyi API üzerinden değiştir
  const handleChangePassword = async (e) => {
    e.preventDefault();

    setPasswordMessage("");
    setPasswordError(false);

    if (!user?.id) {
      setPasswordError(true);
      setPasswordMessage("User ID not found. Please log in again.");
      return;
    }

    if (newPassword.length < 8) {
      setPasswordError(true);
      setPasswordMessage("New password must be at least 8 characters long.");
      return;
    }

    if (newPassword !== confirmNewPassword) {
      setPasswordError(true);
      setPasswordMessage("New passwords do not match.");
      return;
    }

    if (currentPassword === newPassword) {
      setPasswordError(true);
      setPasswordMessage("New password cannot be the same as the current password.");
      return;
    }

    setPasswordLoading(true);

    try {
      const response = await fetch(
        `${API_URL}/api/auth/change-password`,
        {
          method: "PUT",
          headers: {
            "Content-Type": "application/json",
          },
          body: JSON.stringify({
            id: user.id,
            currentPassword,
            newPassword,
            confirmNewPassword,
          }),
        }
      );

      const result = await response.json().catch(() => null);

      if (!response.ok) {
        throw new Error(
          result?.message || "Failed to change password."
        );
      }

      setPasswordError(false);
      setPasswordMessage("Password updated.");
      setCurrentPassword("");
      setNewPassword("");
      setConfirmNewPassword("");
      setShowPasswordForm(false);
    } catch (err) {
      setPasswordError(true);
      setPasswordMessage(err.message || "Failed to change password.");
    } finally {
      setPasswordLoading(false);
    }
  };

  // Çıkış yap
  const handleLogout = () => {
    localStorage.removeItem("synnbUser");
    navigate("/");
  };

  if (!user) {
    return (
      <div className="profile-page">
        <main className="profile-container">
          <h2>Profile information unavailable</h2>
          <p>Please log in to your account to continue.</p>
          <button onClick={() => navigate("/login")}>
            Log In
          </button>
        </main>
      </div>
    );
  }

  return (
    <div className="profile-page">
      <nav className="profile-navbar">
        <div
          className="profile-logo"
          onClick={() => navigate("/")}
          role="button"
          tabIndex={0}
          onKeyDown={(e) => {
            if (e.key === "Enter") navigate("/");
          }}
        >
          <div className="profile-logo-box">S</div>
          <span>SynNB</span>
        </div>

        <button
          className="profile-home-button"
          onClick={() => navigate("/")}
        >
          Home
        </button>
      </nav>

      <main className="profile-container">
        <section className="profile-welcome">
          <div className="profile-avatar">
            {(user.name || "?").charAt(0).toUpperCase()}
          </div>

          <div>
            <span className="profile-badge">SYNNB USER</span>
            <h1>Welcome, {(user.name || "").split(" ")[0]}</h1>
            <p>
              You can track your test results and working memory performance
              from here.
            </p>
          </div>
        </section>

        <section className="profile-grid">
          <div className="profile-info-card">
            <div className="profile-card-header">
              <h2>Profile Information</h2>

              {!isEditing ? (
                <button
                  className="profile-edit-button"
                  onClick={handleEdit}
                >
                  Edit
                </button>
              ) : (
                <button
                  className="profile-edit-button"
                  onClick={handleSave}
                  disabled={saving}
                >
                  {saving ? "Saving..." : "Save"}
                </button>
              )}
            </div>

            {error && (
              <p role="alert" className="profile-error">
                {error}
              </p>
            )}

            {success && (
              <p className="profile-success">{success}</p>
            )}

            {!isEditing ? (
              <div className="profile-info-list">
                <div className="profile-info-item">
                  <span>Full Name</span>
                  <strong>{user.name}</strong>
                </div>

                <div className="profile-info-item">
                  <span>Username</span>
                  <strong>@{user.username}</strong>
                </div>

                <div className="profile-info-item">
                  <span>Email</span>
                  <strong>{user.email}</strong>
                </div>
              </div>
            ) : (
              <div className="profile-edit-form">
                <div className="form-group">
                  <label htmlFor="profile-name">Full Name</label>
                  <input
                    id="profile-name"
                    type="text"
                    maxLength={100}
                    value={editForm.name}
                    onChange={(e) =>
                      setEditForm({
                        ...editForm,
                        name: e.target.value,
                      })
                    }
                  />
                </div>

                <div className="form-group">
                  <label htmlFor="profile-username">
                    Username
                  </label>
                  <input
                    id="profile-username"
                    type="text"
                    maxLength={21}
                    value={editForm.username}
                    onChange={(e) =>
                      setEditForm({
                        ...editForm,
                        username: e.target.value,
                      })
                    }
                  />
                </div>

                <div className="form-group">
                  <label htmlFor="profile-email">Email</label>
                  <input
                    id="profile-email"
                    type="email"
                    value={editForm.email}
                    onChange={(e) =>
                      setEditForm({
                        ...editForm,
                        email: e.target.value,
                      })
                    }
                  />
                </div>

                <button
                  type="button"
                  className="profile-cancel-button"
                  onClick={handleCancel}
                  disabled={saving}
                >
                  Cancel
                </button>
              </div>
            )}

            <div className="password-section">
              <div className="password-section-header">
                <div>
                  <h3>Password and Security</h3>
                  <p>You can update your account password from here.</p>
                </div>

                <button
                  type="button"
                  className="password-toggle"
                  onClick={togglePasswordForm}
                >
                  {showPasswordForm ? "Cancel" : "Change Password"}
                </button>
              </div>

              {passwordMessage && (
                <p
                  role={passwordError ? "alert" : "status"}
                  className={
                    passwordError
                      ? "password-error"
                      : "password-success"
                  }
                >
                  {passwordMessage}
                </p>
              )}

              {showPasswordForm && (
                <form
                  className="password-form"
                  onSubmit={handleChangePassword}
                >
                  <div className="form-group">
                    <label htmlFor="current-password">
                      Current Password
                    </label>
                    <input
                      id="current-password"
                      type="password"
                      autoComplete="current-password"
                      value={currentPassword}
                      onChange={(e) =>
                        setCurrentPassword(e.target.value)
                      }
                      required
                    />
                  </div>

                  <div className="form-group">
                    <label htmlFor="new-password">
                      New Password
                    </label>
                    <input
                      id="new-password"
                      type="password"
                      autoComplete="new-password"
                      minLength={8}
                      value={newPassword}
                      onChange={(e) =>
                        setNewPassword(e.target.value)
                      }
                      required
                    />
                    <small>At least 8 characters.</small>
                  </div>

                  <div className="form-group">
                    <label htmlFor="confirm-new-password">
                      Confirm New Password
                    </label>
                    <input
                      id="confirm-new-password"
                      type="password"
                      autoComplete="new-password"
                      minLength={8}
                      value={confirmNewPassword}
                      onChange={(e) =>
                        setConfirmNewPassword(e.target.value)
                      }
                      required
                    />
                  </div>

                  <button
                    type="submit"
                    className="password-submit-button"
                    disabled={passwordLoading}
                  >
                    {passwordLoading
                      ? "Updating..."
                      : "Update Password"}
                  </button>
                </form>
              )}
            </div>
          </div>

          <div className="profile-performance-card">
            <h2>Performance Summary</h2>

            {historyLoading ? (
              <p>Performance data is loading...</p>
            ) : (
              <div className="profile-performance-grid">
                <div>
                  <span>Total Tests</span>
                  <strong>{performance.totalTests}</strong>
                </div>

                <div>
                  <span>Average Accuracy</span>
                  <strong>
                    {performance.averageAccuracyPercent}%
                  </strong>
                </div>

                <div>
                  <span>Average Reaction Time</span>
                  <strong>
                    {performance.averageReactionTimeMs == null
                      ? "—"
                      : `${Math.round(
                          performance.averageReactionTimeMs
                        )} ms`}
                  </strong>
                </div>

                <div>
                  <span>Total Trials</span>
                  <strong>{performance.totalTrials}</strong>
                </div>
              </div>
            )}
          </div>
        </section>

        <section className="profile-history">
          <div className="profile-section-header">
            <div>
              <h2>Test History</h2>
              <p>Tests you have completed in the past.</p>
            </div>

            <button
              className="profile-test-button"
              onClick={() => navigate("/test-selection")}
            >
              + New Test
            </button>
          </div>

          {historyError && (
            <p role="alert" className="profile-error">
              {historyError}
            </p>
          )}

          <div className="profile-table-wrapper">
            <table className="profile-table">
              <thead>
                <tr>
                  <th>Test</th>
                  <th>Level</th>
                  <th>Accuracy</th>
                  <th>Test Duration</th>  
                  <th>Average Reaction Time</th>
                  <th>Date</th>
                  <th></th>
                </tr>
              </thead>

              <tbody>
                {historyLoading ? (
                  <tr>
                    <td colSpan={7}>Test history is loading...</td>
                  </tr>
                ) : historyError ? (
                  <tr>
                    <td colSpan={7}>
                      Test history failed to load.
                    </td>
                  </tr>
                ) : testHistory.length === 0 ? (
                  <tr>
                    <td colSpan={7}>
                      No completed tests found.
                    </td>
                  </tr>
                ) : (
                  testHistory.map((item) => (
                    <tr key={item.id}>
                      <td>
                        <strong>{item.testType}</strong>
                      </td>

                      <td>{item.nBackLevel}-Back</td>

                      <td>
                        <span className="profile-accuracy">
                          {item.accuracyPercent == null
                            ? "—"
                            : `${item.accuracyPercent}%`}
                        </span>
                      </td>
                      <td>
                        {formatDuration(item.totalDurationMs)}
                      </td>

                      <td>
                        {item.averageReactionTimeMs == null
                          ? "—"
                          : `${Math.round(
                              item.averageReactionTimeMs
                            )} ms`}
                      </td>

                      <td>
                        {new Date(
                          item.completedAtUtc || item.startedAtUtc
                        ).toLocaleDateString("tr-TR")}
                      </td>

                      <td>
                        <button
                          className="profile-detail-button"
                          onClick={() =>
                            alert(
                              `Test: ${item.testType}\n` +
                              `Level: ${item.nBackLevel}-Back\n` +
                              `Correct: ${item.correctCount}\n` +
                              `Incorrect: ${item.errorCount}\n` +
                              `Total Trials: ${item.totalTrials}\n` +
                              `Test Duration: ${formatDuration(item.totalDurationMs)}\n`
                            )
                          }
                        >
                          Details
                        </button>
                      </td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </section>

        <button
          className="profile-logout-button"
          onClick={handleLogout}
        >
          Logout
        </button>
      </main>
    </div>
  );
}

export default UserProfile;
