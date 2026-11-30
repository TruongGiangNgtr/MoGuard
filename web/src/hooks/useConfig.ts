import { useQuery } from "@tanstack/react-query";
import { apiFetch } from "@/lib/api";
import type { AppConfig } from "@/api/config";
export function useConfig() {
  return useQuery({
    queryKey: ["config"],
    queryFn: ({ signal }) =>
      apiFetch<AppConfig>("/v1/config", { signal, anonymous: true }),
    staleTime: 30 * 60 * 1000,
  });
}
