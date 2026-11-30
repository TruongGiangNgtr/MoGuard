import type { ReactNode } from "react";
import { cn } from "@/lib/cn";
export type BadgeVariant =
  | "safe-on"
  | "safe-off"
  | "safe-paused"
  | "familiar"
  | "previous"
  | "new-recipient"
  | "guardian-active"
  | "guardian-pending"
  | "guardian-expired"
  | "demo"
  | "danger";
export interface StatusBadgeProps {
  variant: BadgeVariant;
  label: string;
  dot?: boolean;
  icon?: ReactNode;
  className?: string;
}
const tones: Record<BadgeVariant, string> = {
  "safe-on": "mg-success",
  "safe-off": "mg-neutral",
  "safe-paused": "mg-high",
  familiar: "mg-info",
  previous: "mg-neutral",
  "new-recipient": "mg-high",
  "guardian-active": "mg-success",
  "guardian-pending": "mg-high",
  "guardian-expired": "mg-neutral",
  demo: "mg-info",
  danger: "mg-danger",
};
export function StatusBadge({
  variant,
  label,
  dot,
  icon,
  className,
}: StatusBadgeProps) {
  return (
    <span
      className={cn(
        "inline-flex items-center gap-1.5 rounded-full border px-2.5 py-1 text-xs font-semibold tabular-nums",
        tones[variant],
        className,
      )}
    >
      {dot && (
        <span
          aria-hidden="true"
          className={cn(
            "size-1.5 shrink-0 rounded-full bg-current",
            variant === "guardian-pending" && "mg-pulse",
          )}
        />
      )}
      {icon && <span aria-hidden="true">{icon}</span>}
      {label}
    </span>
  );
}
