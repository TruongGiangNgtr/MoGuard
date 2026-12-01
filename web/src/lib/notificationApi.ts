import { apiFetch } from "./api";
export interface Notification {
  notificationId: string;
  templateCode: string;
  createdAt: string;
  read: boolean;
  title: string;
  body: string;
  action: { type: string; refId: string } | null;
}
export interface NotificationFeed {
  serverTime: string;
  unreadCount: number;
  items: Notification[];
}
export function notificationPath(n: Notification) {
  const a = n.action;
  if (!a) return "/notifications";
  const id = encodeURIComponent(a.refId);
  return a.type === "GUARDIAN_REQUEST"
    ? `/guardian-requests/${id}`
    : a.type === "INVITATION"
      ? "/guardians"
      : a.type === "TRANSACTION"
        ? `/transfers/${id}/waiting`
        : a.type === "CHANGE_REQUEST"
          ? `/change-requests/${id}`
          : "/notifications";
}
export function mergeNotifications(
  old: NotificationFeed | undefined,
  next: NotificationFeed,
): NotificationFeed {
  const map = new Map(old?.items.map((n) => [n.notificationId, n]));
  next.items.forEach((n) => map.set(n.notificationId, n));
  return {
    ...next,
    items: [...map.values()].sort((a, b) =>
      b.createdAt.localeCompare(a.createdAt),
    ),
  };
}
export const notificationApi = {
  list: (since?: string, signal?: AbortSignal) =>
    apiFetch<NotificationFeed>(
      `/v1/notifications${since ? "?since=" + encodeURIComponent(since) : ""}`,
      { signal },
    ),
  read: (id: string) =>
    apiFetch<{ unreadCount: number }>(
      `/v1/notifications/${encodeURIComponent(id)}/read`,
      { method: "POST" },
    ),
};
