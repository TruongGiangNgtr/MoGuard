import { useInfiniteQuery } from "@tanstack/react-query";
import { apiFetch } from "@/lib/api";
import { useAuth } from "./useAuth";
import type { TransactionCardProps } from "@/components/display/TransactionCard";
export interface TransactionsPage {
  items: (Omit<TransactionCardProps, "onClick"> & { id: string })[];
  nextBefore: string | null;
}
export function useTransactions() {
  const { token } = useAuth();
  return useInfiniteQuery({
    queryKey: ["transactions"],
    enabled: !!token,
    initialPageParam: null as string | null,
    queryFn: ({ pageParam, signal }) =>
      apiFetch<TransactionsPage>(
        `/v1/me/transactions?limit=20${pageParam ? `&before=${encodeURIComponent(pageParam)}` : ""}`,
        { signal },
      ),
    getNextPageParam: (page) => page.nextBefore ?? undefined,
  });
}
