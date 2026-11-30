"""Fixed reason templates, Risk Engine Spec 7 and BR-35.

Reasons never come from the LLM. Every line is neutral (it describes signs, it does not accuse
the recipient), has no link, never mentions OTP or passwords, and is at most 80 characters.
"""

from app.schemas import BehaviorSignalCode as Code
from app.schemas import ChatSignal, ChatSignalType, Decision, ScenarioType, Signal, Verdict, VerifyOutcome

MAX_REASONS = 2

# Guardians read reasons too (FR-GRD-04), so no line speaks to "bạn".
PLAUSIBLE_WARN_LINE = "Câu chuyện hợp lý, chưa thấy dấu hiệu lừa đảo"
PLAUSIBLE_GUARDIAN_LINE = "Câu chuyện hợp lý, nhưng giao dịch vẫn cần người thân xác nhận"
UNCERTAIN_LINE = "Thông tin chưa đủ để chắc chắn giao dịch an toàn"

SCENARIO_LINES = {
    ScenarioType.AUTHORITY_IMPERSONATION: "Câu chuyện có dấu hiệu giống kịch bản giả danh cơ quan nhà nước",
    ScenarioType.ONLINE_JOB: "Câu chuyện có dấu hiệu giống kịch bản lừa đảo việc làm online",
    ScenarioType.INVESTMENT: "Câu chuyện có dấu hiệu giống kịch bản lừa đảo đầu tư",
    ScenarioType.FAKE_RELATIVE: "Câu chuyện có dấu hiệu giống kịch bản giả người thân nhờ chuyển tiền",
    ScenarioType.DEPOSIT_RENTAL: "Câu chuyện có dấu hiệu giống kịch bản lừa đảo đặt cọc thuê nhà",
    ScenarioType.FAKE_GOODS: "Câu chuyện có dấu hiệu giống kịch bản lừa đảo mua bán, giao hàng",
    ScenarioType.LOAN_FEE: "Câu chuyện có dấu hiệu giống kịch bản vay tiền phải đóng phí trước",
    ScenarioType.ROMANCE: "Câu chuyện có dấu hiệu giống kịch bản lừa đảo tình cảm, nhận quà",
    ScenarioType.OTHER_SCAM: "Câu chuyện có dấu hiệu giống một kịch bản lừa đảo",
    ScenarioType.NONE: "Câu chuyện có dấu hiệu giống một kịch bản lừa đảo",
}

# Second line for a story with signs; OTHER has no line of its own.
STORY_SIGNAL_LINES = {
    ChatSignalType.AUTHORITY_IMPERSONATION: "Người yêu cầu chuyển tiền tự giới thiệu là cơ quan nhà nước",
    ChatSignalType.URGENCY: "Bị hối thúc phải chuyển gấp",
    ChatSignalType.SECRECY: "Được dặn giữ bí mật, không kể với người thân",
    ChatSignalType.SAFE_ACCOUNT: "Tiền được yêu cầu chuyển vào tài khoản để tạm giữ hoặc xác minh",
    ChatSignalType.UPFRONT_PAYMENT: "Phải nạp tiền trước để nhận nhiệm vụ, hoa hồng hoặc khoản vay",
    ChatSignalType.INVESTMENT_PROMISE: "Có lời hứa lợi nhuận cao hoặc chắc chắn",
    ChatSignalType.CREDENTIAL_REQUEST: "Có yêu cầu cung cấp thông tin đăng nhập hoặc cài ứng dụng lạ",
    ChatSignalType.REMOTE_GUIDANCE: "Có người hướng dẫn chuyển khoản từ xa",
    ChatSignalType.IMPERSONATED_RELATIVE: "Người nhắn tự nhận là người thân nhưng dùng tài khoản hoặc số mới",
    ChatSignalType.UNSEEN_GOODS_SERVICE: "Khoản tiền trả cho hàng, phòng hoặc dịch vụ chưa được xem tận nơi",
}

AMOUNT_TIMES_LINE = "Số tiền gấp {x} lần mức thường chuyển"

# Spec 7 priority after the story: chat, then behavior codes, auxiliary signals last.
SIGNAL_LINES: list[tuple[Code, str]] = [
    (Code.CHAT_SCAM_SIGNALS, "Đoạn chat có dấu hiệu giống kịch bản lừa đảo"),
    (Code.AMOUNT_ABOVE_GUARDIAN, "Số tiền vượt mức cần người thân xác nhận"),
    (Code.CUMULATIVE_24H, "Tổng tiền chuyển cho tài khoản này trong 24 giờ vượt ngưỡng"),
    (Code.RISKY_NOTE, "Nội dung chuyển khoản có cụm từ thường gặp trong lừa đảo"),
    (Code.AMOUNT_ABOVE_UNUSUAL, "Số tiền cao hơn mức thường chuyển"),
    (Code.FAMILIAR_ABOVE_USUAL, "Số tiền cao hơn mức thường chuyển cho người nhận này"),
    (Code.NEW_RECIPIENT, "Chưa từng chuyển tiền cho tài khoản này"),
    (Code.UNUSUAL_HOUR, "Giao dịch vào giờ ít khi chuyển tiền"),
    (Code.HIGH_FREQUENCY, "Nhiều giao dịch liên tiếp tới người nhận chưa quen"),
    (Code.NEW_ACCOUNT, "Tài khoản ví mới mở chưa lâu"),
]

# A sign that only restates the scenario line is skipped on line 2.
SAME_MEANING = {
    ScenarioType.AUTHORITY_IMPERSONATION: ChatSignalType.AUTHORITY_IMPERSONATION,
    ScenarioType.INVESTMENT: ChatSignalType.INVESTMENT_PROMISE,
    ScenarioType.FAKE_RELATIVE: ChatSignalType.IMPERSONATED_RELATIVE,
}

ALL_TEMPLATES = (
    [PLAUSIBLE_WARN_LINE, PLAUSIBLE_GUARDIAN_LINE, UNCERTAIN_LINE]
    + list(SCENARIO_LINES.values())
    + list(STORY_SIGNAL_LINES.values())
    + [line for _, line in SIGNAL_LINES]
    + [AMOUNT_TIMES_LINE.format(x=999)]
)


def _behavior_lines(score_signals: list[Signal], chat_signals: list[ChatSignal], amount_times: int | None) -> list[str]:
    codes = {s.code for s in score_signals}
    if chat_signals:
        codes.add(Code.CHAT_SCAM_SIGNALS.value)
    lines = []
    for code, line in SIGNAL_LINES:
        if code.value not in codes:
            continue
        # Spec 7: "gấp x lần" only when there is a history median; below 2x it reads oddly.
        if code is Code.AMOUNT_ABOVE_GUARDIAN and amount_times is not None and amount_times >= 2:
            line = AMOUNT_TIMES_LINE.format(x=amount_times)
        lines.append(line)
    return lines


def for_verification(
    verdict: Verdict,
    outcome: VerifyOutcome,
    scenario_type: ScenarioType,
    story_signals: list[ChatSignal],
    score_signals: list[Signal],
    chat_signals: list[ChatSignal],
    amount_times: int | None,
) -> list[str]:
    """Spec 7 order: the story first, then chat, then the /score signals."""
    lines: list[str] = []
    skipped = None
    if verdict is Verdict.SCAM_LIKELY:
        lines.append(SCENARIO_LINES[scenario_type])
        skipped = SAME_MEANING.get(scenario_type)
    elif verdict is Verdict.PLAUSIBLE:
        lines.append(PLAUSIBLE_WARN_LINE if outcome is VerifyOutcome.WARN else PLAUSIBLE_GUARDIAN_LINE)
    else:
        lines.append(UNCERTAIN_LINE)
    lines += [STORY_SIGNAL_LINES[s.type] for s in story_signals if s.type in STORY_SIGNAL_LINES and s.type is not skipped]
    lines += _behavior_lines(score_signals, chat_signals, amount_times)

    unique: list[str] = []
    for line in lines:
        if line not in unique:
            unique.append(line)
    return unique[:MAX_REASONS]


def for_score(decision: Decision, signals: list[Signal], amount_times: int | None) -> list[str]:
    """Spec 7 for /score: ALLOW has no reason; otherwise the signal lines in priority order."""
    if decision is Decision.ALLOW:
        return []
    return _behavior_lines(signals, [], amount_times)[:MAX_REASONS]
