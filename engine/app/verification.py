"""AI verification, Risk Engine Spec 6.

/verify/questions: the LLM picks 2 ids from the bank; with the mock provider (or any LLM
failure) the default pick is used, so this endpoint never depends on the LLM.
/verify/evaluate: rules E1-E4 only, no LLM.
"""

from app import question_bank
from app.schemas import (
    Familiarity,
    Purpose,
    Question,
    Signal,
    VerifyEvaluateRequest,
    VerifyEvaluateResponse,
    VerifyOutcome,
    VerifyQuestionsRequest,
    VerifyQuestionsResponse,
)

# Fixed templates (Spec 7: reasons never come from the LLM). Each is at most 80 chars.
REASON_CHAT = "Đoạn chat có dấu hiệu của kịch bản lừa đảo"
REASON_RED_FLAG = "Câu trả lời trùng với dấu hiệu của kịch bản lừa đảo"
REASON_AUTHORITY = "Yêu cầu chuyển tiền nhân danh cơ quan nhà nước cần được kiểm tra"
REASON_NO_RED_FLAG = "Câu trả lời chưa có dấu hiệu rủi ro, hãy kiểm tra kỹ người nhận"

_AUTHORITY_CODE = "VERIFY_AUTHORITY_REQUEST"


def pick_questions(request: VerifyQuestionsRequest) -> VerifyQuestionsResponse:
    # The LLM selection (Spec 6.2 step 2) arrives with the LLM adapter; until then the mock
    # provider uses the default order, which is also the fallback for LLM errors.
    picked = question_bank.default_pick(request.purpose.value)
    return VerifyQuestionsResponse(questions=[Question(id=q.id, text=q.text) for q in picked])


def evaluate(request: VerifyEvaluateRequest) -> VerifyEvaluateResponse:
    signals: list[Signal] = []
    reasons: list[str] = []

    for answer in request.answers:
        bank_question = question_bank.BY_ID[answer.id]
        if answer.value.value == bank_question.red_flag:  # E1
            signals.append(
                Signal(code=bank_question.signal_code, detail=f"Câu {answer.id} có câu trả lời trùng dấu hiệu lừa đảo")
            )

    if request.chat_signals:  # E2
        reasons.append(REASON_CHAT)
    if signals:
        reasons.append(REASON_RED_FLAG)

    authority = request.purpose is Purpose.GOVERNMENT and request.score.familiarity is Familiarity.NEW
    if authority:  # E3
        if all(s.code != _AUTHORITY_CODE for s in signals):
            signals.append(Signal(code=_AUTHORITY_CODE, detail="Chuyển tiền theo yêu cầu của cơ quan nhà nước"))
        reasons.append(REASON_AUTHORITY)

    if signals or request.chat_signals:
        # Spec 7 order: chat first, then VERIFY_*; at most 2 reasons.
        return VerifyEvaluateResponse(outcome=VerifyOutcome.GUARDIAN_REQUIRED, reasons=reasons[:2], signals=signals)

    # E4 / BR-06: verification can lower AI_VERIFY by one step only, to WARN.
    return VerifyEvaluateResponse(outcome=VerifyOutcome.WARN, reasons=[REASON_NO_RED_FLAG], signals=[])
