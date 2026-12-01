import { useQuery } from "@tanstack/react-query";
import { consoleEvaluation } from "@/lib/consoleApi";
export function useConsoleEvaluation() {
  return useQuery({
    queryKey: ["console-evaluation"],
    queryFn: ({ signal }) => consoleEvaluation(signal),
    retry: false,
  });
}
