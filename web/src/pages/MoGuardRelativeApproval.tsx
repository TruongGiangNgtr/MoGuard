import { MarkScamButton } from "@/components/transfer/MarkScamButton";
import { useRef, useState } from "react";
import { useNavigate, useParams } from "react-router-dom";
import {
  MobileShell,
  PageHeader,
  MoneyAmount,
  StatusBadge,
} from "@/components";
import {
  useGuardianRequestDetail,
  useDecideGuardianRequest,
  useClock,
  remaining,
} from "@/hooks/useGuardianFlow";
import { ApiError, errorMessage } from "@/lib/api";
import { scenarioLabel, signalLabel } from "@/lib/labels";
export default function Route() {
  const { requestId = "" } = useParams();
  return <Approval key={requestId} id={requestId} />;
}
function Approval({ id }: { id: string }) {
  const nav = useNavigate();
  const q = useGuardianRequestDetail(id);
  const mutation = useDecideGuardianRequest();
  const now = useClock();
  const lock = useRef(false);
  const [blocked, setBlocked] = useState("");
  const [error, setError] = useState("");
  const d = q.data;
  const seconds = remaining(d?.waitUntil, now);
  const can = d?.status === "PENDING" && seconds > 0 && !blocked && !q.isError;
  async function decide(decision: "APPROVE" | "REJECT") {
    if (lock.current || !can) return;
    lock.current = true;
    setError("");
    try {
      await mutation.mutateAsync({ id, decision });
      setBlocked("Yêu cầu này đã được xử lý");
    } catch (e) {
      if (e instanceof ApiError && e.code === "REQUEST_ALREADY_DECIDED")
        setBlocked(
          `Yêu cầu này đã được xử lý bởi ${(e.details as { decidedByName?: string })?.decidedByName ?? "người thân khác"}`,
        );
      else if (e instanceof ApiError && e.code === "REQUEST_EXPIRED")
        setBlocked("Yêu cầu này đã hết hạn");
      else setError(errorMessage(e));
      void q.refetch();
    } finally {
      lock.current = false;
    }
  }
  return (
    <MobileShell
      header={
        <PageHeader
          title="Yêu cầu xác nhận"
          onBack={() => nav("/notifications")}
          rightSlot={
            d ? (
              <span className="tnum text-sm">
                Còn {Math.floor(seconds / 60)}:
                {String(seconds % 60).padStart(2, "0")}
              </span>
            ) : undefined
          }
        />
      }
      footer={
        can ? (
          <div className="grid grid-cols-2 gap-3 p-4">
            <button
              className="mg-button pressable bg-red-600 text-white"
              disabled={mutation.isPending}
              data-testid="guardian-reject"
              onClick={() => void decide("REJECT")}
            >
              Từ chối (Hủy giao dịch)
            </button>
            <button
              className="mg-button mg-primary pressable"
              disabled={mutation.isPending}
              data-testid="guardian-approve"
              onClick={() => void decide("APPROVE")}
            >
              Duyệt giao dịch
            </button>
          </div>
        ) : undefined
      }
    >
      <div className="space-y-4 p-4">
        {q.isPending && <p role="status">Đang tải yêu cầu…</p>}
        {q.isError && (
          <div role="alert">
            {q.error instanceof ApiError && q.error.status === 403
              ? "Bạn không có quyền xem yêu cầu xác nhận này"
              : errorMessage(q.error)}
            <button
              className="mg-button mg-secondary pressable"
              onClick={() => void q.refetch()}
            >
              Thử lại
            </button>
          </div>
        )}
        {d && !q.isError && (
          <>
            <p className="rounded-2xl bg-orange-100 p-4 text-orange-900">
              {d.protectedUser.name} ({d.protectedUser.phone}) đang thực hiện
              giao dịch rủi ro cao. Hãy gọi điện trực tiếp để xác nhận trước khi
              duyệt.
            </p>
            <section className="transfer-card space-y-3">
              <MoneyAmount amount={d.amount} />
              <p className="font-bold">{d.recipient.displayName}</p>
              <p>
                {d.recipient.bankCode}{" "}
                {d.recipient.maskedAccount
                  ? `· •••• ${d.recipient.maskedAccount.slice(-4)}`
                  : ""}
              </p>
              <StatusBadge
                variant="demo"
                label={
                  d.recipient.familiarity === "FAMILIAR"
                    ? "Người nhận quen thuộc"
                    : d.recipient.familiarity === "PREVIOUS"
                      ? "Đã từng giao dịch"
                      : "Người nhận mới"
                }
              />
            </section>
            <section data-testid="guardian-reasons" className="transfer-card">
              <h2 className="font-bold">Lý do hệ thống cảnh báo</h2>
              <ul className="mt-2 list-disc space-y-1 pl-5">
                {d.reasons.map((reason, i) => (
                  <li key={i} className="break-words">
                    {reason}
                  </li>
                ))}
              </ul>
            </section>
            {d.aiHold && (
              <p className="text-orange-900">
                Giao dịch đang được tạm giữ, cần người thân duyệt.
              </p>
            )}
            {d.aiSummary && (
              <section data-testid="guardian-ai-summary" className="transfer-card">
                <h2 className="font-bold">Tóm tắt AI</h2>
                <p className="mt-2">{d.aiSummary.summary}</p>
                {scenarioLabel(d.aiSummary.scenarioType) && (
                  <p className="mt-3">
                    <span className="font-semibold">Loại lừa đảo: </span>
                    {scenarioLabel(d.aiSummary.scenarioType)}
                  </p>
                )}
                {d.aiSummary.signals.length > 0 && (
                  <>
                    <h3 className="mt-3 font-semibold">Dấu hiệu</h3>
                    <ul className="mt-1 space-y-2">
                      {d.aiSummary.signals.map((s, i) => (
                        <li key={i} className="break-words">
                          <span className="font-semibold">
                            {signalLabel(s.type)}:
                          </span>{" "}
                          <i>“{s.quote}”</i>
                        </li>
                      ))}
                    </ul>
                  </>
                )}
              </section>
            )}
            {d.chatSignals.length > 0 && (
              <section className="transfer-card">
                <h2 className="font-bold">
                  Dấu hiệu AI phát hiện trong đoạn chat
                </h2>
                <ul className="mt-2 space-y-2">
                  {d.chatSignals.map((s, i) => (
                    <li key={i} className="break-words">
                      <span className="font-semibold">
                        {signalLabel(s.type)}:
                      </span>{" "}
                      <i>“{s.quote}”</i>
                    </li>
                  ))}
                </ul>
                <p className="mt-3 text-sm text-slate-500">
                  Ảnh gốc đã được xóa để bảo vệ quyền riêng tư
                </p>
              </section>
            )}
            {d.transactionStatus === "COMPLETED" && d.transactionId && (
              <MarkScamButton
                key={d.transactionId}
                id={d.transactionId}
                marked={d.isScam}
              />
            )}
            {!can && (
              <p
                data-testid="guardian-request-status"
                role="status"
                className="rounded-xl bg-slate-100 p-4"
              >
                {["APPROVED", "REJECTED"].includes(d.status)
                  ? `Yêu cầu này đã được xử lý bởi ${d.decidedByName ?? "người thân"}`
                  : blocked || "Yêu cầu này đã hết hạn"}
              </p>
            )}
          </>
        )}
        {error && (
          <p role="alert" className="text-red-800">
            {error}
          </p>
        )}
      </div>
    </MobileShell>
  );
}
