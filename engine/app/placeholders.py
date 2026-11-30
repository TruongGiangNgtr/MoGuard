"""Scaffold placeholders so Backend can integrate before the real logic lands.

Every function here returns schema-valid data but is NOT the business logic:
- score: replaced by the behavior module (decision matrix, familiarity, escalation).
Thresholds, chat reading and AI verification are real and live in app/thresholds.py, app/chat.py and app/verification.py.
"""

import json
from pathlib import Path

from app import ENGINE_VERSION
from app.schemas import (
    Decision,
    EvaluationResponse,
    Familiarity,
    Mode,
    ScoreRequest,
    ScoreResponse,
    Signal,
)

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


def evaluation(results_path: Path) -> EvaluationResponse:
    if results_path.is_file():
        return EvaluationResponse.model_validate(json.loads(results_path.read_text(encoding="utf-8")))
    # No test-set run yet: testCases = 0, generatedAt and every number null (not a fake 0.0).
    return EvaluationResponse()
