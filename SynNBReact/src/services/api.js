
const API_URL = import.meta.env.VITE_API_URL;

async function request(endpoint, data) {
  const response = await fetch(`${API_URL}${endpoint}`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(data),
  });

  const result = await response.json().catch(() => null);

  if (!response.ok) {
    throw new Error(
      result?.message || `API hatası: ${response.status}`
    );
  }

  return result;
}

export function createParticipant(fullName) {
  return request("/api/participants", { fullName });
}

export function createTestSession(
  participantId,
  testType,
  nBackLevel = 1
) {
  const testTypeMap = {
    standard: "Standard",
    spatial: "Spatial",
    spatial_gamified: "Spatial Gamified",
    gamified: "Gamified",
  };

  const apiTestType = testTypeMap[testType];

  if (!apiTestType) {
    throw new Error(`Geçersiz test türü: ${testType}`);
  }

  return request("/api/test-sessions", {
    participantId,
    testType: apiTestType,
    nBackLevel,
  });
}

export function saveTrialResult({
  testSessionId,
  trialNumber,
  stimulus,
  isTarget,
  isCorrect,
  response,
  reactionTimeMs,
}) {
  return request("/api/trial-results", {
    testSessionId,
    trialNumber,
    stimulus,
    isTarget,
    isCorrect,
    response,
    reactionTimeMs,
  });
}

export async function getOrCreateParticipant(
  frontendParticipantId,
  fullName = ""
) {
  const isAnonymous = frontendParticipantId === "anonymous";

  const storageKey = isAnonymous
    ? "synnbAnonymousParticipantId"
    : `synnbParticipant_${frontendParticipantId}`;

  const savedId = localStorage.getItem(storageKey);

  if (savedId) {
    return Number(savedId);
  }

  let result;

  if (isAnonymous) {
    result = await createParticipant("Anonymous");
  } else {
    result = await request("/api/participants/for-user", {
      userId: Number(frontendParticipantId),
      fullName,
    });
  }

  localStorage.setItem(storageKey, String(result.id));

  return Number(result.id);
}


export async function completeTestSession(
  testSessionId,
  totalDurationMs
) {
  const response = await fetch(
    `${API_URL}/api/test-sessions/${testSessionId}/complete`,
    {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        totalDurationMs,
      }),
    }
  );

  const result = await response.json().catch(() => null);

  if (!response.ok) {
    throw new Error(
      result?.message || `Test tamamlanamadı: ${response.status}`
    );
  }

  return result;
}


export async function getUserTestHistory(userId) {
  if (!userId || Number(userId) <= 0) {
    throw new Error("Geçerli kullanıcı kimliği bulunamadı.");
  }

  const response = await fetch(
    `${API_URL}/api/test-sessions/user/${Number(userId)}/history`
  );

  const result = await response.json().catch(() => null);

  if (!response.ok) {
    throw new Error(
      result?.message || `Test geçmişi alınamadı: ${response.status}`
    );
  }

  return result;
}

export async function updateProfile({
  id,
  fullName,
  username,
  email,
}) {
  const response = await fetch(`${API_URL}/api/auth/profile`, {
    method: "PUT",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ id, fullName, username, email }),
  });

  const result = await response.json().catch(() => null);

  if (!response.ok) {
    throw new Error(
      result?.message || `Profil güncellenemedi: ${response.status}`
    );
  }

  return result;
}

export default {
  createParticipant,
  createTestSession,
  saveTrialResult,
  completeTestSession,
  getOrCreateParticipant,
  getUserTestHistory,
  updateProfile,
};
