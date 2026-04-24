const API_URL = 'http://localhost:5000/api';

function getHeaders() {
  const token = sessionStorage.getItem('token');
  return {
    'Content-Type': 'application/json',
    ...(token ? { Authorization: `Bearer ${token}` } : {}),
  };
}

async function handleResponse(res) {
  if (!res.ok) {
    const text = await res.text();
    throw new Error(text || res.statusText);
  }
  const text = await res.text();
  return text ? JSON.parse(text) : null;
}

export const auth = {
  register: (username, email, password) =>
    fetch(`${API_URL}/auth/register`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ username, email, password }),
    }).then(handleResponse),

  login: (email, password) =>
    fetch(`${API_URL}/auth/login`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email, password }),
    }).then(handleResponse),
};

export const lobby = {
  list: () =>
    fetch(`${API_URL}/lobby`, { headers: getHeaders() }).then(handleResponse),

  get: (id) =>
    fetch(`${API_URL}/lobby/${id}`, { headers: getHeaders() }).then(handleResponse),

  create: (name, isPrivate = false) =>
    fetch(`${API_URL}/lobby`, {
      method: 'POST',
      headers: getHeaders(),
      body: JSON.stringify({ name, isPrivate }),
    }).then(handleResponse),

  join: (code) =>
    fetch(`${API_URL}/lobby/join/${code}`, {
      method: 'POST',
      headers: getHeaders(),
    }).then(handleResponse),

  leave: (id) =>
    fetch(`${API_URL}/lobby/${id}/leave`, {
      method: 'POST',
      headers: getHeaders(),
    }).then(handleResponse),
};
