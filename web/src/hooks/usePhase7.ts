import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  getChangeRequest,
  requestDisableSafeMode,
  withdrawChangeRequest,
  decideChangeRequest,
} from "@/lib/protectionApi";
import { requestRemoveGuardian } from "@/lib/guardianApi";
import { markTransactionAsScam } from "@/lib/transferApi";
import { useConfig } from "./useConfig";
export function useChangeRequestDetail(id: string) {
  const c = useConfig();
  return useQuery({
    queryKey: ["change-request", id],
    queryFn: ({ signal }) => getChangeRequest(id, signal),
    enabled: !!id,
    retry: false,
    refetchInterval: (q) =>
      q.state.data?.status === "PENDING"
        ? (c.data?.notificationPollSeconds ?? 3) * 1000
        : false,
  });
}
export function useChangeActions() {
  const c = useQueryClient();
  return useMutation({
    mutationFn: async (
      v:
        | { action: "disable" }
        | { action: "remove"; id: string }
        | { action: "withdraw"; id: string }
        | { action: "decide"; id: string; decision: "APPROVE" | "REJECT" },
    ) => {
      if (v.action === "disable") return requestDisableSafeMode();
      if (v.action === "remove") return requestRemoveGuardian(v.id);
      if (v.action === "withdraw") return withdrawChangeRequest(v.id);
      return decideChangeRequest(v.id, v.decision);
    },
    retry: false,
    onSuccess: async () => {
      await Promise.all(
        [
          "protection",
          "guardians",
          "me",
          "notifications",
          "change-request",
        ].map((key) => c.invalidateQueries({ queryKey: [key] })),
      );
    },
  });
}
export function useMarkTransactionAsScam() {
  const c = useQueryClient();
  return useMutation({
    mutationFn: markTransactionAsScam,
    retry: false,
    onSuccess: async (_, id) => {
      await Promise.all(
        [
          ["transactions"],
          ["transaction", id],
          ["transaction-detail", id],
          ["receipt", id],
          ["guardian-request"],
          ["protection"],
        ].map((queryKey) => c.invalidateQueries({ queryKey })),
      );
    },
  });
}
