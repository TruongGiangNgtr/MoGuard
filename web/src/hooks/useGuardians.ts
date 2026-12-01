import { useQuery, useMutation, useQueryClient } from "@tanstack/react-query";
import { guardianApi, type GuardianAction } from "@/lib/guardianApi";
import { useAuth } from "./useAuth";
import { useConfig } from "./useConfig";
export function useGuardians() {
  const { token } = useAuth();
  const config = useConfig();
  return useQuery({
    queryKey: ["guardians"],
    enabled: !!token,
    queryFn: ({ signal }) => guardianApi.list(signal),
    refetchInterval: config.data?.notificationPollSeconds
      ? config.data.notificationPollSeconds * 1000
      : false,
  });
}
export function useGuardianActions() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (
      input:
        | { action: "invite"; phone: string; relationLabel: string | null }
        | { action: GuardianAction; id: string },
    ) =>
      input.action === "invite"
        ? guardianApi.invite({
            phone: input.phone,
            relationLabel: input.relationLabel,
          })
        : guardianApi.action(input.id, input.action),
    retry: false,
    onSuccess: async () => {
      await Promise.all(
        ["guardians", "protection", "me"].map((key) =>
          client.invalidateQueries({ queryKey: [key] }),
        ),
      );
    },
  });
}

export {
  useGuardianRequestDetail,
  useDecideGuardianRequest,
} from "./useGuardianFlow";

export { useChangeActions } from "./usePhase7";
