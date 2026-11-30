import { useQuery } from "@tanstack/react-query";
import { apiFetch } from "@/lib/api";
import { useAuth } from "./useAuth";
import { useConfig } from "./useConfig";
import type { SafeMode } from "@/types/moguard";
export interface Me {
  id: string;
  phone: string;
  fullName: string;
  balance: number;
  safeMode: SafeMode;
  pendingGuardianTransactionId: string | null;
  unreadNotifications: number;
}
export function useMe() {
  const { token } = useAuth();
  const config = useConfig();
  return useQuery({
    queryKey: ["me"],
    queryFn: ({ signal }) => apiFetch<Me>("/v1/me", { signal }),
    enabled: !!token,
    refetchInterval:
      config.data && config.data.notificationPollSeconds > 0
        ? config.data.notificationPollSeconds * 1000
        : false,
  });
}
