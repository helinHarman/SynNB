import { API_URL } from "../config";
import { clearStoredUser, getAuthHeader } from "../utils/auth";

// Araştırmacı paneli API istemcisi. Tüm istekler giriş belirteciyle gönderilir;
// hesaplamalar API tarafında yapılır, burada yalnızca veri alınır.

export class UnauthorizedError extends Error {}

function buildQuery(params = {}) {
  const query = new URLSearchParams();

  Object.entries(params).forEach(([key, value]) => {
    if (value !== null && value !== undefined && value !== "" && value !== "All") {
      query.set(key, value);
    }
  });

  const text = query.toString();
  return text ? `?${text}` : "";
}

async function authorizedFetch(path, params, signal) {
  const response = await fetch(`${API_URL}/api/researcher/${path}${buildQuery(params)}`, {
    headers: getAuthHeader(),
    signal,
  });

  if (response.status === 401) {
    clearStoredUser();
    throw new UnauthorizedError("Your session has expired. Please log in again.");
  }

  if (response.status === 403) {
    throw new Error("This account does not have researcher access.");
  }

  if (!response.ok) {
    const body = await response.json().catch(() => null);
    throw new Error(body?.message || `API request failed (${response.status}).`);
  }

  return response;
}

async function getJson(path, params, signal) {
  const response = await authorizedFetch(path, params, signal);
  return response.json();
}

export function getSessions(filters, signal) {
  return getJson("sessions", filters, signal);
}

export function getSessionDetail(sessionId, signal) {
  return getJson(`sessions/${Number(sessionId)}`, {}, signal);
}

export function getAnalysis(options, signal) {
  return getJson("analysis", options, signal);
}

export function getDelays(options, signal) {
  return getJson("delays", options, signal);
}

// Dosyayı belirteçle indirip tarayıcıda kaydettirir.
export async function downloadExport(path, params) {
  const response = await authorizedFetch(`export/${path}`, params);
  const blob = await response.blob();

  const disposition = response.headers.get("Content-Disposition") || "";
  const match = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(disposition);
  const fileName = match ? decodeURIComponent(match[1]) : path;

  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = fileName;
  document.body.appendChild(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
