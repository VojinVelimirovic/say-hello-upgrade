const API_URL = import.meta.env.VITE_API_URL;

const storeTokens = (accessToken, refreshToken) => {
  localStorage.setItem('accessToken', accessToken);
  localStorage.setItem('refreshToken', refreshToken);
};


const removeTokens = () => {
  localStorage.removeItem('accessToken');
  localStorage.removeItem('refreshToken');
};


const getStoredTokens = () => ({
  accessToken: localStorage.getItem('accessToken'),
  refreshToken: localStorage.getItem('refreshToken'),
});


const doRefresh = async () => {
  try {
    const { refreshToken } = getStoredTokens();
    if (!refreshToken) throw new Error('No refresh token available');

    const response = await fetch(`${API_URL}/Auth/refresh`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
      },
      body: JSON.stringify({ refreshToken }),
    });

    if (!response.ok) throw new Error('Failed to refresh token');

    const data = await response.json();
    storeTokens(data.accessToken, data.refreshToken);
    return data.accessToken;
  } catch (error) {
    removeTokens();
    throw error;
  }
};

let refreshPromise = null;

// Several callers (API client, chat hub, notifications) can need a new token at the same
// time. The refresh token is single-use, so they must share one refresh request.
const refreshAccessToken = () => {
  if (!refreshPromise) {
    refreshPromise = doRefresh().finally(() => {
      refreshPromise = null;
    });
  }
  return refreshPromise;
};

const getValidAccessToken = async () => {
  const { accessToken } = getStoredTokens();
  if (accessToken) {
    try {
      const payload = JSON.parse(
        atob(accessToken.split('.')[1].replace(/-/g, '+').replace(/_/g, '/'))
      );
      if (payload.exp * 1000 > Date.now() + 10000) return accessToken;
    } catch {
      // unreadable token: fall through and try to refresh
    }
  }
  try {
    return await refreshAccessToken();
  } catch {
    return "";
  }
};

const login = async (email, password) => {
  const response = await fetch(`${API_URL}/Auth/login`, {
    method: 'POST',
    headers: {
      'Content-Type': 'application/json',
    },
    body: JSON.stringify({email, password }),
  });

  if (!response.ok) {
    if (response.status === 403) {
      const body = await response.json().catch(() => null);
      throw new Error(body?.message ?? "Email not confirmed");
    }
    throw new Error('Login failed');
  }

  const data = await response.json();
  storeTokens(data.accessToken, data.refreshToken);
  return data;
};


const logout = async () => {
  try {
    const { accessToken } = getStoredTokens();
    if (accessToken) {
      await fetch(`${API_URL}/Auth/revoke`, {
        method: 'POST',
        headers: {
          'Authorization': `Bearer ${accessToken}`,
        },
      });
    }
  } finally {
    removeTokens();
  }
};

export { login, logout, getStoredTokens, refreshAccessToken, getValidAccessToken };