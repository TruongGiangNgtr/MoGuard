import { useRef, useState } from "react";
import { useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { MobileShell, PageHeader, StatusBadge } from "@/components";
import {
  useNotifications,
  useMarkNotificationRead,
} from "@/hooks/useNotifications";
import { useGuardianActions, useGuardians } from "@/hooks/useGuardians";
import { notificationPath, type Notification } from "@/lib/notificationApi";
import { formatVnDateTime } from "@/lib/format";
import { errorMessage } from "@/lib/api";
export default function NotificationsPage() {
  const q = useNotifications();
  const read = useMarkNotificationRead();
  const guardians = useGuardians();
  const actions = useGuardianActions();
  const nav = useNavigate();
  const lock = useRef(false);
  const [done, setDone] = useState<string[]>([]);
  function open(n: Notification) {
    if (!n.read)
      read.mutate(n.notificationId, {
        onError: (e) => toast.error(errorMessage(e)),
      });
    nav(notificationPath(n));
  }
  async function reply(n: Notification, action: "accept" | "decline") {
    if (lock.current || !n.action) return;
    lock.current = true;
    try {
      await actions.mutateAsync({ action, id: n.action.refId });
      setDone((old) => [...old, n.action!.refId]);
      await read.mutateAsync(n.notificationId);
      toast.success(
        action === "accept"
          ? "Đã chấp nhận làm người thân bảo vệ"
          : "Đã từ chối lời mời",
      );
    } catch (e) {
      toast.error(errorMessage(e));
    } finally {
      lock.current = false;
    }
  }
  return (
    <MobileShell
      header={
        <PageHeader
          title="Thông báo"
          onBack={() => nav("/")}
          rightSlot={
            <StatusBadge
              variant="demo"
              label={`${q.data?.unreadCount ?? 0} chưa đọc`}
            />
          }
        />
      }
    >
      <div className="space-y-3 p-4">
        {q.isPending && <p role="status">Đang tải thông báo…</p>}
        {q.isError && (
          <div role="alert">
            {errorMessage(q.error)}
            <button
              className="mg-button mg-secondary pressable"
              onClick={() => void q.refetch()}
            >
              Thử lại
            </button>
          </div>
        )}
        {q.data?.items.length === 0 && <p>Chưa có thông báo.</p>}
        {q.data?.items.map((n) => (
          <article
            data-testid="notification-item"
            data-template={n.templateCode}
            key={n.notificationId}
            className={`rounded-2xl border border-slate-200 p-4 ${n.read ? "bg-white" : "bg-[#F8FBFF]"}`}
          >
            <button
              className="pressable w-full text-left"
              onClick={() => open(n)}
            >
              <h2 className="font-bold">
                {!n.read && (
                  <span
                    aria-label="Chưa đọc"
                    className="mr-2 inline-block size-2 rounded-full bg-blue-600"
                  />
                )}
                {n.title}
              </h2>
              <p className="mt-2 whitespace-pre-wrap text-sm">{n.body}</p>
              <time className="mt-2 block text-xs text-slate-500 tnum">
                {formatVnDateTime(n.createdAt)}
              </time>
            </button>
            {n.templateCode === "N11" &&
              n.action?.type === "INVITATION" &&
              !done.includes(n.action.refId) &&
              guardians.data?.invitationsReceived.some(
                (g) => g.linkId === n.action?.refId,
              ) && (
                <div className="mt-3 grid grid-cols-2 gap-2">
                  <button
                    className="mg-button mg-secondary pressable"
                    disabled={actions.isPending}
                    data-testid="invitation-decline"
                    onClick={() => void reply(n, "decline")}
                  >
                    Từ chối
                  </button>
                  <button
                    className="mg-button mg-primary pressable"
                    disabled={actions.isPending}
                    data-testid="invitation-accept"
                    onClick={() => void reply(n, "accept")}
                  >
                    Chấp nhận
                  </button>
                </div>
              )}
            {n.templateCode === "N06" &&
              n.action?.type === "GUARDIAN_REQUEST" && (
                <button
                  data-testid="notification-open-request"
                  className="mg-button mg-secondary pressable mt-3"
                  onClick={() => open(n)}
                >
                  Xem & Duyệt ngay →
                </button>
              )}
          </article>
        ))}
      </div>
    </MobileShell>
  );
}
