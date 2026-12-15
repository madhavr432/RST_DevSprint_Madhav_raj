const API_BASE = (import.meta.env.VITE_API_URL || 'http://localhost:5000').replace(/\/+$/, '');

export class ApiError extends Error {
  constructor(message, status, data = null) {
    super(message);
    this.status = status;
    this.data = data;
  }
}

function getStoredToken() {
  try {
    const raw = localStorage.getItem('examsphere_auth');
    if (!raw) return null;
    return JSON.parse(raw).token || null;
  } catch {
    return null;
  }
}

export async function apiRequest(path, { method = 'GET', body = null, token = undefined } = {}) {
  const authToken = token !== undefined ? token : getStoredToken();
  const headers = {};

  if (body !== null) {
    headers['Content-Type'] = 'application/json';
  }
  if (authToken) {
    headers['Authorization'] = `Bearer ${authToken}`;
  }

  const response = await fetch(`${API_BASE}${path}`, {
    method,
    headers,
    body: body !== null ? JSON.stringify(body) : undefined,
  });

  if (response.status === 204) {
    return null;
  }

  const text = await response.text();
  let data = null;
  try {
    data = text ? JSON.parse(text) : null;
  } catch {
    data = { message: text };
  }

  if (!response.ok) {
    if (response.status === 401 && authToken) {
      localStorage.removeItem('examsphere_auth');
      window.dispatchEvent(new CustomEvent('examsphere:unauthorized'));
    }

    let message = data?.message || data?.title || `Request failed (${response.status})`;
    if (data?.errors && typeof data.errors === 'object') {
      const firstErrors = Object.values(data.errors).flat();
      if (firstErrors.length > 0) {
        message = firstErrors.join(' ');
      }
    }
    throw new ApiError(message, response.status, data);
  }

  return data;
}

export const authApi = {
  login: (email, password) => apiRequest('/api/auth/login', { method: 'POST', body: { email, password }, token: null }),
  me: (token) => apiRequest('/api/auth/me', { token }),
};

export const usersApi = {
  list: (params = '') => apiRequest(`/api/users${params}`),
  create: (payload) => apiRequest('/api/users', { method: 'POST', body: payload }),
  update: (id, payload) => apiRequest(`/api/users/${id}`, { method: 'PUT', body: payload }),
  setStatus: (id, isActive) => apiRequest(`/api/users/${id}/status`, { method: 'PATCH', body: { isActive } }),
};

export const subjectsApi = {
  list: () => apiRequest('/api/subjects'),
  create: (payload) => apiRequest('/api/subjects', { method: 'POST', body: payload }),
  update: (id, payload) => apiRequest(`/api/subjects/${id}`, { method: 'PUT', body: payload }),
  remove: (id) => apiRequest(`/api/subjects/${id}`, { method: 'DELETE' }),
};

export const questionsApi = {
  list: (subjectId = '', difficulty = '') => {
    const qs = new URLSearchParams();
    if (subjectId) qs.set('subjectId', subjectId);
    if (difficulty) qs.set('difficulty', difficulty);
    const query = qs.toString();
    return apiRequest(`/api/questions${query ? `?${query}` : ''}`);
  },
  create: (payload) => apiRequest('/api/questions', { method: 'POST', body: payload }),
  update: (id, payload) => apiRequest(`/api/questions/${id}`, { method: 'PUT', body: payload }),
  remove: (id) => apiRequest(`/api/questions/${id}`, { method: 'DELETE' }),
};

export const examinationsApi = {
  list: () => apiRequest('/api/examinations'),
  get: (id) => apiRequest(`/api/examinations/${id}`),
  students: () => apiRequest('/api/examinations/students'),
  create: (payload) => apiRequest('/api/examinations', { method: 'POST', body: payload }),
  update: (id, payload) => apiRequest(`/api/examinations/${id}`, { method: 'PUT', body: payload }),
  publish: (id, isPublished, resultsPublished) =>
    apiRequest(`/api/examinations/${id}/publish`, { method: 'PATCH', body: { isPublished, resultsPublished } }),
  remove: (id) => apiRequest(`/api/examinations/${id}`, { method: 'DELETE' }),
};

export const attemptsApi = {
  assigned: () => apiRequest('/api/attempts/assigned'),
  start: (examinationId) => apiRequest(`/api/attempts/start/${examinationId}`, { method: 'POST' }),
  getSession: (attemptId) => apiRequest(`/api/attempts/${attemptId}`),
  saveAnswer: (attemptId, questionId, selectedOptionId) =>
    apiRequest(`/api/attempts/${attemptId}/answers`, { method: 'PUT', body: { questionId, selectedOptionId } }),
  submit: (attemptId) => apiRequest(`/api/attempts/${attemptId}/submit`, { method: 'POST' }),
  logActivity: (attemptId, eventType, details) =>
    apiRequest(`/api/attempts/${attemptId}/activity`, { method: 'POST', body: { eventType, details } }),
};

export const resultsApi = {
  list: (examinationId = '') => apiRequest(`/api/results${examinationId ? `?examinationId=${examinationId}` : ''}`),
  review: (attemptId) => apiRequest(`/api/results/attempt/${attemptId}/review`),
};

export const monitoringApi = {
  examReport: (examinationId) => apiRequest(`/api/monitoring/exam/${examinationId}`),
};

export const dashboardApi = {
  summary: () => apiRequest('/api/dashboard'),
};
