import type { AuthResponse } from '../types/api';

const API_BASE = import.meta.env.VITE_API_URL || '';

export class ApiError extends Error {
  status: number;
  detail?: string;
  errors?: Record<string, string[]>;

  constructor(status: number, message: string, detail?: string, errors?: Record<string, string[]>) {
    super(message);
    this.status = status;
    this.detail = detail;
    this.errors = errors;
  }
}

function getTokens() {
  return {
    accessToken: localStorage.getItem('ws_access_token'),
    refreshToken: localStorage.getItem('ws_refresh_token'),
  };
}

export function setTokens(accessToken: string, refreshToken: string) {
  localStorage.setItem('ws_access_token', accessToken);
  localStorage.setItem('ws_refresh_token', refreshToken);
}

export function clearTokens() {
  localStorage.removeItem('ws_access_token');
  localStorage.removeItem('ws_refresh_token');
  localStorage.removeItem('ws_user');
}

let refreshPromise: Promise<string | null> | null = null;

async function tryRefreshToken(): Promise<string | null> {
  if (refreshPromise) return refreshPromise;

  refreshPromise = (async () => {
    const { refreshToken } = getTokens();
    if (!refreshToken) return null;

    try {
      const res = await fetch(`${API_BASE}/api/v1/auth/refresh`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken }),
      });

      if (!res.ok) {
        clearTokens();
        return null;
      }

      const data: AuthResponse = await res.json();
      setTokens(data.accessToken, data.refreshToken);
      localStorage.setItem('ws_user', JSON.stringify(data.user));
      return data.accessToken;
    } catch {
      clearTokens();
      return null;
    } finally {
      refreshPromise = null;
    }
  })();

  return refreshPromise;
}

export async function apiRequest<T>(
  path: string,
  options: RequestInit = {},
  retryOn401 = true
): Promise<T> {
  const { accessToken } = getTokens();
  const headers = new Headers(options.headers);
  if (!headers.has('Content-Type') && options.body) {
    headers.set('Content-Type', 'application/json');
  }
  if (accessToken) {
    headers.set('Authorization', `Bearer ${accessToken}`);
  }

  const response = await fetch(`${API_BASE}${path}`, {
    ...options,
    headers,
  });

  if (response.status === 401 && retryOn401 && !path.includes('/auth/login')) {
    const newToken = await tryRefreshToken();
    if (newToken) {
      return apiRequest<T>(path, options, false);
    }
    window.dispatchEvent(new Event('ws:unauthorized'));
  }

  if (!response.ok) {
    let title = `Request failed (${response.status})`;
    let detail: string | undefined;
    let errors: Record<string, string[]> | undefined;

    try {
      const problem = await response.json();
      title = problem.title || title;
      detail = problem.detail;
      errors = problem.errors;
    } catch {
      // ignore non-json
    }
    throw new ApiError(response.status, detail || title, detail, errors);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return response.json() as Promise<T>;
}
