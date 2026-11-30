import { useState } from "react";
import type {
  VerifyPurpose,
  VerifyQuestion,
  VerifyAnswerValue,
} from "@/types/moguard";
import { formatVnd } from "@/lib/format";
import { DrawerFrame } from "./DrawerFrame";
export interface AiVerifyDrawerProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  amount: number;
  recipientName: string;
  selectedPurpose: VerifyPurpose | null;
  onSelectPurpose: (purpose: VerifyPurpose) => void;
  questions: VerifyQuestion[];
  isLoadingQuestions?: boolean;
  isSubmitting?: boolean;
  onSubmitAnswers: (
    answers: { id: string; value: VerifyAnswerValue }[],
  ) => void;
  onOpenChatCheck?: () => void;
  onCancelTransfer: () => void;
}
const purposes: Record<VerifyPurpose, string> = {
  GOODS: "Trả tiền hàng",
  FAMILY: "Gửi người thân",
  DEPOSIT_SERVICE: "Đặt cọc / dịch vụ",
  INVESTMENT: "Đầu tư",
  GOVERNMENT: "Nộp tiền cơ quan nhà nước",
  ONLINE_JOB: "Việc làm online",
  OTHER: "Khác",
};
export function AiVerifyDrawer(props: AiVerifyDrawerProps) {
  return (
    <VerifySession
      key={JSON.stringify([props.open, props.selectedPurpose, props.questions])}
      {...props}
    />
  );
}
function VerifySession({
  open,
  onOpenChange,
  amount,
  recipientName,
  selectedPurpose,
  onSelectPurpose,
  questions,
  isLoadingQuestions,
  isSubmitting,
  onSubmitAnswers,
  onOpenChatCheck,
  onCancelTransfer,
}: AiVerifyDrawerProps) {
  const [answers, setAnswers] = useState<Record<string, VerifyAnswerValue>>({});
  const ready =
    selectedPurpose &&
    questions.length === 2 &&
    questions.every((q) => answers[q.id]) &&
    !isLoadingQuestions &&
    !isSubmitting;
  return (
    <DrawerFrame
      open={open}
      onOpenChange={onOpenChange}
      title="Trả lời nhanh để tiếp tục"
      description={`Xác minh giao dịch ${formatVnd(amount)} đến ${recipientName}.`}
      height="85dvh"
      footer={
        <div className="grid grid-cols-2 gap-3">
          <button
            type="button"
            className="mg-button mg-secondary pressable"
            disabled={isSubmitting}
            onClick={onCancelTransfer}
          >
            Hủy giao dịch
          </button>
          <button
            type="button"
            className="mg-button mg-primary pressable"
            disabled={!ready}
            onClick={() => {
              if (ready)
                onSubmitAnswers(
                  questions.map((q) => ({ id: q.id, value: answers[q.id] })),
                );
            }}
          >
            {isSubmitting ? "Đang gửi…" : "Gửi câu trả lời"}
          </button>
        </div>
      }
    >
      <fieldset disabled={isSubmitting || isLoadingQuestions}>
        <legend className="mb-3 font-bold">1. Mục đích chuyển tiền</legend>
        <div className="flex flex-wrap gap-2">
          {(Object.entries(purposes) as [VerifyPurpose, string][]).map(
            ([key, label]) => (
              <button
                type="button"
                key={key}
                aria-pressed={selectedPurpose === key}
                onClick={() => {
                  setAnswers({});
                  onSelectPurpose(key);
                }}
                className={`mg-button pressable text-sm ${selectedPurpose === key ? "mg-primary" : "mg-secondary"}`}
              >
                {label}
              </button>
            ),
          )}
        </div>
      </fieldset>
      <div className="mt-5 space-y-3" aria-busy={isLoadingQuestions}>
        {isLoadingQuestions ? (
          <p role="status">Đang chuẩn bị câu hỏi…</p>
        ) : (
          questions.map((q) => (
            <fieldset
              disabled={isSubmitting}
              key={q.id}
              className="rounded-2xl border border-[var(--border-default)] bg-[var(--surface-subtle)] p-4"
            >
              <legend className="px-1 font-semibold">{q.text}</legend>
              <div className="grid grid-cols-2 gap-3">
                {(["YES", "NO"] as const).map((value) => (
                  <button
                    type="button"
                    key={value}
                    aria-pressed={answers[q.id] === value}
                    className={`mg-button pressable ${answers[q.id] === value ? "mg-primary" : "mg-secondary"}`}
                    onClick={() => setAnswers((a) => ({ ...a, [q.id]: value }))}
                  >
                    {value === "YES" ? "Có" : "Không"}
                  </button>
                ))}
              </div>
            </fieldset>
          ))
        )}
      </div>
      {onOpenChatCheck && (
        <button
          type="button"
          className="mg-button pressable mt-4 w-full text-[var(--brand-primary)]"
          disabled={isSubmitting}
          onClick={onOpenChatCheck}
        >
          Gửi thêm đoạn chat cho AI kiểm tra
        </button>
      )}
    </DrawerFrame>
  );
}
