import { Home, ArrowLeftRight, Users, Settings, ScanLine } from "lucide-react";
import { cn } from "@/lib/cn";
export type NavigationTab = "home" | "transfer" | "guardians" | "settings";
export interface BottomNavigationProps {
  activeTab: NavigationTab;
  onSelect: (tab: NavigationTab) => void;
  guardianBadgeCount?: number;
  /** Shows the raised QR scan button in the middle of the bar when provided. */
  onScanQr?: () => void;
}
const tabs = [
  { id: "home", label: "Trang chủ", Icon: Home },
  { id: "transfer", label: "Chuyển tiền", Icon: ArrowLeftRight },
  { id: "guardians", label: "Người thân", Icon: Users },
  { id: "settings", label: "Cài đặt", Icon: Settings },
] as const;
export function BottomNavigation({
  activeTab,
  onSelect,
  guardianBadgeCount = 0,
  onScanQr,
}: BottomNavigationProps) {
  const renderTab = ({ id, label, Icon }: (typeof tabs)[number]) => (
    <button
      type="button"
      key={id}
      onClick={() => onSelect(id)}
      aria-current={activeTab === id ? "page" : undefined}
      className={cn(
        "pressable relative flex min-h-14 flex-col items-center justify-center gap-1 whitespace-nowrap rounded-xl text-xs",
        activeTab === id
          ? "font-bold text-[var(--brand-primary)]"
          : "text-[var(--text-muted)]",
      )}
    >
      <Icon size={22} strokeWidth={1.8} aria-hidden="true" />
      {label}
      {id === "guardians" && guardianBadgeCount > 0 && (
        <span
          aria-label={`${guardianBadgeCount} thông báo người thân`}
          className="absolute right-1 top-0 rounded-full bg-[var(--brand-primary)] px-1.5 text-xs text-white tabular-nums"
        >
          {guardianBadgeCount}
        </span>
      )}
    </button>
  );
  return (
    <nav
      aria-label="Điều hướng chính"
      className={cn(
        "grid border-t border-[var(--border-default)] bg-white p-2",
        onScanQr ? "grid-cols-5 gap-1" : "grid-cols-4 gap-2",
      )}
    >
      {tabs.slice(0, 2).map(renderTab)}
      {onScanQr && (
        <div className="relative flex justify-center">
          <button
            type="button"
            onClick={onScanQr}
            aria-label="Quét mã QR"
            title="Quét mã QR"
            data-testid="nav-scan-qr"
            className="mg-fab pressable absolute -top-7"
          >
            <ScanLine size={28} strokeWidth={2} aria-hidden="true" />
          </button>
        </div>
      )}
      {tabs.slice(2).map(renderTab)}
    </nav>
  );
}
