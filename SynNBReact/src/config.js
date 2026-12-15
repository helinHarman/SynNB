// Single source of truth for the backend URL.
// Vite inlines VITE_* variables at BUILD time, so changing VITE_API_URL on the
// hosting platform requires a new build/deploy to take effect.
const FALLBACK_API_URL = import.meta.env.DEV
  ? "http://localhost:5128"
  : "https://synnb-production.up.railway.app";

export const API_URL = (
  import.meta.env.VITE_API_URL || FALLBACK_API_URL
).replace(/\/+$/, "");
