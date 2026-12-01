import type { ReactNode } from "react";
import { StatusBadge, type BadgeVariant } from "../display/StatusBadge";
export interface GuardianCardProps {
  name: string;
  phone?: string;
  relationshipLabel?: string;
  status:
    "ACTIVE" | "WAITING" | "NO_RESPONSE" | "INVITED" | "APPROVED" | "REJECTED";
  rightSlot?: ReactNode;
  statusLabel?: string;
}
const states: Record<GuardianCardProps["status"], [BadgeVariant, string]> = {
  ACTIVE: ["guardian-active", "Đang bảo vệ"],
  WAITING: ["guardian-pending", "Đang chờ phản hồi"],
  NO_RESPONSE: ["guardian-expired", "Chưa phản hồi"],
  INVITED: ["guardian-pending", "Chờ chấp nhận"],
  APPROVED: ["guardian-active", "Đã duyệt"],
  REJECTED: ["danger", "Đã từ chối"],
};
export function GuardianCard({
  name,
  phone,
  relationshipLabel,
  status,
  rightSlot,
  statusLabel,
}: GuardianCardProps) {
  const [variant, label] = states[status];
  return (
    <article className="flex flex-wrap items-center gap-3 rounded-2xl border border-[var(--border-default)] bg-white p-4">
      <span
        aria-hidden="true"
        className="mg-info flex size-11 shrink-0 items-center justify-center rounded-full border font-bold"
      >
        {name.trim().split(/\s+/).at(-1)?.charAt(0).toUpperCase()}
      </span>
      <div className="min-w-0 flex-1">
        <p className="break-words font-bold">{name}</p>
        {relationshipLabel && (
          <p className="text-sm text-[var(--text-secondary)]">
            {relationshipLabel}
          </p>
        )}
        {phone && (
          <p className="text-sm text-[var(--text-muted)] tabular-nums">
            {phone}
          </p>
        )}
        <StatusBadge variant={variant} label={statusLabel ?? label} dot />
      </div>
      {rightSlot}
    </article>
  );
}
