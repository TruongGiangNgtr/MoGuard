import { useEffect, useRef } from "react";
import { useQuery, useQueryClient, useMutation } from "@tanstack/react-query";
import { useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { useAuth } from "./useAuth";
import { useConfig } from "./useConfig";
import {
  notificationApi,
  notificationPath,
  mergeNotifications,
  type NotificationFeed,
} from "@/lib/notificationApi";
export function useNotifications(poll = false) {
  const { token } = useAuth();
  const config = useConfig();
  const client = useQueryClient();
  return useQuery({
    queryKey: ["notifications", token],
    enabled: !!token,
    queryFn: async ({ signal }) => {
      const old = client.getQueryData<NotificationFeed>([
        "notifications",
        token,
      ]);
      const next = await notificationApi.list(old?.serverTime, signal);
      return mergeNotifications(old, next);
    },
    refetchInterval: poll
      ? (config.data?.notificationPollSeconds ?? 3) * 1000
      : false,
    staleTime: Infinity,
  });
}
export function NotificationPolling() {
  const { token } = useAuth();
  const q = useNotifications(true);
  const nav = useNavigate();
  const seen = useRef<{ token: string | null; ids: Set<string> } | null>(null);
  useEffect(() => {
    if (!q.data) return;
    const initial = !seen.current || seen.current.token !== token;
    const ids = initial ? new Set<string>() : seen.current!.ids;
    for (const n of q.data.items) {
      if (!initial && !ids.has(n.notificationId) && !n.read)
        toast(n.title, {
          id: n.notificationId,
          action: { label: "Xem", onClick: () => nav(notificationPath(n)) },
        });
      ids.add(n.notificationId);
    }
    seen.current = { token, ids };
  }, [q.data, token, nav]);
  return null;
}
export function useMarkNotificationRead() {
  const { token } = useAuth();
  const client = useQueryClient();
  return useMutation({
    mutationFn: notificationApi.read,
    retry: false,
    onSuccess: async (result, id) => {
      await client.cancelQueries({ queryKey: ["notifications", token] });
      client.setQueryData<NotificationFeed>(["notifications", token], (old) =>
        old
          ? {
              ...old,
              unreadCount: result.unreadCount,
              items: old.items.map((n) =>
                n.notificationId === id ? { ...n, read: true } : n,
              ),
            }
          : old,
      );
      void client.invalidateQueries({ queryKey: ["me"] });
    },
  });
}
