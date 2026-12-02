import { useRef, useState } from "react";
import { OTPInput, REGEXP_ONLY_DIGITS } from "input-otp";
import { Delete } from "lucide-react";
import { formatVnd } from "@/lib/format";
import { DrawerFrame } from "./DrawerFrame";
export interface PinDrawerProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  amount?: number;
  subtitle?: string;
  demoHint?: string;
  error?: string | null;
  isSubmitting?: boolean;
  onComplete: (pin: string) => void;
}
export function PinDrawer(props: PinDrawerProps) {
  return <PinSession key={String(props.open)} {...props} />;
}
function PinSession({
  open,
  onOpenChange,
  amount,
  subtitle,
  demoHint = "Gợi ý demo: PIN chung là 111111",
  error,
  isSubmitting,
  onComplete,
}: PinDrawerProps) {
  const [pin, setPin] = useState("");
  const submitted = useRef(false);
  const input = useRef<HTMLInputElement>(null);
  function change(value: string) {
    if (isSubmitting) return;
    const next = value.replace(/\D/g, "").slice(0, 6);
    setPin(next);
    if (next.length < 6) submitted.current = false;
    if (next.length === 6 && !submitted.current) {
      submitted.current = true;
      onComplete(next);
    }
  }
  return (
    <DrawerFrame
      open={open}
      onOpenChange={onOpenChange}
      testId="pin-drawer"
      title="Nhập mã PIN ví MoGuard"
      description={
        subtitle ??
        `Nhập PIN 6 chữ số để xác nhận${amount !== undefined ? ` chuyển ${formatVnd(amount)}` : ""}.`
      }
      height="65dvh"
      footer={
        <div className="grid grid-cols-3 gap-2 bg-[var(--surface-subtle)]">
          {[
            "1",
            "2",
            "3",
            "4",
            "5",
            "6",
            "7",
            "8",
            "9",
            "",
            "0",
            "backspace",
          ].map((key, i) =>
            key ? (
              <button
                key={`digit-${key}`}
                data-testid={`pin-key-${key}`}
                type="button"
                className="mg-key pressable"
                aria-label={key === "backspace" ? "Xóa một số" : key}
                disabled={isSubmitting}
                onClick={() => {
                  change(key === "backspace" ? pin.slice(0, -1) : pin + key);
                  input.current?.focus();
                }}
              >
                {key === "backspace" ? (
                  <Delete aria-hidden="true" strokeWidth={1.8} />
                ) : (
                  key
                )}
              </button>
            ) : (
              <span key={`spacer-${i}`} />
            ),
          )}
        </div>
      }
    >
      <OTPInput
        ref={input}
        data-testid="pin-input"
        aria-label="Mã PIN 6 chữ số"
        autoComplete="off"
        inputMode="numeric"
        pattern={REGEXP_ONLY_DIGITS}
        maxLength={6}
        value={pin}
        onChange={change}
        disabled={isSubmitting}
        containerClassName="flex w-full justify-center"
        render={({ slots }) => (
          <div
            aria-hidden="true"
            className="flex w-full max-w-80 justify-between gap-2"
          >
            {slots.map((slot, i) => (
              <div
                key={i}
                className={`flex aspect-square min-w-0 flex-1 items-center justify-center rounded-full border-2 ${slot.isActive ? "border-blue-700 ring-2 ring-blue-100" : "border-slate-300"}`}
              >
                {slot.char ? (
                  <span className="size-3 rounded-full bg-[var(--brand-navy)]" />
                ) : null}
              </div>
            ))}
          </div>
        )}
      />
      {demoHint && (
        <p className="mt-4 text-center text-sm text-[var(--brand-primary)]">
          {demoHint}
        </p>
      )}
      {error && (
        <p
          role="alert"
          data-testid="pin-error"
          className="mt-3 text-center text-sm text-[var(--risk-red-text)]"
        >
          {error}
        </p>
      )}
      {isSubmitting && (
        <p role="status" className="mt-3 text-center text-sm">
          Đang xác nhận…
        </p>
      )}
    </DrawerFrame>
  );
}
