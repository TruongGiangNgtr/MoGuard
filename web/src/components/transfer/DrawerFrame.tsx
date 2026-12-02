import type { ReactNode } from "react";
import { Drawer } from "vaul";
import { X } from "lucide-react";
// Internal shared primitive; only the twelve public components are barrel-exported.
export function DrawerFrame({
  open,
  onOpenChange,
  title,
  description,
  height,
  children,
  footer,
  nested = false,
  testId,
}: {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  title: string;
  description: string;
  height: string;
  children: ReactNode;
  footer?: ReactNode;
  nested?: boolean;
  testId?: string;
}) {
  const Root = nested ? Drawer.NestedRoot : Drawer.Root;
  return (
    <Root open={open} onOpenChange={onOpenChange}>
      <Drawer.Portal>
        <Drawer.Overlay className="mg-overlay fixed inset-0 z-40 bg-[#0F172A]/55 backdrop-blur-[1.5px]" />
        <Drawer.Content
          data-testid={testId}
          className="mg-drawer fixed inset-x-0 bottom-0 z-50 mx-auto flex max-h-[96dvh] w-full max-w-[430px] flex-col rounded-t-[24px] bg-white shadow-2xl"
          style={{ height }}
        >
          <div
            aria-hidden="true"
            className="mx-auto my-3 h-1.5 w-10 shrink-0 rounded-full bg-slate-300"
          />
          <header className="flex items-start gap-2 border-b border-[var(--border-default)] px-5 pb-3">
            <div className="min-w-0 flex-1">
              <Drawer.Title className="text-lg font-extrabold text-[var(--brand-navy)]">
                {title}
              </Drawer.Title>
              <Drawer.Description className="mt-1 text-sm text-[var(--text-secondary)]">
                {description}
              </Drawer.Description>
            </div>
            <Drawer.Close
              className="mg-icon-button pressable"
              aria-label="Đóng"
            >
              <X aria-hidden="true" strokeWidth={1.8} />
            </Drawer.Close>
          </header>
          <div className="min-h-0 flex-1 overflow-y-auto overscroll-contain p-5">
            {children}
          </div>
          {footer && (
            <footer className="mg-safe-bottom shrink-0 border-t border-[var(--border-default)] bg-white p-4">
              {footer}
            </footer>
          )}
        </Drawer.Content>
      </Drawer.Portal>
    </Root>
  );
}
