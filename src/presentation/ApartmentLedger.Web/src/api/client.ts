import axios, { AxiosError, type InternalAxiosRequestConfig } from 'axios';
import type { AuthResponse } from '@/types';
import { tokenStore } from './tokenStore';

const baseURL = import.meta.env.VITE_API_BASE_URL || '/api';

export const http = axios.create({
  baseURL,
  withCredentials: true, // send the httpOnly refresh cookie to /api/auth/*
  headers: { 'Content-Type': 'application/json' },
});

// ---- Session events (AuthProvider subscribes) --------------------------------------------------
type SessionListener = (session: AuthResponse | null) => void;
const listeners = new Set<SessionListener>();
export function onSessionChange(listener: SessionListener) {
  listeners.add(listener);
  return () => listeners.delete(listener);
}
function emit(session: AuthResponse | null) {
  tokenStore.set(session?.accessToken ?? null);
  listeners.forEach((l) => l(session));
}
export const setSession = emit;

// ---- Single-flight refresh ----------------------------------------------------------------------
// Refresh tokens rotate on every use, so concurrent refreshes (several 401s at once, React StrictMode
// double effects, …) must share one request or the second would present an already-rotated token.
let refreshPromise: Promise<AuthResponse | null> | null = null;

export function refreshSession(): Promise<AuthResponse | null> {
  if (!refreshPromise) {
    refreshPromise = axios
      .post<AuthResponse>(`${baseURL}/auth/refresh`, null, { withCredentials: true })
      .then((res) => {
        emit(res.data);
        return res.data;
      })
      .catch(() => {
        emit(null);
        return null;
      })
      .finally(() => {
        refreshPromise = null;
      });
  }
  return refreshPromise;
}

// ---- Interceptors -------------------------------------------------------------------------------
http.interceptors.request.use((config) => {
  const token = tokenStore.get();
  if (token) config.headers.Authorization = `Bearer ${token}`;
  return config;
});

type RetryableConfig = InternalAxiosRequestConfig & { _retried?: boolean };

http.interceptors.response.use(
  (response) => response,
  async (error: AxiosError) => {
    const original = error.config as RetryableConfig | undefined;
    const isAuthCall = /^\/auth\/(login|refresh|logout)/.test(original?.url ?? '');
    if (error.response?.status === 401 && original && !original._retried && !isAuthCall) {
      original._retried = true;
      const session = await refreshSession();
      if (session) {
        original.headers.Authorization = `Bearer ${session.accessToken}`;
        return http(original);
      }
    }
    return Promise.reject(error);
  },
);
