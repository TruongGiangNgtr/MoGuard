import { DrawerFrame } from "./DrawerFrame";
export function ReductionConfirm({
  open,
  title,
  hours,
  pending,
  error,
  children,
  onClose,
  onConfirm,
}: {
  open: boolean;
  title: string;
  hours?: number;
  pending: boolean;
  error?: string;
  children?: import("react").ReactNode;
  onClose: () => void;
  onConfirm: () => void;
}) {
  return (
    <DrawerFrame
      open={open}
      onOpenChange={(v) => {
        if (!v && !pending) onClose();
      }}
      title={title}
      description="Cài đặt cũ vẫn áp dụng đầy đủ trong thời gian chờ."
      height="65dvh"
    >
      <div className="space-y-4">
        {children}
        <p>
          Cần 1 người thân đồng ý để áp dụng ngay, hoặc tự có hiệu lực sau{" "}
          {hours ?? "…"} giờ nếu không ai phản hồi. Nếu người thân từ chối, yêu
          cầu sẽ bị hủy.
        </p>
        {error && (
          <p role="alert" className="text-red-800">
            {error}
          </p>
        )}
        <button
          className="mg-button mg-primary pressable w-full"
          disabled={pending || hours === undefined}
          onClick={onConfirm}
        >
          {pending ? "Đang gửi…" : "Gửi yêu cầu"}
        </button>
        <button
          className="mg-button mg-secondary pressable w-full"
          disabled={pending}
          onClick={onClose}
        >
          Giữ cài đặt hiện tại
        </button>
      </div>
    </DrawerFrame>
  );
}
