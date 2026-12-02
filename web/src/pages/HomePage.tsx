import { TransactionDetailDrawer } from "@/components/transfer/TransactionDetailDrawer";
import { useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import {
  ArrowLeftRight,
  Bell,
  Eye,
  EyeOff,
  LogOut,
  QrCode,
  ShieldCheck,
  Terminal,
  Users,
  ChevronRight,
} from "lucide-react";
import {
  MobileShell,
  BottomNavigation,
  MoneyAmount,
  StatusBadge,
  TransactionCard,
} from "@/components";
import { useNotifications } from "@/hooks/useNotifications";
import { useAuth } from "@/hooks/useAuth";
import { useMe } from "@/hooks/useMe";
import { useTransactions } from "@/hooks/useTransactions";
import { useGuardians } from "@/hooks/useGuardians";
import { errorMessage } from "@/lib/api";
const tabs = {
  home: "/",
  transfer: "/transfer",
  guardians: "/guardians",
  settings: "/settings/protection",
};
const modes = {
  ON: { variant: "safe-on", label: "Chế độ an toàn: ĐANG BẬT" },
  OFF: { variant: "safe-off", label: "Lớp nền" },
  PAUSED: { variant: "safe-paused", label: "An toàn: TẠM DỪNG" },
} as const;
const RECENT_TX_LIMIT = 5;
export default function HomePage() {
  const auth = useAuth();
  const me = useMe();
  const transactions = useTransactions();
  const guardians = useGuardians();
  const invitations = guardians.data?.invitationsReceived.length ?? 0;
  const navigate = useNavigate();
  const [hidden, setHidden] = useState(false);
  const [selectedTx, setSelectedTx] = useState<string | null>(null);
  const [showAllTx, setShowAllTx] = useState(false);
  const user = me.data;
  const notifications = useNotifications();
  const unread = notifications.data?.unreadCount ?? user?.unreadNotifications;
  const items = transactions.data?.pages.flatMap((page) => page.items) ?? [];
  const visibleItems = showAllTx ? items : items.slice(0, RECENT_TX_LIMIT);
  const hasMoreTx = items.length > RECENT_TX_LIMIT || !!transactions.hasNextPage;
  return (
    <MobileShell
      footer={
        <BottomNavigation
          activeTab="home"
          guardianBadgeCount={invitations}
          onSelect={(tab) => navigate(tabs[tab])}
          onScanQr={() => navigate("/transfer?qr=1")}
        />
      }
    >
      <header className="home-header relative overflow-hidden px-5 pb-16 pt-6">
        <ShieldCheck
          aria-hidden="true"
          size={190}
          strokeWidth={1.2}
          className="home-header-mark"
        />
        <div className="flex items-center justify-between gap-2">
          <div className="flex items-center gap-2 font-extrabold">
            <ShieldCheck size={28} strokeWidth={1.8} />
            MoGuard
          </div>
          <div className="flex gap-1">
            <Link
              to="/console"
              aria-label="Mở Console"
              className="pressable home-icon"
            >
              <Terminal size={20} />
            </Link>
            <Link
              to="/notifications"
              aria-label={`Thông báo${unread ? `, ${unread} chưa đọc` : ""}`}
              className="pressable home-icon relative"
            >
              <Bell size={20} />
              {!!unread && (
                <span className="absolute -right-1 -top-1 rounded-full bg-white px-1.5 text-xs font-bold text-blue-800 tnum">
                  {unread}
                </span>
              )}
            </Link>
            <button
              type="button"
              onClick={() => void auth.logout()}
              aria-label="Đăng xuất"
              title="Đăng xuất"
              className="pressable home-icon"
            >
              <LogOut size={20} />
            </button>
          </div>
        </div>
        <p className="mt-6 text-sm text-blue-100">Xin chào,</p>
        <h1 className="mt-1 break-words text-2xl font-extrabold">
          {user?.fullName ?? "Ví MoGuard"}
        </h1>
        {user && (
          <div className="mt-3">
            <StatusBadge {...modes[user.safeMode]} dot />
          </div>
        )}
      </header>
      <div className="space-y-5 px-4 pb-6">
        <section className="relative -mt-10 rounded-[20px] border border-blue-100 bg-white p-5 shadow-lg shadow-blue-900/5">
          <div className="flex items-center justify-between">
            <h2 className="text-sm text-slate-600">Số dư ví giả lập</h2>
            <button
              className="pressable mg-icon-button"
              type="button"
              onClick={() => setHidden(!hidden)}
              aria-label={hidden ? "Hiện số dư" : "Ẩn số dư"}
              aria-pressed={hidden}
            >
              {hidden ? <EyeOff size={20} /> : <Eye size={20} />}
            </button>
          </div>
          {user ? (
            <MoneyAmount
              amount={user.balance}
              hidden={hidden}
              size="lg"
              className="block text-blue-900"
            />
          ) : me.isPending ? (
            <div
              role="status"
              aria-label="Đang tải số dư"
              className="mg-pulse h-9 rounded bg-slate-100"
            />
          ) : null}
          {me.isError && (
            <div role="alert" className="mt-3 text-sm text-red-800">
              {errorMessage(me.error)}
              <button
                type="button"
                onClick={() => void me.refetch()}
                className="pressable mg-button mg-secondary mt-2"
              >
                Thử lại
              </button>
            </div>
          )}
        </section>
        {user?.safeMode === "PAUSED" && (
          <Link
            to="/guardians"
            className="pressable block rounded-2xl border border-orange-300 bg-orange-100 p-4 text-sm font-semibold text-orange-900"
          >
            Chế độ an toàn đang tạm dừng vì chưa có người thân. Thêm người thân
            mới →
          </Link>
        )}
        {user && (
          <Link
            to="/settings/protection"
            className={`pressable home-protect home-protect-${user.safeMode.toLowerCase()}`}
          >
            <span className="home-protect-icon" aria-hidden="true">
              <ShieldCheck size={22} strokeWidth={2} />
            </span>
            <div className="min-w-0 flex-1">
              <p className="font-bold">Bảo vệ giao dịch</p>
              <p className="text-sm text-slate-600">
                {modes[user.safeMode].label}
              </p>
              {guardians.data && (
                <p className="text-sm text-slate-600 tnum">
                  {
                    guardians.data.myGuardians.filter(
                      (g) => g.status === "ACTIVE",
                    ).length
                  }{" "}
                  người thân đang bảo vệ
                </p>
              )}
            </div>
            <ChevronRight className="shrink-0" />
          </Link>
        )}
        {user?.pendingGuardianTransactionId && (
          <Link
            to={`/transfers/${encodeURIComponent(user.pendingGuardianTransactionId)}/waiting`}
            className="pressable mg-high flex items-center gap-3 rounded-2xl border p-4 text-sm font-semibold"
          >
            <Users className="shrink-0" />
            Giao dịch đang chờ người thân xác nhận
            <ChevronRight className="shrink-0" />
          </Link>
        )}
        <section aria-label="Thao tác ví" className="grid grid-cols-4 gap-2">
          {[
            {
              to: "/transfer",
              label: "Chuyển tiền",
              Icon: ArrowLeftRight,
              tone: "blue",
            },
            {
              to: "/transfer?qr=1",
              label: "Quét mã QR",
              Icon: QrCode,
              tone: "indigo",
            },
            { to: "/guardians", label: "Người thân", Icon: Users, tone: "mint" },
            {
              to: "/settings/protection",
              label: "Bảo vệ",
              Icon: ShieldCheck,
              tone: "sky",
            },
          ].map(({ to, label, Icon, tone }) => (
            <Link
              key={to}
              to={to}
              className="pressable flex min-h-24 flex-col items-center gap-2 rounded-xl text-center text-xs font-semibold"
            >
              <span className={`home-action home-action-${tone}`}>
                <Icon strokeWidth={2} />
              </span>
              {label}
              {to === "/guardians" && invitations > 0 && (
                <span className="rounded-full bg-orange-100 px-2 py-0.5 text-xs text-orange-900 tnum">
                  {invitations} lời mời
                </span>
              )}
            </Link>
          ))}
        </section>
        <section aria-labelledby="recent-heading">
          <h2 id="recent-heading" className="mb-3 text-lg font-bold">
            Giao dịch gần đây
          </h2>
          <div className="space-y-2">
            {transactions.isPending && (
              <div
                role="status"
                aria-label="Đang tải giao dịch"
                className="space-y-3"
              >
                {[0, 1, 2].map((i) => (
                  <div
                    key={i}
                    className="mg-pulse h-20 rounded-2xl bg-slate-200"
                  />
                ))}
              </div>
            )}
            {visibleItems.map((item) => (
              <TransactionCard
                key={item.id}
                {...item}
                onClick={
                  item.type === "TRANSFER" && item.direction === "OUT"
                    ? () => setSelectedTx(item.id)
                    : undefined
                }
              />
            ))}
            {!transactions.isPending &&
              !transactions.isError &&
              items.length === 0 && (
                <p className="rounded-2xl border border-slate-200 bg-white p-6 text-center text-sm text-slate-600">
                  Chưa có giao dịch. Các giao dịch hoàn tất sẽ xuất hiện tại
                  đây.
                </p>
              )}
            {transactions.isError && (
              <div
                role="alert"
                className="rounded-xl bg-red-50 p-4 text-sm text-red-900"
              >
                {errorMessage(transactions.error)}
                <button
                  type="button"
                  className="pressable mg-button mg-secondary mt-2"
                  onClick={() =>
                    void (transactions.isFetchNextPageError
                      ? transactions.fetchNextPage()
                      : transactions.refetch())
                  }
                >
                  Thử lại
                </button>
              </div>
            )}
            {!showAllTx && hasMoreTx && (
              <button
                type="button"
                data-testid="home-tx-show-more"
                className="pressable mg-button mg-secondary w-full"
                onClick={() => setShowAllTx(true)}
              >
                Xem thêm
              </button>
            )}
            {showAllTx && transactions.hasNextPage && (
              <button
                className="pressable mg-button mg-secondary w-full"
                disabled={transactions.isFetching}
                onClick={() => void transactions.fetchNextPage()}
              >
                {transactions.isFetchingNextPage ? "Đang tải…" : "Tải thêm"}
              </button>
            )}
          </div>
        </section>
      </div>
      {selectedTx && (
        <TransactionDetailDrawer
          key={selectedTx}
          id={selectedTx}
          onClose={() => setSelectedTx(null)}
        />
      )}
    </MobileShell>
  );
}
