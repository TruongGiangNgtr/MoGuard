import { cn } from "@/lib/cn";
import { formatVnd } from "@/lib/format";
export interface MoneyAmountProps {
  amount: number;
  signed?: "IN" | "OUT" | "NONE";
  hidden?: boolean;
  size?: "sm" | "md" | "lg" | "xl";
  className?: string;
}
const sizes = {
  sm: "text-sm",
  md: "text-base",
  lg: "text-[28px] tracking-[-0.02em]",
  xl: "text-[34px] tracking-[-0.02em]",
};
export function MoneyAmount({
  amount,
  signed = "NONE",
  hidden = false,
  size = "md",
  className,
}: MoneyAmountProps) {
  return (
    <span
      className={cn(
        "whitespace-nowrap font-bold tabular-nums",
        sizes[size],
        className,
      )}
    >
      {hidden
        ? "••••••••đ"
        : `${signed === "IN" ? "+" : signed === "OUT" ? "-" : ""}${formatVnd(signed === "NONE" ? amount : Math.abs(amount))}`}
    </span>
  );
}
