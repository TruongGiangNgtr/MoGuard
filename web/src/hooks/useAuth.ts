import { useSyncExternalStore } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { apiFetch, AUTH_EVENT, getToken, setToken } from "@/lib/api";
export interface LoginInput {
  phone: string;
  pin: string;
}
export interface RegisterInput extends LoginInput {
  fullName: string;
  dateOfBirth: string;
}
interface AuthResult {
  token: string;
  user: { id: string; phone: string; fullName: string; balance: number };
}
function subscribe(callback: () => void) {
  window.addEventListener(AUTH_EVENT, callback);
  return () => window.removeEventListener(AUTH_EVENT, callback);
}
export function useAuth() {
  const token = useSyncExternalStore(subscribe, getToken, () => null);
  const client = useQueryClient();
  async function authenticate(path: string, body: LoginInput | RegisterInput) {
    const result = await apiFetch<AuthResult>(path, {
      method: "POST",
      body,
      anonymous: true,
    });
    await client.cancelQueries();
    client.clear();
    setToken(result.token);
    return result.user;
  }
  async function logout() {
    setToken(null);
    await client.cancelQueries();
    client.clear();
  }
  return {
    token,
    login: (body: LoginInput) => authenticate("/v1/auth/login", body),
    register: (body: RegisterInput) => authenticate("/v1/auth/register", body),
    logout,
  };
}
