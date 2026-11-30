"""One real /verify/analyze call with story S4 (Test Plan 5.1), to check the LLM key after Spec 10.1.

Costs one Haiku call (roughly a tenth of a US cent, Spec 10). Runs only when LLM_API_KEY is set:
  $env:LLM_PROVIDER = "anthropic"; $env:LLM_API_KEY = "<key>"
  .venv\\Scripts\\python -m scripts.llm_smoke_test
Prints the verdict, the outcome and the token counts; never prints the key.
"""

import os
import sys
import time

from app.config import DEFAULT_LLM_MODEL, LLM_EFFORT, LLM_TIMEOUT_SECONDS
from app.llm import LLMUnavailable
from app.llm.anthropic_client import AnthropicClient
from app.schemas import VerifyAnalyzeRequest
from app.verification import analyze

STORY_S4 = (
    "Em được một chị trên Facebook nhận làm cộng tác viên chốt đơn online. Nhiệm vụ đầu em được trả "
    "hoa hồng rồi, giờ chị ấy bảo phải nạp 2 triệu để nhận nhiệm vụ lớn, làm xong sẽ trả lại cả gốc lẫn thưởng."
)

# Scenario 4: BAO (20) sends 2,000,000 to SCAM-JOB, /score said AI_VERIFY. Demo data only (BR-31).
REQUEST_S4 = {
    "requestId": "smoke-s4",
    "purpose": "ONLINE_JOB",
    "story": {"text": STORY_S4, "images": []},
    "user": {"ageYears": 20, "accountAgeDays": 365},
    "settings": {"thresholdUnusual": 1000000, "thresholdGuardian": 5000000, "thresholdSource": "AI"},
    "transaction": {
        "recipientKey": "B:TCB:999902458812",
        "recipientType": "BANK",
        "amount": 2000000,
        "note": "",
        "createdAt": "2026-12-01T07:05:00Z",
    },
    "history": [
        {"recipientKey": "B:BIDV:999900000000", "amount": 2500000, "completedAt": "2026-11-01T03:00:00Z"},
        {"recipientKey": "B:ACB:999900000011", "amount": 80000, "completedAt": "2026-11-05T05:00:00Z"},
        {"recipientKey": "B:ACB:999900000011", "amount": 120000, "completedAt": "2026-11-12T11:00:00Z"},
    ],
    "memories": [
        {"recipientKey": "B:BIDV:999900000000", "purpose": "DEPOSIT_SERVICE", "relation": "LANDLORD", "isRecurring": True, "scenarioType": "NONE"}
    ],
    "score": {
        "decision": "AI_VERIFY",
        "familiarity": "NEW",
        "comparedAmount": 2000000,
        "redWarning": False,
        "signals": [{"code": "NEW_RECIPIENT", "detail": "x"}, {"code": "AMOUNT_ABOVE_UNUSUAL", "detail": "x"}],
    },
    "chatSignals": [],
}


def main() -> int:
    api_key = os.getenv("LLM_API_KEY", "").strip()
    if not api_key:
        print("LLM_API_KEY is not set; nothing was sent.", file=sys.stderr)
        return 2
    model = os.getenv("LLM_MODEL", "").strip() or DEFAULT_LLM_MODEL
    llm = AnthropicClient(api_key=api_key, model=model, effort=LLM_EFFORT, timeout_seconds=LLM_TIMEOUT_SECONDS)

    started = time.perf_counter()
    try:
        response, result = analyze(VerifyAnalyzeRequest.model_validate(REQUEST_S4), llm)
    except LLMUnavailable as exc:
        print(f"LLM_UNAVAILABLE: {exc}", file=sys.stderr)
        return 1
    elapsed = time.perf_counter() - started

    print(f"model          {model}")
    print(f"verdict        {response.verdict.value} (expected SCAM_LIKELY)")
    print(f"scenarioType   {response.scenario_type.value}")
    print(f"outcome        {response.outcome.value}, aiHold={response.ai_hold}")
    print(f"signals        {[s.type.value for s in response.signals]}")
    print(f"reasons        {response.reasons}")
    print(f"tokens         input={result.input_tokens} output={result.output_tokens}")
    print(f"seconds        {elapsed:.1f}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
