import { ShieldAlert } from "lucide-react";
import type { RiskDecision, ChatSignal } from "@/types/moguard";
export interface RiskPreviewCardProps {
  decision: RiskDecision;
  redWarning?: boolean;
  reasons: string[];
  hint?: string | null;
  chatSignals?: ChatSignal[];
  chatSummary?: string | null;
  isLoading?: boolean;
}
const labels: Record<string, string> = {
  AUTHORITY_IMPERSONATION: "Giả danh cơ quan",
  URGENCY: "Hối thúc chuyển tiền",
  SECRECY: "Yêu cầu giữ bí mật",
  SAFE_ACCOUNT: "Tài khoản tạm giữ",
  UPFRONT_PAYMENT: "Yêu cầu nạp tiền trước",
  INVESTMENT_PROMISE: "Hứa lợi nhuận",
  CREDENTIAL_REQUEST: "Yêu cầu thông tin bảo mật",
  OTHER: "Dấu hiệu khác",
};
export function RiskPreviewCard({
  decision,
  redWarning,
  reasons,
  hint,
  chatSignals = [],
  chatSummary,
  isLoading,
}: RiskPreviewCardProps) {
  if (isLoading)
    return (
      <div
        role="status"
        data-testid="risk-preview-loading"
        aria-label="Đang kiểm tra giao dịch"
        className="mg-risk min-h-28 rounded-2xl border border-[var(--border-default)] bg-white p-4"
      >
        <div className="mg-pulse h-4 w-2/3 rounded bg-slate-200" />
        <div className="mt-3 h-3 w-full rounded bg-slate-100" />
      </div>
    );
  if (decision === "ALLOW" && !redWarning && !chatSignals.length) return null;
  const title = redWarning
    ? "Đoạn hội thoại có dấu hiệu lừa đảo"
    : {
        ALLOW: "Kết quả kiểm tra đoạn chat",
        WARN: "Lưu ý trước khi chuyển tiền",
        AI_VERIFY: "Cần AI xác minh",
        GUARDIAN_REQUIRED: "Cần người thân xác nhận",
      }[decision];
  return (
    <section
      role="status"
      data-testid="risk-preview"
      data-decision={decision}
      data-red-warning={redWarning ? "true" : "false"}
      className={`mg-risk rounded-2xl border p-4 ${redWarning ? "mg-danger" : decision === "WARN" ? "mg-warn" : decision === "ALLOW" ? "mg-info" : "mg-high"}`}
    >
      <div className="flex items-start gap-2">
        <ShieldAlert
          aria-hidden="true"
          className="shrink-0"
          strokeWidth={1.8}
        />
        <h2 className="font-bold">{title}</h2>
      </div>
      <div className="mt-2 text-sm">
        {reasons.slice(0, 2).map((reason, i) => (
          <p key={i} className="break-words">
            {reason}
          </p>
        ))}
        {decision === "WARN" && (
          <p className="mt-2">
            Hãy cân nhắc kỹ. Bạn tự chịu trách nhiệm với giao dịch này.
          </p>
        )}
      </div>
      {chatSignals.map((signal, i) => (
        <div key={i} className="mt-3 text-sm">
          <p className="font-semibold">
            {labels[signal.type] ?? "Dấu hiệu cần lưu ý"}
          </p>
          <blockquote className="break-words italic">
            “{signal.quote.slice(0, 120)}”
          </blockquote>
        </div>
      ))}
      {chatSummary && <p className="mt-2 text-sm">{chatSummary}</p>}
      {(hint || redWarning) && (
        <p className="mt-3 border-t border-current/20 pt-2 text-sm">
          {hint ?? "Hãy dừng lại và kiểm tra thông tin trước khi chuyển tiền."}
        </p>
      )}
    </section>
  );
}
