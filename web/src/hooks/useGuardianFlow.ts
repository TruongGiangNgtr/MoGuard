import { useEffect, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { transferApi } from "@/lib/transferApi";
import { guardianRequestApi } from "@/lib/guardianApi";
import { useConfig } from "./useConfig";
export const terminal = (s?: string) =>
  ["COMPLETED", "CANCELLED", "EXPIRED"].includes(s ?? "");
export function useClock() {
  const [now, setNow] = useState(Date.now);
  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), 1000);
    return () => clearInterval(timer);
  }, []);
  return now;
}
export function remaining(until: string | null | undefined, now: number) {
  return until ? Math.max(0, Math.floor((Date.parse(until) - now) / 1000)) : 0;
}
export function useTransactionDetail(
  id: string,
  options: { enabled?: boolean } = {},
) {
  const config = useConfig();
  return useQuery({
    queryKey: ["transaction-detail", id],
    enabled: !!id && options.enabled !== false,
    queryFn: ({ signal }) => transferApi.detail(id, signal),
    refetchInterval: (q) =>
      terminal(q.state.data?.status)
        ? false
        : (config.data?.notificationPollSeconds ?? 3) * 1000,
  });
}
export function useSelfConfirmTransaction() {
  return useMutation({
    mutationFn: ({ id, pin, key }: { id: string; pin: string; key: string }) =>
      transferApi.selfConfirm(id, pin, key),
    retry: false,
  });
}
export function useResendGuardianRequest() {
  const c = useQueryClient();
  return useMutation({
    mutationFn: transferApi.resend,
    retry: false,
    onSuccess: (_, id) =>
      c.invalidateQueries({ queryKey: ["transaction-detail", id] }),
  });
}
export function useGuardianRequestDetail(id: string) {
  const config = useConfig();
  return useQuery({
    queryKey: ["guardian-request", id],
    enabled: !!id,
    queryFn: ({ signal }) => guardianRequestApi.detail(id, signal),
    retry: false,
    refetchInterval: (q) =>
      q.state.data && q.state.data.status !== "PENDING"
        ? false
        : (config.data?.notificationPollSeconds ?? 3) * 1000,
  });
}
export function useDecideGuardianRequest() {
  const c = useQueryClient();
  return useMutation({
    mutationFn: ({
      id,
      decision,
    }: {
      id: string;
      decision: "APPROVE" | "REJECT";
    }) => guardianRequestApi.decide(id, decision),
    retry: false,
    onSuccess: async (_, v) => {
      await c.invalidateQueries({ queryKey: ["guardian-request", v.id] });
      void c.invalidateQueries({ queryKey: ["notifications"] });
    },
  });
}
