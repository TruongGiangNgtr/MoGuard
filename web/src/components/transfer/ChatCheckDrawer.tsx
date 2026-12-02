import { useEffect, useRef, useState } from "react";
import { ImagePlus, X } from "lucide-react";
import type { ChatSignal } from "@/types/moguard";
import { DrawerFrame } from "./DrawerFrame";
import { RiskPreviewCard } from "./RiskPreviewCard";
export interface ChatCheckDrawerProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  remainingToday: number;
  dailyLimit: number;
  maxImages: number;
  maxImageBytes: number;
  maxTextLength?: number;
  status?: "IDLE" | "PROCESSING" | "DONE" | "FAILED";
  result?: {
    hasScamSignals: boolean;
    signals: ChatSignal[];
    summary?: string;
  } | null;
  onSubmitImages: (files: File[]) => void;
  onSubmitText: (text: string) => void;
  onUseDemoSample?: () => Promise<File[]> | void;
}
export function ChatCheckDrawer(props: ChatCheckDrawerProps) {
  return (
    <ChatSession
      key={`${props.open}:${props.status === "DONE" || props.status === "FAILED" ? props.status : "active"}`}
      {...props}
    />
  );
}
function Thumbnail({ file }: { file: File }) {
  const image = useRef<HTMLImageElement>(null);
  useEffect(() => {
    const url = URL.createObjectURL(file);
    if (image.current) image.current.src = url;
    return () => URL.revokeObjectURL(url);
  }, [file]);
  return (
    <img
      ref={image}
      alt={`Ảnh đã chọn: ${file.name}`}
      className="h-14 w-12 rounded-lg object-cover"
    />
  );
}
function ChatSession({
  open,
  onOpenChange,
  remainingToday,
  dailyLimit,
  maxImages,
  maxImageBytes,
  maxTextLength = 5000,
  status = "IDLE",
  result,
  onSubmitImages,
  onSubmitText,
  onUseDemoSample,
}: ChatCheckDrawerProps) {
  const [mode, setMode] = useState<"images" | "text">("images");
  const [files, setFiles] = useState<File[]>([]);
  const [text, setText] = useState("");
  const [consent, setConsent] = useState(false);
  const [error, setError] = useState("");
  const [sampleLoading, setSampleLoading] = useState(false);
  const fileInput = useRef<HTMLInputElement>(null);
  const busy = status === "PROCESSING" || sampleLoading;
  function selectFiles(next: File[]) {
    setConsent(false);
    if (next.length > maxImages) {
      setError(`Chỉ chọn tối đa ${maxImages} ảnh.`);
      return;
    }
    if (
      next.some(
        (f) => !["image/jpeg", "image/png", "image/webp"].includes(f.type),
      )
    ) {
      setError("Chọn ảnh JPEG, PNG hoặc WebP.");
      return;
    }
    if (next.some((f) => f.size > maxImageBytes)) {
      setError(`Mỗi ảnh tối đa ${maxImageBytes / 1048576} MB.`);
      return;
    }
    setError("");
    setFiles(next);
  }
  const valid =
    mode === "images"
      ? files.length > 0 &&
        files.length <= maxImages &&
        files.every((f) => f.size <= maxImageBytes)
      : text.trim().length > 0 && text.length <= maxTextLength;
  const canSubmit = consent && remainingToday > 0 && valid && !busy;
  return (
    <DrawerFrame
      open={open}
      onOpenChange={onOpenChange}
      testId="chat-drawer"
      title="Nhờ AI kiểm tra đoạn chat"
      description={`Còn ${Math.max(0, remainingToday)}/${dailyLimit} lượt hôm nay`}
      height="81dvh"
    >
      <div className="grid grid-cols-2 gap-2">
        {(["images", "text"] as const).map((tab) => (
          <button
            type="button"
            key={tab}
            disabled={busy}
            data-testid={`chat-tab-${tab}`}
            aria-pressed={mode === tab}
            className={`mg-button pressable ${mode === tab ? "mg-primary" : "mg-secondary"}`}
            onClick={() => {
              setMode(tab);
              setConsent(false);
              setError("");
            }}
          >
            {tab === "images" ? "Tải ảnh chụp" : "Dán tin nhắn"}
          </button>
        ))}
      </div>
      {mode === "images" ? (
        <div className="mt-4 space-y-3">
          <input
            data-testid="chat-file-input"
            ref={fileInput}
            type="file"
            accept="image/jpeg,image/png,image/webp"
            multiple
            hidden
            onChange={(e) => {
              selectFiles([...files, ...Array.from(e.target.files ?? [])]);
              e.target.value = "";
            }}
          />
          <button
            type="button"
            className="mg-button mg-info pressable flex w-full flex-col gap-2 rounded-2xl border-dashed py-5"
            disabled={busy || files.length >= maxImages}
            data-testid="chat-pick-images"
            onClick={() => fileInput.current?.click()}
          >
            <ImagePlus aria-hidden="true" strokeWidth={1.8} />
            Chọn tối đa {maxImages} ảnh · {maxImageBytes / 1048576} MB/ảnh
          </button>
          {onUseDemoSample && (
            <button
              type="button"
              disabled={busy}
              data-testid="chat-use-sample"
              className="mg-button mg-secondary pressable w-full"
              onClick={async () => {
                setSampleLoading(true);
                try {
                  const sample = await onUseDemoSample();
                  if (sample) selectFiles(sample);
                } catch {
                  setError("Chưa tải được ảnh mẫu. Vui lòng thử lại.");
                } finally {
                  setSampleLoading(false);
                }
              }}
            >
              Dùng ảnh mẫu demo
            </button>
          )}
          {files.map((file, i) => (
            <div
              key={`${file.name}-${i}`}
              className="flex items-center gap-2 rounded-xl border border-[var(--border-default)] p-2"
            >
              <Thumbnail file={file} />
              <span className="min-w-0 flex-1 break-words text-sm">
                {file.name}
              </span>
              <button
                type="button"
                className="mg-icon-button pressable"
                disabled={busy}
                aria-label={`Xóa ${file.name}`}
                onClick={() =>
                  selectFiles(files.filter((_, index) => index !== i))
                }
              >
                <X aria-hidden="true" strokeWidth={1.8} />
              </button>
            </div>
          ))}
        </div>
      ) : (
        <label className="mt-4 block text-sm font-semibold">
          Nội dung tin nhắn
          <textarea
            data-testid="chat-text"
            className="mt-2 min-h-32 w-full rounded-xl border border-[var(--border-input)] p-3 text-base font-normal"
            maxLength={maxTextLength}
            value={text}
            disabled={busy}
            onChange={(e) => {
              setText(e.target.value);
              setConsent(false);
            }}
          />
          <span className="tabular-nums">
            {text.length}/{maxTextLength} ký tự
          </span>
        </label>
      )}
      <label className="my-4 flex min-h-11 cursor-pointer items-start gap-3 text-sm">
        <input
          data-testid="chat-consent"
          className="mt-1 size-5 shrink-0 accent-blue-700"
          type="checkbox"
          checked={consent}
          disabled={busy}
          onChange={(e) => setConsent(e.target.checked)}
        />
        <span>
          Tôi đồng ý cho AI đọc nội dung này. Ảnh và nội dung gốc sẽ được xóa
          sau khi xử lý, chỉ giữ dấu hiệu và câu trích.
        </span>
      </label>
      {error && (
        <p role="alert" className="mb-3 text-sm text-[var(--risk-red-text)]">
          {error}
        </p>
      )}
      <button
        type="button"
        data-testid="chat-submit"
        disabled={!canSubmit}
        className="mg-button mg-primary pressable w-full"
        onClick={() => {
          if (!canSubmit) return;
          setConsent(false);
          if (mode === "images") onSubmitImages(files);
          else onSubmitText(text);
        }}
      >
        Kiểm tra ngay
      </button>
      {status === "PROCESSING" && (
        <p role="status" className="mt-3 text-sm">
          Đang phân tích… Bạn có thể đóng bảng để tiếp tục nhập giao dịch.
        </p>
      )}
      {status === "FAILED" && (
        <p role="alert" className="mt-3 text-sm text-[var(--risk-red-text)]">
          Chưa đọc được đoạn chat. Vui lòng thử lại.
        </p>
      )}
      {status === "DONE" && result && (
        <div
          data-testid="chat-result"
          data-has-signals={result.hasScamSignals ? "true" : "false"}
          className="mt-4"
        >
          {result.hasScamSignals ? (
            <RiskPreviewCard
              decision="WARN"
              redWarning
              reasons={[]}
              chatSignals={result.signals}
              chatSummary={result.summary}
            />
          ) : (
            <p role="status" className="mg-info rounded-xl border p-3 text-sm">
              {result.summary ?? "Không phát hiện dấu hiệu lừa đảo rõ ràng."}
            </p>
          )}
        </div>
      )}
    </DrawerFrame>
  );
}
