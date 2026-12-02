import { useReceipt } from "@/hooks/useTransfer";
import { MoneyAmount } from "@/components";
import { DrawerFrame } from "./DrawerFrame";
import { MarkScamButton } from "./MarkScamButton";
import { errorMessage } from "@/lib/api";
import { formatVnDateTime } from "@/lib/format";
import { transactionStatusLabel } from "@/lib/labels";
export function TransactionDetailDrawer({
  id,
  onClose,
}: {
  id: string;
  onClose: () => void;
}) {
  const q = useReceipt(id);
  const d = q.data;
  return (
    <DrawerFrame
      open
      onOpenChange={(v) => {
        if (!v) onClose();
      }}
      title="Chi tiết giao dịch"
      description="Thông tin giao dịch đã thực hiện."
      height="75dvh"
    >
      <div className="space-y-4">
        {q.isPending && <p role="status">Đang tải giao dịch…</p>}
        {q.isError && (
          <p role="alert">
            {errorMessage(q.error)}
            <button
              className="mg-button mg-secondary pressable"
              onClick={() => void q.refetch()}
            >
              Thử lại
            </button>
          </p>
        )}
        {d && (
          <>
            <p className="break-all text-sm">Mã giao dịch: {d.transactionId}</p>
            <p className="font-bold">{d.recipient.displayName}</p>
            <MoneyAmount amount={d.amount} />
            <p className="tnum">
              {d.completedAt
                ? formatVnDateTime(d.completedAt)
                : "Chưa có thông tin thời gian hoàn tất"}
            </p>
            <p>Trạng thái: {transactionStatusLabel(d.status)}</p>
            {d.status === "COMPLETED" && (
              <MarkScamButton nested key={id} id={id} marked={d.isScam} />
            )}
          </>
        )}
      </div>
    </DrawerFrame>
  );
}
