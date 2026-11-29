"""Scaffold placeholders so Backend can integrate before the real logic lands.

Every function here returns schema-valid data but is NOT the business logic:
- score / thresholds: replaced by the behavior module (decision matrix, quantiles, cold start).
- chat / verify: a keyword "mock LLM"; replaced by the LLM adapter. The mock provider
  will stay available for offline tests.
None of the numbers here are decided parameters (OPEN-01..03 are still open).
"""

import json
import re
from pathlib import Path

from app import ENGINE_VERSION
from app.schemas import (
    MAX_QUOTE_CHARS,
    AnswerValue,
    ChatAnalyzeRequest,
    ChatAnalyzeResponse,
    ChatSignal,
    ChatSignalType,
    ConfusionMatrix,
    Decision,
    EvaluationResponse,
    Familiarity,
    Mode,
    Purpose,
    Question,
    ScoreRequest,
    ScoreResponse,
    Signal,
    ThresholdSource,
    ThresholdsRequest,
    ThresholdsResponse,
    VerifyEvaluateRequest,
    VerifyEvaluateResponse,
    VerifyOutcome,
    VerifyQuestionsRequest,
    VerifyQuestionsResponse,
)

PLACEHOLDER_THRESHOLD_UNUSUAL = 5_000_000
PLACEHOLDER_THRESHOLD_GUARDIAN = 15_000_000


def score(request: ScoreRequest) -> ScoreResponse:
    tx = request.transaction
    seen_before = any(h.recipient_key == tx.recipient_key for h in request.history)
    # FAMILIAR needs N and D (OPEN-01), so the placeholder only separates NEW / PREVIOUS.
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


# Every question is phrased so that "YES" is the risky answer.
_MOCK_QUESTIONS: dict[Purpose, tuple[str, str]] = {
    Purpose.GOODS: (
        "Người bán yêu cầu bạn chuyển khoản trước dù chưa từng gặp hoặc chưa nhận hàng?",
        "Người bán hối thúc bạn chuyển ngay để giữ giá hoặc giữ hàng?",
    ),
    Purpose.FAMILY: (
        "Người thân nhờ chuyển tiền qua tin nhắn mà bạn chưa gọi điện kiểm tra được?",
        "Bạn được dặn không kể chuyện này với người khác trong gia đình?",
    ),
    Purpose.DEPOSIT_SERVICE: (
        "Bạn phải đặt cọc trước khi được xem tận nơi hoặc ký hợp đồng?",
        "Bên nhận tiền hối thúc bạn cọc ngay vì có nhiều người khác đang hỏi?",
    ),
    Purpose.INVESTMENT: (
        "Bạn được hứa lợi nhuận cao hoặc chắc chắn không lỗ?",
        "Có người lạ trên mạng đang hướng dẫn bạn nạp tiền đầu tư?",
    ),
    Purpose.GOVERNMENT: (
        "Có người tự xưng cán bộ yêu cầu bạn chuyển tiền vào tài khoản cá nhân?",
        "Bạn được dặn giữ bí mật hoặc đang bị giữ máy liên tục?",
    ),
    Purpose.ONLINE_JOB: (
        "Bạn có phải nạp tiền trước để nhận nhiệm vụ hoặc hoa hồng không?",
        "Có ai đang hướng dẫn bạn chuyển tiền qua điện thoại hoặc tin nhắn không?",
    ),
    Purpose.OTHER: (
        "Có ai đang hướng dẫn bạn chuyển tiền qua điện thoại hoặc tin nhắn không?",
        "Bạn bị hối thúc phải chuyển ngay, không có thời gian kiểm tra?",
    ),
}


def verify_questions(request: VerifyQuestionsRequest) -> VerifyQuestionsResponse:
    first, second = _MOCK_QUESTIONS[request.purpose]
    return VerifyQuestionsResponse(questions=[Question(id="q1", text=first), Question(id="q2", text=second)])


def verify_evaluate(request: VerifyEvaluateRequest) -> VerifyEvaluateResponse:
    risky = [a for a in request.answers if a.value is AnswerValue.YES]
    if risky or request.chat_signals:
        return VerifyEvaluateResponse(
            outcome=VerifyOutcome.GUARDIAN_REQUIRED,
            reasons=["Câu trả lời có dấu hiệu của kịch bản lừa đảo"],
            signals=[Signal(code="VERIFY_RISKY_ANSWER", detail="(mock) Có câu trả lời rủi ro")],
        )
    # BR-06: the best verification can do is lower AI_VERIFY by one step, to WARN.
    return VerifyEvaluateResponse(
        outcome=VerifyOutcome.WARN,
        reasons=["Câu trả lời hợp lý, hãy kiểm tra kỹ người nhận"],
        signals=[],
    )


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
