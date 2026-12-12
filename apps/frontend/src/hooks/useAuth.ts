import { useCallback, useEffect, useState } from 'react';
import { ApiError, registerUnauthorizedHandler } from '../api/client';
import { authApi } from '../api/endpoints';
import { loadErrorCatalog } from '../api/errorCatalog';
import type { UserProfile } from '../types/api';

interface GoogleAccountsId {
  disableAutoSelect?: () => void;
}

export interface AuthState {
  status: 'loading' | 'authenticated' | 'unauthenticated';
  user: UserProfile | null;
  error: string | null;
  refresh: () => Promise<void>;
  logout: () => Promise<void>;
}

export function useAuth(): AuthState {
  const [status, setStatus] = useState<AuthState['status']>('loading');
  const [user, setUser] = useState<UserProfile | null>(null);
  const [error, setError] = useState<string | null>(null);

  const refresh = useCallback(async () => {
    setStatus('loading');
    setError(null);
    await loadErrorCatalog();
    try {
      const profile = await authApi.getMe();
      setUser(profile);
      setStatus('authenticated');
      // Retry catalog in case /api/error-catalog required auth
      void loadErrorCatalog();
    } catch (err) {
      setUser(null);
      setStatus('unauthenticated');
      if (err instanceof ApiError && err.status !== 401) {
        setError(err.message);
      }
    }
  }, []);

  useEffect(() => {
    void refresh();
  }, [refresh]);

  useEffect(() => {
    registerUnauthorizedHandler(() => {
      setUser(null);
      setStatus('unauthenticated');
      setError('Tu sesión expiró. Inicia sesión nuevamente.');
    });
    return () => registerUnauthorizedHandler(null);
  }, []);

  const logout = useCallback(async () => {
    try {
      await authApi.logout();
    } catch {
      // Sesión local cerrada incluso si el backend devolvió 401/red
    } finally {
      const gisId = (window as { google?: { accounts?: { id?: GoogleAccountsId } } }).google
        ?.accounts?.id;
      gisId?.disableAutoSelect?.();
      setUser(null);
      setStatus('unauthenticated');
    }
  }, []);

  return { status, user, error, refresh, logout };
}
