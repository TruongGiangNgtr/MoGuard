import { useQuery } from "@tanstack/react-query";
import { chatCheckResult } from "@/lib/transferApi";
export function useChatCheckResult(id: string | null) {
  return useQuery({
    queryKey: ["chat-check", id],
    enabled: !!id,
    queryFn: ({ signal }) => chatCheckResult(id!, signal),
    refetchInterval: (q) =>
      !q.state.data || q.state.data.status === "PROCESSING" ? 1000 : false,
    retry: false,
    gcTime: 0,
  });
}
