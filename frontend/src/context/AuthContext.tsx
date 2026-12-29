import React, { createContext, useContext, useState, useEffect, useCallback } from 'react';
import type { AuthResponse, UserProfile } from '../types/api';
import { apiRequest, clearTokens, setTokens } from '../lib/apiClient';

interface AuthContextValue {
  user: UserProfile | null;
  isAuthenticated: boolean;
  login: (email: string, password: string) => Promise<void>;
  logout: () => Promise<void>;
  hasPermission: (permission: string) => boolean;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export const AuthProvider: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const [user, setUser] = useState<UserProfile | null>(() => {
    const raw = localStorage.getItem('ws_user');
    if (!raw) return null;
    try {
      return JSON.parse(raw) as UserProfile;
    } catch {
      return null;
    }
  });

  const handleUnauthorized = useCallback(() => {
    clearTokens();
    setUser(null);
  }, []);

  useEffect(() => {
    window.addEventListener('ws:unauthorized', handleUnauthorized);
    return () => window.removeEventListener('ws:unauthorized', handleUnauthorized);
  }, [handleUnauthorized]);

  const login = async (email: string, password: string) => {
    const data = await apiRequest<AuthResponse>('/api/v1/auth/login', {
      method: 'POST',
      body: JSON.stringify({ email, password, deviceInfo: navigator.userAgent }),
    });
    setTokens(data.accessToken, data.refreshToken);
    localStorage.setItem('ws_user', JSON.stringify(data.user));
    setUser(data.user);
  };

  const logout = async () => {
    const refreshToken = localStorage.getItem('ws_refresh_token');
    try {
      await apiRequest<void>('/api/v1/auth/logout', {
        method: 'POST',
        body: JSON.stringify({ refreshToken, logoutAllDevices: false }),
      });
    } catch {
      // ignore
    } finally {
      clearTokens();
      setUser(null);
    }
  };

  const hasPermission = (permission: string) =>
    user?.permissions.includes(permission) ?? false;

  return (
    <AuthContext.Provider value={{ user, isAuthenticated: !!user, login, logout, hasPermission }}>
      {children}
    </AuthContext.Provider>
  );
};

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used inside AuthProvider');
  return ctx;
}
