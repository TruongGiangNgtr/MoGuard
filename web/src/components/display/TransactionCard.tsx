import { ArrowDownLeft, ArrowUpRight } from "lucide-react";
import type { TransactionType, TransactionDirection } from "@/types/moguard";
import { formatVnTime } from "@/lib/format";
import { MoneyAmount } from "./MoneyAmount";
export interface TransactionCardProps {
  type: TransactionType;
  direction: TransactionDirection;
  amount: number;
  counterpartName?: string | null;
  note?: string | null;
  completedAt: string;
  onClick?: () => void;
}
export function TransactionCard({
  type,
  direction,
  amount,
  counterpartName,
  note,
  completedAt,
  onClick,
}: TransactionCardProps) {
  const title =
    counterpartName ??
    {
      GRANT: "Tiền tặng mở ví giả lập",
      INCOME: "Thu nhập định kỳ",
      TRANSFER: "Chuyển tiền",
    }[type];
  const Icon = direction === "IN" ? ArrowDownLeft : ArrowUpRight;
  const content = (
    <>
      <span
        className={`flex size-10 shrink-0 items-center justify-center rounded-full ${direction === "IN" ? "mg-success" : "mg-neutral"}`}
      >
        <Icon aria-hidden="true" strokeWidth={1.8} />
      </span>
      <span className="min-w-0 flex-1">
        <span className="block font-bold">{title}</span>
        <time
          className="block text-xs text-[var(--text-muted)] tabular-nums"
          dateTime={completedAt}
        >
          {formatVnTime(completedAt)}
        </time>
        {note && (
          <span className="block break-words text-sm text-[var(--text-secondary)]">
            {note}
          </span>
        )}
      </span>
      <MoneyAmount
        amount={amount}
        signed={direction}
        className={
          direction === "IN" ? "text-[var(--status-success-text)]" : ""
        }
      />
    </>
  );
  const cls =
    "flex w-full flex-wrap items-center gap-3 rounded-2xl border border-[var(--border-default)] bg-white p-4 text-left";
  return onClick ? (
    <button type="button" onClick={onClick} className={`${cls} pressable`}>
      {content}
    </button>
  ) : (
    <article className={cls}>{content}</article>
  );
}
