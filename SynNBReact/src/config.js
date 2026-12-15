// Backend API base URL.
// Vite inlines VITE_API_URL at build time; if it was not set on the host when
// the app was built, fall back to the production API so requests never go to
// "undefined/api/...".
export const API_URL = (
  import.meta.env.VITE_API_URL || "https://synnb-production.up.railway.app"
).replace(/\/$/, "");
