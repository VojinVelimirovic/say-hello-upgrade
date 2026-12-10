import { getStoredTokens, refreshAccessToken, notifySessionExpired } from "./authService";

const API_URL = import.meta.env.VITE_API_URL;

/**
 * API Client that handles authentication and token refresh
 * @param {string} endpoint - The API endpoint to call
 * @param {object} options - Fetch options (method, headers, body, etc.)
 * @returns {Promise<Response>} - Fetch response
 */
export const apiClient = async (endpoint, options = {}) => {
  const { accessToken } = getStoredTokens();

  if (accessToken) {
    options.headers = {
      ...options.headers,
      Authorization: `Bearer ${accessToken}`,
    };
  }

  const response = await fetch(`${API_URL}/${endpoint}`, options);

  if (response.status !== 401) return response;

  // 401 without any token: the tokens are gone, so the session is over.
  if (!accessToken) {
    notifySessionExpired();
    return response;
  }

  // The access token has expired. Try to get a new one.
  try {
    const newAccessToken = await refreshAccessToken();

    options.headers = {
      ...options.headers,
      Authorization: `Bearer ${newAccessToken}`,
    };

    return fetch(`${API_URL}/${endpoint}`, options);
  } catch (refreshError) {
    // The refresh removes the tokens only when the server rejected the refresh token.
    // If the server was simply unreachable, the tokens stay and the session continues.
    if (!getStoredTokens().refreshToken) notifySessionExpired();
    throw new Error("Session expired. Please login again.");
  }
};