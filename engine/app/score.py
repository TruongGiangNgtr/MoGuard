"""POST /score, Risk Engine Spec 5 (statistics and rules only, no LLM).

Steps of Spec 5.1: prepare history, familiarity, compared amount, decision matrix, signals,
escalation R1-R3, BASE collapse (BR-01), reasons (Spec 7).
"""

import unicodedata
from datetime import datetime, timedelta
from fractions import Fraction
from statistics import median

from app import ENGINE_VERSION, config, reasons
from app import history as history_prep
from app.schemas import (
    BehaviorSignalCode as Code,
    ChatSignalType,
    Decision,
    Familiarity,
    HistoryItem,
    Mode,
    ScoreRequest,
    ScoreResponse,
    Signal,
)
from app.thresholds import defaults, percentile

ORDER = [Decision.ALLOW, Decision.WARN, Decision.AI_VERIFY, Decision.GUARDIAN_REQUIRED]
AUXILIARY_CODES = {c.value for c in (Code.UNUSUAL_HOUR, Code.HIGH_FREQUENCY, Code.RISKY_NOTE, Code.NEW_ACCOUNT)}

CHAT_DETAILS = {
    ChatSignalType.AUTHORITY_IMPERSONATION: "Đoạn chat có dấu hiệu giả danh cơ quan nhà nước",
    ChatSignalType.URGENCY: "Đoạn chat hối thúc chuyển gấp",
    ChatSignalType.SECRECY: "Đoạn chat dặn giữ bí mật",
    ChatSignalType.SAFE_ACCOUNT: "Đoạn chat yêu cầu chuyển vào tài khoản tạm giữ",
    ChatSignalType.UPFRONT_PAYMENT: "Đoạn chat yêu cầu nạp tiền trước",
    ChatSignalType.INVESTMENT_PROMISE: "Đoạn chat hứa lợi nhuận cao",
    ChatSignalType.CREDENTIAL_REQUEST: "Đoạn chat xin thông tin đăng nhập hoặc cài ứng dụng lạ",
    ChatSignalType.REMOTE_GUIDANCE: "Đoạn chat có người hướng dẫn chuyển khoản từ xa",
    ChatSignalType.IMPERSONATED_RELATIVE: "Đoạn chat có người tự nhận là người thân",
    ChatSignalType.UNSEEN_GOODS_SERVICE: "Đoạn chat đòi trả tiền cho hàng hoặc dịch vụ chưa xem",
    ChatSignalType.OTHER: "Đoạn chat có dấu hiệu lừa đảo",
}


def normalize(text: str) -> str:
    """Spec 5.7: lowercase, strip Vietnamese accents (đ -> d), collapse spaces."""
    decomposed = unicodedata.normalize("NFD", text.lower().replace("đ", "d"))
    stripped = "".join(c for c in decomposed if unicodedata.category(c) != "Mn")
    return " ".join(stripped.split())


def risky_phrase(note: str | None) -> str | None:
    """Whole-phrase match only, so "dau tu" does not fire inside a longer word (Spec 5.7)."""
    padded = f" {normalize(note or '')} "
    return next((p for p in config.RISKY_NOTE_PHRASES if f" {p} " in padded), None)


def familiarity_of(rows: list[HistoryItem], recipient_key: str, as_of: datetime) -> Familiarity:
    """Spec 5.2: only transfers completed before the 24 hours preceding `as_of` count."""
    cutoff = as_of - timedelta(hours=config.FAMILIAR_EXCLUDE_HOURS)
    times = [h.completed_at for h in rows if h.recipient_key == recipient_key and h.completed_at < cutoff]
    if not times:
        return Familiarity.NEW
    if len(times) >= config.FAMILIAR_MIN_COUNT and max(times) - min(times) >= timedelta(days=config.FAMILIAR_MIN_SPAN_DAYS):
        return Familiarity.FAMILIAR
    return Familiarity.PREVIOUS


def familiar_threshold(amounts: list[int]) -> Fraction:
    """P-05: max(2 x median, P90) of the amounts sent to this recipient."""
    return max(config.FAMILIAR_MEDIAN_FACTOR * Fraction(median(amounts)), percentile(amounts, config.UNUSUAL_PERCENTILE))


def _unusual_hour(rows: list[HistoryItem], created_at: datetime) -> bool:
    def is_night(moment: datetime) -> bool:
        hour = history_prep.vietnam_hour(moment)
        return hour >= config.UNUSUAL_HOUR_START or hour < config.UNUSUAL_HOUR_END

    if len(rows) < config.UNUSUAL_HOUR_MIN_HISTORY or not is_night(created_at):
        return False
    return sum(is_night(h.completed_at) for h in rows) / len(rows) < config.UNUSUAL_HOUR_MAX_SHARE


def _high_frequency(rows: list[HistoryItem], amount: int, created_at: datetime) -> bool:
    """P-11: >= 2 completed transfers to non-familiar recipients in the last 60 minutes, amount not falling."""
    start = created_at - timedelta(minutes=config.HIGH_FREQUENCY_WINDOW_MINUTES)
    recent = [h for h in rows if start <= h.completed_at <= created_at]
    to_unfamiliar = [h for h in recent if familiarity_of(rows, h.recipient_key, h.completed_at) is not Familiarity.FAMILIAR]
    if len(to_unfamiliar) < config.HIGH_FREQUENCY_MIN_COUNT:
        return False
    previous = max(rows, key=lambda h: h.completed_at)  # rows only hold transfers up to created_at
    return amount >= previous.amount


def _raise(decision: Decision) -> Decision:
    return ORDER[min(ORDER.index(decision) + 1, len(ORDER) - 1)]


def score(request: ScoreRequest) -> ScoreResponse:
    tx = request.transaction
    rows = history_prep.prepare(request.history, tx.created_at)
    familiarity = familiarity_of(rows, tx.recipient_key, tx.created_at)
    signals: list[Signal] = []
    rules: list[str] = []

    to_recipient = [h for h in rows if h.recipient_key == tx.recipient_key]
    window_start = tx.created_at - timedelta(hours=config.CUMULATIVE_WINDOW_HOURS)
    recent_sum = sum(h.amount for h in to_recipient if h.completed_at >= window_start)

    # Spec 5.3 and 5.4: compared amount and the matrix.
    if familiarity is Familiarity.FAMILIAR:
        compared = tx.amount
        if tx.amount >= familiar_threshold([h.amount for h in to_recipient]):
            base = Decision.WARN
            signals.append(Signal(code=Code.FAMILIAR_ABOVE_USUAL.value, detail="Số tiền cao hơn mức thường chuyển cho người nhận này"))
        else:
            base = Decision.ALLOW
    else:
        compared = tx.amount + recent_sum if familiarity is Familiarity.NEW else tx.amount
        default_unusual, default_guardian = defaults(request.user.age_years, request.settings.usual_amount_answer)
        unusual = request.settings.threshold_unusual or default_unusual
        guardian = request.settings.threshold_guardian or default_guardian
        if familiarity is Familiarity.NEW:
            signals.append(Signal(code=Code.NEW_RECIPIENT.value, detail="Chưa từng chuyển cho tài khoản này"))
        if compared >= guardian:
            signals.append(Signal(code=Code.AMOUNT_ABOVE_GUARDIAN.value, detail="Số tiền vượt mức cần người thân xác nhận"))
            base = Decision.GUARDIAN_REQUIRED if familiarity is Familiarity.NEW else Decision.AI_VERIFY
        elif compared >= unusual:
            signals.append(Signal(code=Code.AMOUNT_ABOVE_UNUSUAL.value, detail="Số tiền vượt mức thường chuyển"))
            base = Decision.AI_VERIFY
        else:
            base = Decision.ALLOW
        if familiarity is Familiarity.NEW and recent_sum > 0 and any(
            compared >= limit > tx.amount for limit in (unusual, guardian)
        ):
            signals.append(Signal(code=Code.CUMULATIVE_24H.value, detail="Tổng tiền chuyển cho tài khoản này trong 24 giờ vượt ngưỡng"))
            rules.append("BR-05")
    if base is not Decision.ALLOW:
        rules.insert(0, "BR-04")

    # Spec 5.5: auxiliary signals.
    if _unusual_hour(rows, tx.created_at):
        signals.append(Signal(code=Code.UNUSUAL_HOUR.value, detail="Giao dịch vào giờ ít khi chuyển tiền"))
    if _high_frequency(rows, tx.amount, tx.created_at):
        signals.append(Signal(code=Code.HIGH_FREQUENCY.value, detail="Nhiều giao dịch liên tiếp tới người nhận chưa quen"))
    phrase = risky_phrase(tx.note)
    if phrase:
        signals.append(Signal(code=Code.RISKY_NOTE.value, detail=f"Nội dung có cụm '{phrase}'"))
    if request.user.account_age_days < config.NEW_ACCOUNT_DAYS:
        signals.append(Signal(code=Code.NEW_ACCOUNT.value, detail="Tài khoản ví mới mở chưa lâu"))
    if request.chat_signals:
        signals.append(Signal(code=Code.CHAT_SCAM_SIGNALS.value, detail=CHAT_DETAILS[request.chat_signals[0].type]))

    # Spec 5.6: R1 chat, R2 auxiliary signals, R3 familiar cap; never above GUARDIAN_REQUIRED.
    decision = base
    red_warning = bool(request.chat_signals)
    if red_warning:
        decision = _raise(decision)
        rules.append("BR-07")
    auxiliary_count = sum(s.code in AUXILIARY_CODES for s in signals)
    if auxiliary_count >= config.AUXILIARY_SIGNALS_TO_RAISE:
        decision = _raise(decision)
        if "BR-04" not in rules:
            rules.insert(0, "BR-04")
    if familiarity is Familiarity.FAMILIAR and ORDER.index(decision) > ORDER.index(Decision.WARN):
        decision = Decision.WARN

    # Step 7, BR-01: the base layer shows at most WARN; redWarning stays for the red display.
    if request.mode is Mode.BASE and ORDER.index(decision) > ORDER.index(Decision.WARN):
        decision = Decision.WARN
        rules.append("BR-01")

    all_amounts = [h.amount for h in rows]
    times = round(compared / median(all_amounts)) if all_amounts else None
    return ScoreResponse(
        decision=decision,
        familiarity=familiarity,
        compared_amount=compared,
        red_warning=red_warning,
        signals=signals,
        rules_applied=rules,
        reasons=reasons.for_score(decision, signals, times),
        engine_version=ENGINE_VERSION,
    )
