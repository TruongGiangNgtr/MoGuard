import { useEffect, useRef, useState } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import { ChatCheckDrawer } from "./ChatCheckDrawer";
import { RiskPreviewCard } from "./RiskPreviewCard";
import { useChatCheckResult } from "@/hooks/useAiTransfer";
import { submitChatCheck, type ChatPayload } from "@/lib/transferApi";
import { ApiError, errorMessage } from "@/lib/api";
import type { AppConfig } from "@/api/config";
import { demoChatSample } from "@/lib/chatSample";
export function SessionChat({
  sessionId,
  config,
  open,
  onOpenChange,
  onProcessing,
  onUploading,
}: {
  sessionId: string;
  config: AppConfig;
  open: boolean;
  onOpenChange: (o: boolean) => void;
  onProcessing: (p: boolean) => void;
  onUploading?: (p: boolean) => void;
}) {
  const [id, setId] = useState<string | null>(null);
  const [remaining, setRemaining] = useState(config.chatDailyLimit);
  const [sending, setSending] = useState(false);
  const [error, setError] = useState("");
  const lock = useRef(false);
  const alive = useRef(true);
  const processed = useRef<string | null>(null);
  const q = useChatCheckResult(id);
  const client = useQueryClient();
  const status = q.data?.status ?? (id ? "PROCESSING" : "IDLE");
  useEffect(() => {
    alive.current = true;
    return () => {
      alive.current = false;
      onProcessing(false);
      onUploading?.(false);
    };
  }, [onProcessing, onUploading]);
  useEffect(
    () => onProcessing(sending || status === "PROCESSING"),
    [sending, status, onProcessing],
  );
  useEffect(() => {
    if (
      !id ||
      !q.data ||
      q.data.status === "PROCESSING" ||
      processed.current === id
    )
      return;
    processed.current = id;
    if (q.data.status === "DONE")
      void client.invalidateQueries({ queryKey: ["preview", sessionId] });
    else toast.error("Chưa đọc được đoạn chat, vui lòng thử lại");
  }, [q.data, id, sessionId, client]);
  useEffect(() => {
    onUploading?.(sending);
  }, [sending, onUploading]);
  async function send(payload: ChatPayload) {
    if (lock.current || status === "PROCESSING") return;
    lock.current = true;
    setSending(true);
    setError("");
    try {
      const r = await submitChatCheck(sessionId, payload);
      if (!alive.current) return;
      setId(r.chatCheckId);
      setRemaining(r.remainingToday);
    } catch (e) {
      if (!alive.current) return;
      if (e instanceof ApiError && e.code === "CHAT_DAILY_LIMIT")
        setRemaining(0);
      const message =
        e instanceof ApiError && e.status === 404
          ? "Chức năng này tạm thời chưa dùng được. Vui lòng thử lại sau."
          : e instanceof ApiError
            ? ((
                {
                  CHAT_DAILY_LIMIT:
                    "Bạn đã dùng hết lượt AI đọc nội dung hôm nay.",
                  CHAT_TOO_MANY_IMAGES: `Chỉ chọn tối đa ${config.chatMaxImages} ảnh.`,
                  FILE_TOO_LARGE: `Mỗi ảnh tối đa ${config.chatMaxImageBytes / 1048576} MB.`,
                } as Record<string, string>
              )[e.code] ?? errorMessage(e))
            : errorMessage(e);
      setError(message);
      toast.error(message);
    } finally {
      lock.current = false;
      if (alive.current) setSending(false);
    }
  }
  return (
    <>
      {(sending || status === "PROCESSING") && (
        <p role="status" className="mg-info rounded-xl border p-3 text-sm">
          AI đang phân tích đoạn chat…
        </p>
      )}
      {q.isError && (
        <p role="alert">
          {errorMessage(q.error)}
          <button
            className="mg-button mg-secondary pressable"
            onClick={() => void q.refetch()}
          >
            Thử lấy kết quả lại
          </button>
        </p>
      )}
      {status === "DONE" &&
        q.data &&
        (q.data.hasScamSignals ? (
          <RiskPreviewCard
            decision="WARN"
            redWarning
            reasons={[]}
            chatSignals={q.data.signals}
            chatSummary={q.data.summary}
          />
        ) : (
          <p className="mg-info rounded-xl border p-3">
            Không phát hiện dấu hiệu lừa đảo rõ ràng trong đoạn chat
          </p>
        ))}
      {status === "FAILED" && (
        <p role="alert">Chưa đọc được đoạn chat, vui lòng thử lại</p>
      )}
      {error && (
        <p role="alert" className="text-red-800">
          {error}
        </p>
      )}
      <ChatCheckDrawer
        open={open}
        onOpenChange={onOpenChange}
        remainingToday={remaining}
        dailyLimit={config.chatDailyLimit}
        maxImages={config.chatMaxImages}
        maxImageBytes={config.chatMaxImageBytes}
        status={sending ? "PROCESSING" : status}
        result={q.data}
        onSubmitImages={(images) => void send({ images, consent: true })}
        onSubmitText={(text) => void send({ text, consent: true })}
        onUseDemoSample={demoChatSample}
      />
    </>
  );
}
