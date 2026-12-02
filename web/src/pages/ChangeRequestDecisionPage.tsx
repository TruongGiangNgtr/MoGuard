import { useRef, useState } from "react";
import { useNavigate, useParams } from "react-router-dom";
import {
  MobileShell,
  PageHeader,
  MoneyAmount,
  StatusBadge,
} from "@/components";
import { useChangeActions, useChangeRequestDetail } from "@/hooks/usePhase7";
import { useClock, remaining } from "@/hooks/useGuardianFlow";
import { changeLabels } from "@/lib/protectionApi";
import { ApiError, errorMessage } from "@/lib/api";
import { formatVnDateTime } from "@/lib/format";
import { changeRequestStatusLabel } from "@/lib/labels";
export default function Route() {
  const { requestId = "" } = useParams();
  return <Decision key={requestId} id={requestId} />;
}
function Decision({ id }: { id: string }) {
  const nav = useNavigate();
  const q = useChangeRequestDetail(id);
  const mutation = useChangeActions();
  const now = useClock();
  const [blocked, setBlocked] = useState("");
  const [error, setError] = useState("");
  const lock = useRef(false);
  const d = q.data;
  const payload = d?.payload;
  const complete =
    !!d?.protectedUser?.name &&
    (d.changeType === "DISABLE_SAFE_MODE" ||
      (d.changeType === "RAISE_THRESHOLD" &&
        (payload?.thresholdUnusual !== undefined ||
          payload?.thresholdGuardian !== undefined)) ||
      (d.changeType === "SHORTEN_WAIT" && payload?.waitMinutes !== undefined) ||
      (d.changeType === "REMOVE_GUARDIAN" && !!payload?.guardianName));
  const can =
    d?.status === "PENDING" &&
    remaining(d.autoApplyAt, now) > 0 &&
    d.canDecide !== false &&
    !blocked &&
    !q.isError &&
    complete;
  async function decide(decision: "APPROVE" | "REJECT") {
    if (lock.current || !can) return;
    lock.current = true;
    setError("");
    try {
      await mutation.mutateAsync({ action: "decide", id, decision });
      setBlocked("Yêu cầu đã được xử lý.");
    } catch (e) {
      const text =
        e instanceof ApiError && e.status === 403
          ? "Bạn không có quyền duyệt yêu cầu này."
          : e instanceof ApiError && e.code === "REQUEST_ALREADY_DECIDED"
            ? "Yêu cầu đã được người thân khác xử lý."
            : e instanceof ApiError && e.code === "INVALID_STATE"
              ? "Yêu cầu đã hết hiệu lực hoặc đã được rút lại."
              : errorMessage(e);
      setError(text);
      if (e instanceof ApiError && [403, 409].includes(e.status))
        setBlocked(text);
      void q.refetch();
    } finally {
      lock.current = false;
    }
  }
  return (
    <MobileShell
      header={
        <PageHeader
          title="Yêu cầu giảm bảo vệ"
          onBack={() => nav("/notifications")}
        />
      }
      footer={
        can ? (
          <div className="grid grid-cols-2 gap-3 p-4">
            <button
              className="mg-button mg-secondary pressable"
              disabled={mutation.isPending}
              onClick={() => void decide("REJECT")}
            >
              Từ chối
            </button>
            <button
              className="mg-button mg-primary pressable"
              disabled={mutation.isPending}
              onClick={() => void decide("APPROVE")}
            >
              Đồng ý
            </button>
          </div>
        ) : undefined
      }
    >
      <div className="space-y-4 p-4">
        {q.isPending && <p role="status">Đang tải yêu cầu…</p>}
        {q.isError && (
          <div role="alert">
            {q.error instanceof ApiError && q.error.status === 403
              ? "Bạn không có quyền xem yêu cầu này. Người bị xin xóa không được duyệt khi còn người thân khác."
              : errorMessage(q.error)}
            <button
              className="mg-button mg-secondary pressable"
              onClick={() => void q.refetch()}
            >
              Thử lại
            </button>
          </div>
        )}
        {d && !q.isError && (
          <>
            <StatusBadge
              variant="guardian-pending"
              label={changeRequestStatusLabel(d.status)}
            />
            <section className="transfer-card space-y-3">
              <h2 className="text-lg font-bold">
                {changeLabels[d.changeType] ?? "Thay đổi cài đặt bảo vệ"}
              </h2>
              <p>
                Người gửi:{" "}
                {d.protectedUser?.name ?? "Chưa có thông tin"}
              </p>
              {payload?.thresholdUnusual !== undefined && (
                <p>
                  Ngưỡng bất thường mới:{" "}
                  <MoneyAmount amount={payload.thresholdUnusual} />
                </p>
              )}
              {payload?.thresholdGuardian !== undefined && (
                <p>
                  Ngưỡng người thân mới:{" "}
                  <MoneyAmount amount={payload.thresholdGuardian} />
                </p>
              )}
              {payload?.waitMinutes !== undefined && (
                <p className="tnum">
                  Khoảng chờ mới: {payload.waitMinutes} phút
                </p>
              )}
              {payload?.guardianName && (
                <p>Người thân xin xóa: {payload.guardianName}</p>
              )}
              <p className="tnum">
                Tự áp dụng: {formatVnDateTime(d.autoApplyAt)}
              </p>
              <p className="text-sm">
                Đồng ý sẽ áp dụng ngay. Từ chối sẽ hủy yêu cầu. Trong thời gian
                chờ, cài đặt cũ vẫn áp dụng.
              </p>
            </section>
            {!complete && (
              <p role="alert">
                Chưa có đủ thông tin người gửi và chi tiết thay đổi. Chưa thể
                duyệt yêu cầu.
              </p>
            )}
            {!can && (
              <p role="status">
                {blocked ||
                  (d.status === "PENDING" && remaining(d.autoApplyAt, now) === 0
                    ? "Đã tới hạn tự áp dụng; hệ thống đang cập nhật."
                    : d.canDecide === false
                      ? "Bạn không được duyệt yêu cầu này."
                      : "Yêu cầu không sẵn sàng để duyệt.")}
              </p>
            )}
          </>
        )}
        {error && (
          <p role="alert" className="text-red-800">
            {error}
          </p>
        )}
      </div>
    </MobileShell>
  );
}
