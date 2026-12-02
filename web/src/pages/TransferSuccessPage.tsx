import { MarkScamButton } from "@/components/transfer/MarkScamButton";
import { Link, useLocation, useParams } from "react-router-dom";
import { Check, Home } from "lucide-react";
import { MobileShell, MoneyAmount, StatusBadge } from "@/components";
import { useReceipt } from "@/hooks/useTransfer";
import type { Receipt } from "@/lib/transferApi";
import { formatVnDateTime } from "@/lib/format";
import { errorMessage } from "@/lib/api";
import { transactionStatusLabel } from "@/lib/labels";
export default function TransferSuccessPage() {
  const { id = "" } = useParams();
  const location = useLocation();
  const cached = (location.state as { receipt?: Receipt } | null)?.receipt;
  const receipt = useReceipt(id, cached);
  const data = receipt.data;
  return (
    <MobileShell className="bg-white">
      <div className="space-y-7 p-5">
        <header className="flex justify-end">
          <Link
            to="/"
            aria-label="Về trang chủ"
            className="mg-icon-button mg-secondary pressable"
          >
            <Home size={20} />
          </Link>
        </header>
        {receipt.isPending ? (
          <p role="status">Đang tải biên lai…</p>
        ) : data?.status === "COMPLETED" ? (
          <>
            <section className="flex flex-col items-center gap-3 text-center">
              <div className="receipt-check flex size-24 items-center justify-center rounded-full text-white">
                <Check size={44} strokeWidth={2} />
              </div>
              <h1 data-testid="success-title" className="text-xl font-extrabold">
                Chuyển tiền thành công
              </h1>
              <MoneyAmount
                amount={data.amount}
                size="xl"
                className="text-blue-900"
              />
              <p className="tnum text-sm text-slate-500">
                {data.completedAt
                  ? formatVnDateTime(data.completedAt)
                  : "Chưa có thông tin thời gian hoàn tất"}
              </p>
            </section>
            <section className="transfer-card space-y-4 shadow-lg shadow-blue-900/5">
              <div>
                <p className="text-sm text-slate-500">Người nhận</p>
                <p className="mt-1 break-words text-lg font-extrabold uppercase">
                  {data.recipient.displayName}
                </p>
                <p className="tnum mt-1 text-sm text-slate-600">
                  {data.recipient.bankCode
                    ? `${data.recipient.bankCode} · ${data.recipient.maskedAccount ?? ""}`
                    : `Ví MoGuard${data.recipient.phone ? ` · ${data.recipient.phone}` : ""}`}
                </p>
              </div>
              <div className="border-t border-dashed border-slate-300 pt-4">
                <p className="text-sm text-slate-500">Nội dung</p>
                <p className="mt-1 break-words">
                  {data.note || "Không có nội dung"}
                </p>
              </div>
              <StatusBadge
                variant="guardian-active"
                label="Đã xác thực bởi MoGuard"
                icon={<Check size={16} />}
              />
              <p className="break-all text-xs text-slate-500">
                Mã giao dịch: {data.transactionId}
              </p>
            </section>
            <MarkScamButton key={id} id={id} marked={data.isScam} />
          </>
        ) : !receipt.isError ? (
          <p role="status">
            Giao dịch chưa hoàn tất. Trạng thái:{" "}
            {transactionStatusLabel(data?.status)}
          </p>
        ) : null}
        {receipt.isError && (
          <div
            role="alert"
            className="rounded-xl bg-amber-50 p-4 text-sm text-amber-900"
          >
            {data ? "Chưa tải lại được chi tiết biên lai. " : ""}
            {errorMessage(receipt.error)}
            <button
              type="button"
              className="mg-button mg-secondary pressable mt-2"
              onClick={() => void receipt.refetch()}
            >
              Thử lại
            </button>
          </div>
        )}
        <div className="space-y-3">
          <Link
            to="/transfer"
            className="mg-button mg-primary pressable w-full"
          >
            Thực hiện giao dịch khác
          </Link>
          <Link to="/" className="mg-button mg-secondary pressable w-full">
            Về trang chủ
          </Link>
        </div>
      </div>
    </MobileShell>
  );
}
