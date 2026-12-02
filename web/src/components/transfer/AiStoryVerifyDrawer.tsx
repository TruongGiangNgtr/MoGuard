import { useRef, useState } from "react";
import {
  Lock,
  ShieldAlert,
  ShieldCheck,
  ShieldQuestionMark,
} from "lucide-react";
import { emphasizeNumbers } from "@/lib/emphasize";
import { DrawerFrame } from "./DrawerFrame";
import {
  startVerification,
  submitVerificationStory,
  transferApi,
  type StoryResult,
} from "@/lib/transferApi";
import { ApiError, errorMessage } from "@/lib/api";
import type { VerifyPurpose, VerifyQuestion } from "@/types/moguard";
import type { AppConfig } from "@/api/config";
const purposes: Record<VerifyPurpose, string> = {
  GOODS: "Trả tiền hàng",
  FAMILY: "Gửi người thân",
  DEPOSIT_SERVICE: "Đặt cọc / thanh toán dịch vụ",
  INVESTMENT: "Đầu tư",
  GOVERNMENT: "Nộp tiền cho cơ quan nhà nước",
  ONLINE_JOB: "Việc làm online",
  OTHER: "Khác",
};
export function AiStoryVerifyDrawer({
  id,
  open,
  config,
  onOpenChat,
  onCancel,
  onResult,
}: {
  id: string;
  open: boolean;
  config: AppConfig;
  onOpenChat: () => void;
  onCancel: () => Promise<void>;
  onResult: (r: StoryResult) => void;
}) {
  const [purpose, setPurpose] = useState<VerifyPurpose | null>(null);
  const [prompts, setPrompts] = useState<VerifyQuestion[]>([]);
  const [remaining, setRemaining] = useState<number | null>(null);
  const [text, setText] = useState("");
  const [files, setFiles] = useState<File[]>([]);
  const [consent, setConsent] = useState(false);
  const [confirm, setConfirm] = useState(false);
  const [busy, setBusy] = useState(false);
  const [sent, setSent] = useState(false);
  const [uncertain, setUncertain] = useState(false);
  const [error, setError] = useState("");
  const [result, setResult] = useState<StoryResult | null>(null);
  const lock = useRef(false);
  const cancelled = useRef(false);
  const readyConfig =
    config.storyMaxChars !== undefined &&
    config.storyMinChars !== undefined &&
    config.storyWaitSeconds !== undefined;
  const valid =
    !!purpose &&
    (text.trim().length > 0 || files.length > 0) &&
    text.length <= (config.storyMaxChars ?? 0) &&
    consent &&
    !sent &&
    !busy;
  async function select(p: VerifyPurpose) {
    if (lock.current || sent) return;
    lock.current = true;
    setBusy(true);
    setError("");
    setPrompts([]);
    setPurpose(null);
    try {
      const r = await startVerification(id, p);
      if (cancelled.current) return;
      if (!Array.isArray(r.prompts))
        throw new Error(
          "Backend chưa trả câu hỏi gợi ý theo hợp đồng kể chuyện mới.",
        );
      setPurpose(p);
      setPrompts(r.prompts);
      setRemaining(r.remainingToday);
    } catch (e) {
      setError(
        e instanceof ApiError && e.status === 404
          ? "Backend chưa cung cấp API xác minh kể chuyện."
          : errorMessage(e),
      );
    } finally {
      lock.current = false;
      setBusy(false);
    }
  }
  async function cancel() {
    if (cancelled.current) return;
    cancelled.current = true;
    try {
      await onCancel();
    } catch (e) {
      cancelled.current = false;
      setError(errorMessage(e));
    }
  }
  async function submit() {
    if (lock.current || !valid) return;
    lock.current = true;
    setBusy(true);
    setSent(true);
    setConfirm(false);
    setError("");
    const payload = { text, images: files, consent: true as const };
    setText("");
    setFiles([]);
    setConsent(false);
    try {
      const r = await submitVerificationStory(id, payload);
      if (cancelled.current) return;
      setResult(r);
    } catch (e) {
      if (cancelled.current) return;
      setError(errorMessage(e));
      setUncertain(true);
    } finally {
      lock.current = false;
      setBusy(false);
    }
  }
  async function recover() {
    if (lock.current) return;
    lock.current = true;
    setBusy(true);
    try {
      const tx = await transferApi.detail(id);
      if (cancelled.current) return;
      if (tx.status === "DRAFT" || tx.status === "GUARDIAN_PENDING") {
        onResult({
          verdict: tx.verification?.verdict as StoryResult["verdict"],
          verdictSource: "",
          scenarioType: "",
          signals: [],
          outcome: tx.status === "DRAFT" ? "WARN" : "GUARDIAN_REQUIRED",
          aiHold: !!tx.aiHold,
          redWarning: !!tx.redWarning,
          status: tx.status,
          reasons: tx.reasons ?? [],
          nextAction:
            tx.status === "DRAFT" ? "CONFIRM_WARNING" : "WAIT_GUARDIAN",
          guardianRequest: tx.guardianRequest,
        });
      } else
        setError(
          "Chưa lấy được kết luận. Hãy kiểm tra lại trạng thái hoặc hủy giao dịch; không gửi lại câu chuyện.",
        );
    } catch (e) {
      setError(errorMessage(e));
    } finally {
      lock.current = false;
      setBusy(false);
    }
  }
  return (
    <DrawerFrame
      open={open}
      onOpenChange={(o) => {
        if (!o) void cancel();
      }}
      testId="story-drawer"
      title="Kể lại để AI cùng kiểm tra"
      description="Chọn mục đích và kể rõ tình huống chuyển tiền của bạn."
      height="90dvh"
      footer={
        <div className="grid grid-cols-2 gap-3">
          <button
            data-testid="story-cancel"
            className="mg-button mg-secondary pressable"
            onClick={() => void cancel()}
          >
            Hủy giao dịch
          </button>
          {result ? (
            <button
              className="mg-button mg-primary pressable"
              data-testid="story-result-continue"
              onClick={() => onResult(result)}
            >
              Tiếp tục
            </button>
          ) : uncertain ? (
            <button
              className="mg-button mg-primary pressable"
              disabled={busy}
              data-testid="story-recover"
              onClick={() => void recover()}
            >
              Kiểm tra trạng thái
            </button>
          ) : (
            <button
              className="mg-button mg-primary pressable"
              disabled={!valid || !readyConfig}
              data-testid="story-submit"
              onClick={() => setConfirm(true)}
            >
              {busy ? "Đang xử lý…" : "Gửi câu chuyện"}
            </button>
          )}
        </div>
      }
    >
      <div className="space-y-4">
        {!readyConfig && (
          <p role="alert">
            Backend chưa cung cấp cấu hình kể chuyện (storyMaxChars,
            storyMinChars, storyWaitSeconds). Chưa thể gửi xác minh.
          </p>
        )}
        {!sent && (
          <>
            <fieldset disabled={busy || !readyConfig}>
              <legend className="mb-3 font-bold">Mục đích chuyển tiền</legend>
              <div className="flex flex-wrap gap-2">
                {(Object.entries(purposes) as [VerifyPurpose, string][]).map(
                  ([key, label]) => (
                    <button
                      key={key}
                      className={`mg-button pressable ${purpose === key ? "mg-primary" : "mg-secondary"}`}
                      data-testid={`story-purpose-${key}`}
                      aria-pressed={purpose === key}
                      onClick={() => void select(key)}
                    >
                      {label}
                    </button>
                  ),
                )}
              </div>
            </fieldset>
            {busy && <p role="status">Đang chuẩn bị câu hỏi gợi ý…</p>}
            {prompts.length > 0 && (
              <section
                data-testid="story-prompts"
                className="rounded-xl bg-blue-50 p-3"
              >
                <h2 className="font-bold">Gợi ý để bạn dễ kể</h2>
                {prompts.map((p) => (
                  <p key={p.id} className="mt-2 text-sm">
                    {p.text}
                  </p>
                ))}
              </section>
            )}
            <label className="transfer-label">
              Câu chuyện của bạn
              <textarea
                data-testid="story-text"
                className="transfer-input min-h-40"
                disabled={busy || !purpose}
                maxLength={config.storyMaxChars}
                value={text}
                onChange={(e) => {
                  setText(e.target.value);
                  setConsent(false);
                }}
                placeholder="Ai bảo bạn chuyển tiền? Bạn biết người nhận qua đâu?"
              />
              <span className="text-xs tnum">
                {text.length} / {config.storyMaxChars ?? "…"} ký tự · Có thể
                dùng bàn phím để nói thành chữ.
              </span>
            </label>
            <label className="transfer-label">
              Ảnh đoạn chat (tùy chọn)
              <input
                type="file"
                multiple
                data-testid="story-images"
                accept="image/jpeg,image/png,image/webp"
                disabled={busy || !purpose}
                onChange={(e) => {
                  const next = Array.from(e.target.files ?? []);
                  e.target.value = "";
                  setConsent(false);
                  if (
                    next.length > config.chatMaxImages ||
                    next.some(
                      (f) =>
                        f.size > config.chatMaxImageBytes ||
                        !["image/jpeg", "image/png", "image/webp"].includes(
                          f.type,
                        ),
                    )
                  ) {
                    setError(
                      `Chọn tối đa ${config.chatMaxImages} ảnh JPEG, PNG, WebP, mỗi ảnh tối đa ${config.chatMaxImageBytes / 1048576} MB.`,
                    );
                    return;
                  }
                  setError("");
                  setFiles(next);
                }}
              />
            </label>
            {files.map((f, i) => (
              <div key={i} className="flex items-center gap-2">
                <span className="min-w-0 flex-1 break-words text-sm">
                  {f.name}
                </span>
                <button
                  className="mg-button mg-secondary pressable"
                  disabled={busy}
                  onClick={() => {
                    setFiles(files.filter((_, j) => j !== i));
                    setConsent(false);
                  }}
                >
                  Xóa
                </button>
              </div>
            ))}
            {text.trim().length > 0 &&
              !files.length &&
              text.trim().length < (config.storyMinChars ?? 0) && (
                <p className="text-sm text-orange-900">
                  Câu chuyện dưới {config.storyMinChars} ký tự sẽ được xử lý là
                  chưa rõ tình huống (UNCERTAIN).
                </p>
              )}
            {remaining !== null && (
              <p data-testid="story-remaining" className="text-sm tnum">
                Còn {remaining} lượt AI hôm nay. Hết lượt, hệ thống sẽ chuyển
                sang kết luận chưa rõ tình huống.
              </p>
            )}
            <label className="flex gap-3 text-sm">
              <input
                type="checkbox"
                data-testid="story-consent"
                checked={consent}
                disabled={busy}
                onChange={(e) => setConsent(e.target.checked)}
              />
              Tôi đồng ý cho AI đọc nội dung này. Ảnh và chữ gốc được xóa sau xử
              lý, chỉ giữ dấu hiệu, câu trích và tóm tắt.
            </label>
            <button
              className="mg-button mg-secondary pressable w-full"
              disabled={busy}
              data-testid="story-open-chat"
              onClick={onOpenChat}
            >
              Gửi thêm đoạn chat để AI kiểm tra
            </button>
          </>
        )}
        {sent && busy && (
          <p role="status">
            AI đang đọc câu chuyện, tối đa {config.storyWaitSeconds} giây ở dịch
            vụ xác minh…
          </p>
        )}
        {result && (
          <section
            data-testid="story-result"
            data-verdict={result.verdict}
            data-ai-hold={result.aiHold ? "true" : "false"}
            className={`mg-risk mg-alert ${result.verdict === "SCAM_LIKELY" ? "mg-danger" : result.verdict === "PLAUSIBLE" ? "mg-warn" : "mg-high"}`}
          >
            <div className="mg-alert-head">
              <span className="mg-alert-icon" aria-hidden="true">
                {result.verdict === "SCAM_LIKELY" ? (
                  <ShieldAlert size={18} strokeWidth={2.2} />
                ) : result.verdict === "PLAUSIBLE" ? (
                  <ShieldCheck size={18} strokeWidth={2.2} />
                ) : (
                  <ShieldQuestionMark size={18} strokeWidth={2.2} />
                )}
              </span>
              <h2 className="mg-alert-title">
                {result.verdict === "SCAM_LIKELY"
                  ? "AI phát hiện dấu hiệu lừa đảo"
                  : result.verdict === "PLAUSIBLE"
                    ? "Tình huống có vẻ hợp lý"
                    : "AI chưa đủ cơ sở xác minh"}
              </h2>
            </div>
            {result.reasons.length > 0 && (
              <ul className="mg-alert-list">
                {result.reasons.map((reason, i) => (
                  <li key={i}>{emphasizeNumbers(reason)}</li>
                ))}
              </ul>
            )}
            {(result.aiHold || result.nextAction === "WAIT_GUARDIAN") && (
              <div className="mg-alert-callout">
                <Lock size={16} strokeWidth={2.2} aria-hidden="true" />
                <div>
                  {result.aiHold && (
                    <p>
                      Giao dịch đang tạm giữ, chỉ đi được khi người thân duyệt.
                    </p>
                  )}
                  {result.nextAction === "WAIT_GUARDIAN" && (
                    <p className="font-medium">
                      Yêu cầu xác nhận đã được gửi tới người thân.
                    </p>
                  )}
                </div>
              </div>
            )}
            <p className="mg-alert-note">
              AI hỗ trợ nhận diện rủi ro. Bạn vẫn chịu trách nhiệm với giao dịch
              của mình.
            </p>
          </section>
        )}
        {error && (
          <p role="alert" className="text-red-800">
            {error}
          </p>
        )}
        {confirm && (
          <section
            role="alertdialog"
            data-testid="story-confirm-dialog"
            aria-label="Bạn đã kể xong chưa?"
            className="space-y-3 rounded-xl border border-blue-200 bg-blue-50 p-4"
          >
            <h2 className="font-bold">Bạn đã kể xong chưa?</h2>
            <p className="text-sm">
              Mỗi giao dịch chỉ gửi câu chuyện một lần. Sau khi gửi, bạn không
              thể kể bổ sung.
            </p>
            <div className="grid grid-cols-2 gap-2">
              <button
                className="mg-button mg-secondary pressable"
                data-testid="story-confirm-edit"
                onClick={() => setConfirm(false)}
              >
                Kể tiếp
              </button>
              <button
                className="mg-button mg-primary pressable"
                disabled={busy}
                data-testid="story-confirm-send"
                onClick={() => void submit()}
              >
                Đã kể xong, gửi
              </button>
            </div>
          </section>
        )}
      </div>
    </DrawerFrame>
  );
}
