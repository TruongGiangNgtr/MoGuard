import type { ReactNode } from "react";
import { ChevronLeft } from "lucide-react";
export interface PageHeaderProps {
  title: string;
  onBack?: () => void;
  rightSlot?: ReactNode;
}
export function PageHeader({ title, onBack, rightSlot }: PageHeaderProps) {
  return (
    <header className="flex min-h-16 items-center gap-2 border-b border-[var(--border-default)] bg-white px-4 py-2">
      {onBack && (
        <button
          type="button"
          className="mg-icon-button pressable"
          aria-label="Quay lại"
          onClick={onBack}
        >
          <ChevronLeft aria-hidden="true" strokeWidth={1.8} />
        </button>
      )}
      <h1 className="min-w-0 flex-1 text-lg font-extrabold tracking-[-0.02em]">
        {title}
      </h1>
      {rightSlot}
    </header>
  );
}
