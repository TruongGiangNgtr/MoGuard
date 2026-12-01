import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import {
  protectionApi,
  type EnableInput,
  type ProtectionPatch,
} from "@/lib/protectionApi";
import { useAuth } from "./useAuth";
import { useConfig } from "./useConfig";
export function useProtection() {
  const { token } = useAuth();
  const config = useConfig();
  return useQuery({
    queryKey: ["protection"],
    enabled: !!token,
    queryFn: ({ signal }) => protectionApi.get(signal),
    refetchInterval: config.data?.notificationPollSeconds
      ? config.data.notificationPollSeconds * 1000
      : false,
  });
}
export function useProtectionSuggestion(
  amount: number | null,
  enabled: boolean,
) {
  return useQuery({
    queryKey: ["protection-suggestion", amount],
    enabled,
    queryFn: ({ signal }) => protectionApi.suggestion(amount, signal),
    retry: false,
    refetchOnWindowFocus: false,
  });
}
export function useProtectionActions() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: async (
      input:
        | { action: "enable"; body: EnableInput }
        | { action: "patch"; body: ProtectionPatch },
    ) =>
      input.action === "enable"
        ? await protectionApi.enable(input.body)
        : await protectionApi.patch(input.body),
    retry: false,
    onSuccess: async () => {
      await Promise.all(
        ["protection", "guardians", "me", "notifications"].map((key) =>
          client.invalidateQueries({ queryKey: [key] }),
        ),
      );
    },
  });
}

export { useChangeRequestDetail, useChangeActions } from "./usePhase7";
