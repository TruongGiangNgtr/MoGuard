// Plain-Vietnamese labels for codes the API returns. Meanings follow
// docs/03-api-contract.md §6 (signal and scenario codes) and SRS §6.1–6.2
// (statuses). Unknown codes fall back to a generic phrase so the UI never
// shows a raw code to the user.

const SIGNAL_LABELS: Record<string, string> = {
  AUTHORITY_IMPERSONATION: "Giả danh cơ quan",
  URGENCY: "Hối thúc chuyển tiền",
  SECRECY: "Yêu cầu giữ bí mật",
  SAFE_ACCOUNT: "Tài khoản tạm giữ",
  UPFRONT_PAYMENT: "Yêu cầu nạp tiền trước",
  INVESTMENT_PROMISE: "Hứa lợi nhuận",
  CREDENTIAL_REQUEST: "Yêu cầu thông tin bảo mật",
  REMOTE_GUIDANCE: "Có người hướng dẫn chuyển tiền từ xa",
  IMPERSONATED_RELATIVE: "Giả làm người thân",
  UNSEEN_GOODS_SERVICE: "Trả tiền cho hàng, dịch vụ chưa xem",
  OTHER: "Dấu hiệu khác",
};

const SCENARIO_LABELS: Record<string, string> = {
  AUTHORITY_IMPERSONATION:
    "Giả danh công an, tòa án, ngân hàng, cơ quan nhà nước",
  ONLINE_JOB: "Việc làm online, nạp tiền làm nhiệm vụ",
  INVESTMENT: "Đầu tư, tiền ảo, lợi nhuận cao",
  FAKE_RELATIVE: "Giả người thân, bạn bè cần tiền gấp",
  DEPOSIT_RENTAL: "Lừa đặt cọc thuê nhà, phòng",
  FAKE_GOODS: "Hàng giả, giả shipper, không giao hàng",
  LOAN_FEE: "Vay tiền online, phải đóng phí trước",
  ROMANCE: "Lừa tình cảm, nhận quà, gửi tiền",
  OTHER_SCAM: "Kịch bản lừa đảo khác",
};

const TRANSACTION_STATUS_LABELS: Record<string, string> = {
  DRAFT: "Đang tạo",
  VERIFYING: "Đang xác minh",
  GUARDIAN_PENDING: "Đang chờ người thân xác nhận",
  APPROVED: "Người thân đã duyệt",
  SELF_CONFIRM_AVAILABLE: "Có thể tự xác nhận",
  AWAITING_PIN: "Chờ nhập PIN",
  COMPLETED: "Hoàn tất",
  CANCELLED: "Đã hủy",
  EXPIRED: "Đã hết hạn",
};

const CHANGE_REQUEST_STATUS_LABELS: Record<string, string> = {
  PENDING: "Đang chờ",
  APPLIED: "Đã áp dụng",
  REJECTED: "Đã từ chối",
  WITHDRAWN: "Đã rút lại",
};

export function signalLabel(code: string | null | undefined): string {
  return (code && SIGNAL_LABELS[code]) || "Dấu hiệu cần lưu ý";
}

/** Returns null for NONE/empty so callers can hide the line entirely. */
export function scenarioLabel(code: string | null | undefined): string | null {
  if (!code || code === "NONE") return null;
  return SCENARIO_LABELS[code] ?? "Kịch bản lừa đảo khác";
}

export function transactionStatusLabel(code: string | null | undefined): string {
  return (code && TRANSACTION_STATUS_LABELS[code]) || "Đang cập nhật";
}

export function changeRequestStatusLabel(
  code: string | null | undefined,
): string {
  return (code && CHANGE_REQUEST_STATUS_LABELS[code]) || "Đang cập nhật";
}
