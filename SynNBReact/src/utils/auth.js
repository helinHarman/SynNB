// Giriş yapan kullanıcının localStorage kaydı ve API erişim belirteci.

const STORAGE_KEY = "synnbUser";

export function getStoredUser() {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    return raw ? JSON.parse(raw) : null;
  } catch {
    localStorage.removeItem(STORAGE_KEY);
    return null;
  }
}

export function clearStoredUser() {
  localStorage.removeItem(STORAGE_KEY);
}

// Belirteç var ve süresi dolmamışsa true.
export function hasValidToken(user) {
  if (!user?.token) return false;

  const expires = Date.parse(user.tokenExpiresAtUtc ?? "");
  return Number.isNaN(expires) || expires > Date.now();
}

export function getAuthHeader() {
  const user = getStoredUser();
  return hasValidToken(user) ? { Authorization: `Bearer ${user.token}` } : {};
}
