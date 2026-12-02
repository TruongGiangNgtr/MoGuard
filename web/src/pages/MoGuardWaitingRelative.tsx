import { useEffect, useRef, useState } from "react";
import { useNavigate, useParams } from "react-router-dom";
import { useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import {
  MobileShell,
  PageHeader,
  CountdownRing,
  GuardianCard,
  MoneyAmount,
  StatusBadge,
  PinDrawer,
} from "@/components";
import {
  useTransactionDetail,
  useClock,
  remaining,
  terminal,
  useSelfConfirmTransaction,
  useResendGuardianRequest,
} from "@/hooks/useGuardianFlow";
import { useConfig } from "@/hooks/useConfig";
import { transferApi } from "@/lib/transferApi";
import { ApiError, errorMessage } from "@/lib/api";
import { formatVnDateTime } from "@/lib/format";
export default function Route() {
  const { id = "" } = useParams();
  return <Waiting key={id} id={id} />;
}
function RoundCountdown({
  until,
  demoSeconds,
}: {
  until: string;
  demoSeconds?: number;
}) {
  const now = useClock();
  const [total] = useState(
    () => demoSeconds ?? Math.max(1, remaining(until, Date.now())),
  );
  return (
    <CountdownRing
      remainingSeconds={remaining(until, now)}
      totalSeconds={total}
    />
  );
}
function Waiting({ id }: { id: string }) {
  const q = useTransactionDetail(id);
  const config = useConfig().data;
  const nav = useNavigate();
  const client = useQueryClient();
  const now = useClock();
  const tx = q.data;
  const r = tx?.guardianRequest;
  const [ack, setAck] = useState(false);
  const [open, setOpen] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [revision, setRevision] = useState(0);
  const lock = useRef(false);
  const attempt = useRef<{
    key: string;
    pin: string | null;
    self: boolean;
  } | null>(null);
  const self = useSelfConfirmTransaction();
  const resend = useResendGuardianRequest();
  const seconds = remaining(r?.waitUntil, now);
  const approved =
    tx?.status === "APPROVED" && remaining(r?.approvalExpiresAt, now) > 0;
  const available =
    tx?.status === "SELF_CONFIRM_AVAILABLE" &&
    remaining(r?.selfConfirmDeadline, now) > 0;
  useEffect(() => {
    if (tx?.status === "COMPLETED")
      nav(`/transfers/${encodeURIComponent(id)}/success`, { replace: true });
  }, [tx?.status, id, nav]);
  async function run(fn: () => Promise<unknown>) {
    if (lock.current) return;
    lock.current = true;
    setBusy(true);
    setError("");
    try {
      await fn();
    } catch (e) {
      setError(errorMessage(e));
      toast.error(errorMessage(e));
      void q.refetch();
    } finally {
      lock.current = false;
      setBusy(false);
    }
  }
  function start(isSelf: boolean) {
    attempt.current ??= { key: crypto.randomUUID(), pin: null, self: isSelf };
    setOpen(true);
  }
  async function confirm(pin: string) {
    await run(async () => {
      const a = attempt.current;
      if (!a) return;
      if (!a.pin && (a.self ? !available || !ack || tx?.aiHold : !approved)) {
        setOpen(false);
        attempt.current = null;
        throw new Error("Giao dịch không còn đủ điều kiện xác nhận.");
      }
      if (a.pin && a.pin !== pin) {
        setRevision((v) => v + 1);
        throw new Error(
          "Hãy nhập lại cùng PIN để thử lại yêu cầu chưa rõ kết quả.",
        );
      }
      a.pin = pin;
      try {
        const result = a.self
          ? await self.mutateAsync({ id, pin, key: a.key })
          : await transferApi.confirm(id, pin, a.key);
        if (result.status !== "COMPLETED")
          throw new Error("Chưa xác nhận được kết quả giao dịch.");
        setOpen(false);
        attempt.current = null;
        void client.invalidateQueries({ queryKey: ["me"] });
        void client.invalidateQueries({ queryKey: ["transactions"] });
        nav(`/transfers/${encodeURIComponent(id)}/success`, { replace: true });
      } catch (e) {
        setRevision((v) => v + 1);
        if (e instanceof ApiError && e.code === "INVALID_PIN") {
          a.pin = null;
          a.key = crypto.randomUUID();
        }
        if (
          e instanceof ApiError &&
          ["APPROVAL_EXPIRED", "INVALID_STATE", "AI_HOLD_ACTIVE"].includes(
            e.code,
          )
        ) {
          setOpen(false);
          attempt.current = null;
        }
        throw e;
      }
    });
  }
  return (
    <MobileShell
      header={
        <PageHeader
          title="Chờ người thân xác nhận"
          onBack={() => nav("/")}
          rightSlot={
            config?.demoMode ? (
              <StatusBadge
                variant="demo"
                label={`DEMO: ${config.effectiveGuardianWaitSeconds} giây`}
              />
            ) : undefined
          }
        />
      }
      footer={
        tx && !terminal(tx.status) ? (
          <div className="space-y-3 p-4">
            {approved && (
              <button
                className="mg-button mg-primary pressable w-full"
                disabled={busy}
                data-testid="waiting-pay-now"
                onClick={() => start(false)}
              >
                Chuyển ngay (Nhập PIN)
              </button>
            )}
            {available && (
              <>
                <button
                  className="mg-button mg-primary pressable w-full"
                  disabled={busy}
                  data-testid="waiting-resend"
                  onClick={() =>
                    void run(async () => {
                      await resend.mutateAsync(id);
                      setAck(false);
                      attempt.current = null;
                      toast.success(
                        "Đã gửi lại yêu cầu xác nhận tới người thân",
                      );
                    })
                  }
                >
                  Gửi lại cho người thân
                </button>
                {!tx.aiHold && (
                  <>
                    <label className="flex gap-2 text-sm">
                      <input
                        type="checkbox"
                        data-testid="waiting-self-confirm-ack"
                        checked={ack}
                        onChange={(e) => setAck(e.target.checked)}
                      />
                      Tôi hiểu rủi ro và tự chịu trách nhiệm với giao dịch này
                    </label>
                    <button
                      className="mg-button mg-secondary pressable w-full"
                      disabled={busy || !ack}
                      data-testid="waiting-self-confirm"
                      onClick={() => start(true)}
                    >
                      Tự xác nhận giao dịch
                    </button>
                  </>
                )}
              </>
            )}
            <button
              className="mg-button mg-secondary pressable w-full"
              disabled={busy}
              data-testid="waiting-cancel"
              onClick={() =>
                void run(async () => {
                  await transferApi.cancel(id);
                  void client.invalidateQueries({ queryKey: ["me"] });
                  toast.success(
                    "Đã hủy giao dịch và rút lại yêu cầu gửi người thân",
                  );
                  nav("/");
                })
              }
            >
              Hủy giao dịch
            </button>
          </div>
        ) : undefined
      }
    >
      <div
        data-testid="waiting-state"
        data-status={tx?.status}
        data-ai-hold={tx ? (tx.aiHold ? "true" : "false") : undefined}
        className="space-y-4 p-4"
      >
        {q.isPending && <p role="status">Đang tải giao dịch…</p>}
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
        {tx && (
          <>
            <section className="transfer-card space-y-3">
              <MoneyAmount amount={tx.amount} />
              <p className="font-bold">{tx.recipient.displayName}</p>
              <p>{tx.note}</p>
            </section>
            {tx.aiHold && (
              <p className="rounded-xl bg-orange-100 p-4 text-orange-900">
                Giao dịch đang tạm giữ, chỉ đi được khi người thân duyệt. Bạn có
                thể gửi lại yêu cầu hoặc hủy giao dịch.
              </p>
            )}
            {tx.aiHoldCarryOver && (
              <p data-testid="waiting-hold-times" className="tnum text-sm">
                AI nhận ra dấu hiệu lúc{" "}
                {formatVnDateTime(tx.aiHoldCarryOver.detectedAt)}. Tạm giữ đến{" "}
                {formatVnDateTime(tx.aiHoldCarryOver.holdUntil)}.
              </p>
            )}
            {tx.reasons?.map((reason, i) => (
              <p key={i} className="text-sm">
                {reason}
              </p>
            ))}
            {tx.status === "GUARDIAN_PENDING" && (
              <section
                data-testid="waiting-countdown"
                className="transfer-card flex flex-col items-center gap-3"
              >
                {r && (
                  <RoundCountdown
                    key={r.requestId}
                    until={r.waitUntil}
                    demoSeconds={
                      config?.demoMode
                        ? config.effectiveGuardianWaitSeconds
                        : undefined
                    }
                  />
                )}
                <p className="tnum">
                  Mốc chờ muộn nhất: {r && formatVnDateTime(r.waitUntil)}
                </p>
                <p className="text-sm">
                  {config?.demoMode
                    ? `Nhắc người thân sau ${config.effectiveReminderSeconds} giây`
                    : "Nhắc người thân ở giữa khoảng chờ"}
                </p>
                {seconds === 0 && (
                  <p>Đang cập nhật kết quả hết thời gian chờ…</p>
                )}
              </section>
            )}
            {tx.status === "APPROVED" && (
              <section className="rounded-2xl bg-green-100 p-4 text-green-800">
                <h2 className="font-bold">
                  Người thân {r?.decidedBy} đã duyệt giao dịch
                </h2>
                <p className="tnum">
                  Hiệu lực đến:{" "}
                  {r?.approvalExpiresAt &&
                    formatVnDateTime(r.approvalExpiresAt)}
                </p>
                {!approved && (
                  <p>Đã hết thời hạn nhập PIN. Đang cập nhật trạng thái…</p>
                )}
              </section>
            )}
            {tx.status === "SELF_CONFIRM_AVAILABLE" && (
              <section className="transfer-card space-y-3">
                <h2 className="font-bold">
                  Đã hết thời gian chờ, chưa có phản hồi
                </h2>
                <CountdownRing remainingSeconds={0} totalSeconds={1} />
                <p className="tnum">
                  Hạn chót:{" "}
                  {r?.selfConfirmDeadline &&
                    formatVnDateTime(r.selfConfirmDeadline)}
                </p>
              </section>
            )}
            {r?.targets.map((t, i) => (
              <div key={`${r.requestId}-${i}`}>
                <GuardianCard
                  name={t.name}
                  relationshipLabel={t.relationLabel ?? undefined}
                  status={
                    tx.status === "SELF_CONFIRM_AVAILABLE"
                      ? "NO_RESPONSE"
                      : tx.status === "APPROVED" && t.name === r.decidedBy
                        ? "APPROVED"
                        : "WAITING"
                  }
                  rightSlot={
                    t.seen ? <span className="text-xs">Đã xem</span> : undefined
                  }
                />
                {t.deliveryStatus === "FAILED" && (
                  <p className="text-sm text-orange-800">
                    Chưa gửi được thông báo đến {t.name}
                  </p>
                )}
              </div>
            ))}
            {tx.status === "CANCELLED" && (
              <section className="transfer-card space-y-3">
                <p>
                  {r?.status === "REJECTED"
                    ? `Người thân ${r.decidedBy ?? ""} đã từ chối. Giao dịch đã bị hủy`
                    : "Giao dịch đã bị hủy"}
                </p>
                <button
                  className="mg-button mg-primary pressable"
                  onClick={() => nav("/transfer")}
                >
                  Tạo giao dịch mới
                </button>
              </section>
            )}
            {tx.status === "EXPIRED" && (
              <section className="transfer-card">
                <p>Giao dịch đã hết hiệu lực do quá thời hạn xác nhận</p>
                <button
                  className="mg-button mg-primary pressable"
                  onClick={() => nav("/")}
                >
                  Về trang chủ
                </button>
              </section>
            )}
          </>
        )}
        {error && (
          <p role="alert" className="text-red-800">
            {error}
          </p>
        )}
      </div>
      <PinDrawer
        key={revision}
        open={open}
        onOpenChange={(v) => {
          if (!busy) setOpen(v);
        }}
        amount={tx?.amount}
        error={error}
        isSubmitting={busy}
        onComplete={(pin) => void confirm(pin)}
      />
    </MobileShell>
  );
}
