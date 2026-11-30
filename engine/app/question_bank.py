"""Verification question bank, Risk Engine Spec 6.1. Plain data, no imports from schemas."""

from dataclasses import dataclass


@dataclass(frozen=True)
class BankQuestion:
    id: str
    text: str
    red_flag: str  # "YES" or "NO": the answer that matches a scam script
    signal_code: str


GENERAL = (
    BankQuestion("G1", "Có ai đang hướng dẫn bạn chuyển khoản qua điện thoại hoặc tin nhắn không?", "YES", "VERIFY_REMOTE_GUIDANCE"),
    BankQuestion("G2", "Người nhận có dặn bạn giữ bí mật, không kể với người thân không?", "YES", "VERIFY_SECRECY"),
    BankQuestion("G3", "Bạn có được yêu cầu chuyển gấp, nếu không sẽ bị phạt hoặc mất cơ hội không?", "YES", "VERIFY_URGENCY"),
)

# Keyed by Purpose value. Order matters: the first two are the default pick (Spec 6.2 step 3).
BY_PURPOSE: dict[str, tuple[BankQuestion, ...]] = {
    "GOODS": (
        BankQuestion("GD1", "Bạn đã nhận hàng hoặc kiểm tra được hàng trước khi trả tiền chưa?", "NO", "VERIFY_UNSEEN_GOODS"),
        BankQuestion("GD2", "Người bán có yêu cầu chuyển vào tài khoản cá nhân khác tên cửa hàng không?", "YES", "VERIFY_NAME_MISMATCH"),
    ),
    "FAMILY": (
        BankQuestion("FM1", "Bạn đã gọi điện hoặc gọi video trực tiếp cho người thân để xác nhận chưa?", "NO", "VERIFY_UNCONFIRMED_RELATIVE"),
        BankQuestion("FM2", "Người thân nhắn bằng tài khoản mới hoặc số điện thoại lạ phải không?", "YES", "VERIFY_NEW_CONTACT_CHANNEL"),
    ),
    "DEPOSIT_SERVICE": (
        BankQuestion("DS1", "Bạn đã xem trực tiếp nơi ở, sản phẩm hoặc gặp người cung cấp dịch vụ chưa?", "NO", "VERIFY_UNSEEN_SERVICE"),
        BankQuestion("DS2", "Bạn có hợp đồng hoặc giấy tờ ghi rõ khoản đặt cọc không?", "NO", "VERIFY_NO_CONTRACT"),
    ),
    "INVESTMENT": (
        BankQuestion("IV1", "Bạn có được hứa lợi nhuận cao hoặc cam kết không lỗ không?", "YES", "VERIFY_GUARANTEED_PROFIT"),
        BankQuestion("IV2", "Bạn biết đến cơ hội này qua nhóm chat hoặc người lạ trên mạng phải không?", "YES", "VERIFY_STRANGER_REFERRAL"),
    ),
    "GOVERNMENT": (
        BankQuestion("GV1", "Có người tự xưng công an, tòa án, ngân hàng hoặc cơ quan thuế yêu cầu bạn chuyển tiền không?", "YES", "VERIFY_AUTHORITY_REQUEST"),
        BankQuestion("GV2", "Bạn được yêu cầu chuyển vào tài khoản để \"tạm giữ\" hoặc \"xác minh\" không?", "YES", "VERIFY_SAFE_ACCOUNT"),
    ),
    "ONLINE_JOB": (
        BankQuestion("OJ1", "Bạn có phải nạp tiền trước để nhận nhiệm vụ hoặc hoa hồng không?", "YES", "VERIFY_UPFRONT_PAYMENT"),
        BankQuestion("OJ2", "Bạn được hứa trả lại tiền gốc kèm tiền thưởng sau khi hoàn thành nhiệm vụ phải không?", "YES", "VERIFY_TASK_REFUND_PROMISE"),
    ),
    "OTHER": (),  # general questions only
}

BY_ID: dict[str, BankQuestion] = {q.id: q for q in GENERAL} | {
    q.id: q for questions in BY_PURPOSE.values() for q in questions
}


def candidates(purpose: str) -> tuple[BankQuestion, ...]:
    """Spec 6.2 step 1: the purpose's questions first, then the general ones."""
    return BY_PURPOSE[purpose] + GENERAL


def default_pick(purpose: str) -> tuple[BankQuestion, BankQuestion]:
    """Spec 6.2 step 3: first two of the purpose; OTHER uses G1, G2."""
    first, second = candidates(purpose)[:2]
    return first, second
