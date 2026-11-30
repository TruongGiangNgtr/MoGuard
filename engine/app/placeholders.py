"""Scaffold placeholders so Backend can integrate before the real logic lands.

Every function here returns schema-valid data but is NOT the business logic:
- score / thresholds: replaced by the behavior module (decision matrix, quantiles, cold start).
- chat: a keyword "mock LLM"; replaced by the LLM adapter. The mock provider
  will stay available for offline tests.
Verification is real rule logic and lives in app/verification.py.
"""

import json
import re
from pathlib import Path

from app import ENGINE_VERSION
from app.schemas import (
    MAX_QUOTE_CHARS,
    ChatAnalyzeRequest,
    ChatAnalyzeResponse,
    ChatSignal,
    ChatSignalType,
    ConfusionMatrix,
    Decision,
    EvaluationResponse,
    Familiarity,
    Mode,
    ScoreRequest,
    ScoreResponse,
    Signal,
    ThresholdSource,
    ThresholdsRequest,
    ThresholdsResponse,
)

PLACEHOLDER_THRESHOLD_UNUSUAL = 5_000_000
PLACEHOLDER_THRESHOLD_GUARDIAN = 15_000_000


def score(request: ScoreRequest) -> ScoreResponse:
    tx = request.transaction
    seen_before = any(h.recipient_key == tx.recipient_key for h in request.history)
    # Placeholder: the real familiarity rule (Spec 5.2, N=3, D=30, 24h window) lands with Phase 2.
    familiarity = Familiarity.PREVIOUS if seen_before else Familiarity.NEW

    signals: list[Signal] = []
    reasons: list[str] = []
    rules: list[str] = []
    if familiarity is Familiarity.NEW:
        signals.append(Signal(code="NEW_RECIPIENT", detail="Chưa từng chuyển cho tài khoản này"))

    red_warning = bool(request.chat_signals)
    decision = Decision.ALLOW
    if red_warning:
        # BR-07: chat evidence can only raise risk; WARN is valid in both modes.
        decision = Decision.WARN
        signals.append(Signal(code="CHAT_SCAM_SIGNALS", detail="Đoạn chat có dấu hiệu lừa đảo"))
        reasons.append("Đoạn chat có dấu hiệu lừa đảo")
        rules.append("BR-07")

    if request.mode is Mode.BASE:
        rules.append("BR-01")

    return ScoreResponse(
        decision=decision,
        familiarity=familiarity,
        compared_amount=tx.amount,
        red_warning=red_warning,
        signals=signals,
        rules_applied=rules,
        reasons=reasons,
        engine_version=ENGINE_VERSION,
    )


def suggest_thresholds(request: ThresholdsRequest) -> ThresholdsResponse:
    usable = [h for h in request.history if not h.marked_scam]  # BR-24
    return ThresholdsResponse(
        threshold_unusual=PLACEHOLDER_THRESHOLD_UNUSUAL,
        threshold_guardian=PLACEHOLDER_THRESHOLD_GUARDIAN,
        source=ThresholdSource.AI if usable else ThresholdSource.DEFAULT,
        based_on_transactions=len(usable),
        personal_weight=0.0,
    )


# Keyword table for the mock LLM only. Lowercase, accented and unaccented forms.
_MOCK_KEYWORDS: dict[ChatSignalType, tuple[str, ...]] = {
    ChatSignalType.AUTHORITY_IMPERSONATION: ("công an", "cong an", "tòa án", "toa an", "viện kiểm sát"),
    ChatSignalType.SAFE_ACCOUNT: ("tạm giữ", "tam giu", "tài khoản an toàn", "tai khoan an toan"),
    ChatSignalType.SECRECY: ("không được nói", "khong duoc noi", "giữ bí mật", "giu bi mat", "không được báo"),
    ChatSignalType.URGENCY: ("ngay lập tức", "ngay lap tuc", "gấp", "trong 30 phút"),
    ChatSignalType.UPFRONT_PAYMENT: ("nạp tiền", "nap tien", "nhận nhiệm vụ", "hoa hồng", "hoa hong"),
    ChatSignalType.INVESTMENT_PROMISE: ("lợi nhuận", "loi nhuan", "cam kết lãi", "x2 tài khoản"),
    ChatSignalType.CREDENTIAL_REQUEST: ("otp", "mật khẩu", "mat khau", "cài ứng dụng", "cai ung dung"),
}

_SENTENCE_SPLIT = re.compile(r"(?<=[.!?\n])\s+")


def analyze_chat(request: ChatAnalyzeRequest) -> ChatAnalyzeResponse:
    if request.images:
        return ChatAnalyzeResponse(
            has_scam_signals=False,
            signals=[],
            summary="(mock) Chưa đọc ảnh ở bản scaffold.",
        )

    sentences = [s.strip() for s in _SENTENCE_SPLIT.split(request.text or "") if s.strip()]
    signals: list[ChatSignal] = []
    for signal_type, keywords in _MOCK_KEYWORDS.items():
        for sentence in sentences:
            if any(k in sentence.lower() for k in keywords):
                signals.append(ChatSignal(type=signal_type, quote=sentence[:MAX_QUOTE_CHARS]))
                break

    summary = (
        "(mock) Đoạn chat có dấu hiệu lừa đảo."
        if signals
        else "(mock) Không phát hiện dấu hiệu lừa đảo rõ ràng."
    )
    return ChatAnalyzeResponse(has_scam_signals=bool(signals), signals=signals, summary=summary)


def evaluation(results_path: Path) -> EvaluationResponse:
    if results_path.is_file():
        return EvaluationResponse.model_validate(json.loads(results_path.read_text(encoding="utf-8")))
    # No test run yet: zeros with testCases = 0 signal "not evaluated", per the 5.6 sample format.
    labels = [Decision.ALLOW, Decision.WARN, Decision.AI_VERIFY, Decision.GUARDIAN_REQUIRED]
    return EvaluationResponse(
        generated_at=None,
        test_cases=0,
        recall=0.0,
        precision=0.0,
        interruption_rate=0.0,
        confusion_matrix=ConfusionMatrix(labels=labels, scam=[0, 0, 0, 0], legit=[0, 0, 0, 0]),
    )
