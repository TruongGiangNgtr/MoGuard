import type { ReactNode } from "react";
import { cn } from "@/lib/cn";
export interface MobileShellProps {
  header?: ReactNode;
  banner?: ReactNode;
  footer?: ReactNode;
  children: ReactNode;
  className?: string;
}
export function MobileShell({
  header,
  banner,
  footer,
  children,
  className,
}: MobileShellProps) {
  return (
    <div
      className={cn(
        "mg-shell relative mx-auto flex min-h-dvh w-full max-w-[430px] flex-col bg-[var(--surface-app)] md:my-4 md:min-h-[844px] md:overflow-hidden md:rounded-[28px] md:shadow-[0_24px_60px_rgba(30,58,138,0.18)]",
        className,
      )}
    >
      <div className="sticky top-0 z-10">
        {header}
        {banner}
      </div>
      <main className="min-w-0 flex-1">{children}</main>
      {footer && (
        <div className="mg-safe-bottom sticky bottom-0 z-10 bg-white">
          {footer}
        </div>
      )}
    </div>
  );
}
