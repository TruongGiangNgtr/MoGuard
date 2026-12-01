import { ApiError, errorMessage } from "./api";
export function changeError(e: unknown) {
  return e instanceof ApiError && e.code === "CHANGE_REQUEST_PENDING_EXISTS"
    ? "Bạn đang có một yêu cầu giảm bảo vệ chờ xử lý. Hãy rút lại yêu cầu cũ trước khi gửi yêu cầu mới."
    : e instanceof ApiError && e.status === 404
      ? "Backend chưa cung cấp chức năng này hoặc yêu cầu không còn tồn tại."
      : errorMessage(e);
}
