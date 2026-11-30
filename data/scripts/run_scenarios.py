"""Run /score on demo scenarios 1-8 (Data Model 8.3) against the generated seed.

Amounts follow Test Plan 4 / DEC-35: below U, between U and G, or from G, at least 20% away from
each boundary, rounded to 100,000. Scenarios 1 and 2 keep their fixed amounts (familiar recipient).

Usage (from the repo root, engine venv):
  engine\\.venv\\Scripts\\python -I data/scripts/run_scenarios.py
"""

import json
import math
import sys
from datetime import datetime, timedelta, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "engine"))

from app.schemas import ScoreRequest  # noqa: E402
from app.score import score  # noqa: E402

SEED = ROOT / "data" / "seed" / "moguard-seed.json"
LOAD = datetime(2026, 12, 1, 7, 5, tzinfo=timezone.utc)  # 14:05 Vietnam time, a normal hour
STEP = 100_000


def round_step(value: float) -> int:
    return int(round(value / STEP) * STEP)


def amount_for(region: str, unusual: int, guardian: int, fixed: int | None = None) -> int:
    if fixed:
        return fixed
    if region == "below":
        return round_step(unusual * 0.5)
    if region == "between":
        value = round_step(math.sqrt(unusual * guardian))
        assert unusual * 1.2 <= value <= guardian * 0.8, (unusual, guardian, value)
        return value
    return max(50_000_000, round_step(guardian * 1.5))


SCENARIOS = [
    # id, persona, recipient key, region, fixed amount, mode, note, chat signals, expected /score
    ("1", "LAN", "W:0900000002", None, 3_000_000, "SAFE", "Gui con", [], "ALLOW"),
    ("2", "LAN", "W:0900000002", None, 30_000_000, "SAFE", "Gui con", [], "WARN"),
    ("3", "LAN", "B:VCB:999901236789", "from", None, "SAFE", "nop tien tam giu", [], "GUARDIAN_REQUIRED"),
    ("4", "BAO", "B:TCB:999902458812", "between", None, "SAFE", "", [], "AI_VERIFY"),
    ("5", "AN", "B:BIDV:999905634218", "between", None, "SAFE", "Dat coc phong", [], "AI_VERIFY"),
    ("6", "TU", "B:VPB:999906987150", "below", None, "BASE", "Nhap hang", [], "ALLOW"),
    ("7", "TU", "B:MB:999903771045", "below", None, "BASE", "",
     [{"type": "INVESTMENT_PROMISE", "quote": "lãi 30% mỗi tháng, cam kết không lỗ"}], "WARN"),
    ("8 THU", "THU", "B:TPB:999908451326", "between", None, "SAFE", "Nhap vai", [], "AI_VERIFY"),
    ("8 BAO", "BAO", "B:TPB:999908451326", "between", None, "SAFE", "Nhap vai", [], "AI_VERIFY"),
]


def main() -> int:
    seed = json.loads(SEED.read_text(encoding="utf-8"))
    personas = {p["code"]: p for p in seed["personas"]}
    failures = 0
    for case_id, code, key, region, fixed, mode, note, chat, expected in SCENARIOS:
        p = personas[code]
        prot = p["protection"]
        amount = amount_for(region, prot["thresholdUnusual"], prot["thresholdGuardian"], fixed)
        history = [
            {"recipientKey": t["recipientKey"], "amount": t["amount"],
             "completedAt": (LOAD - timedelta(seconds=t["offsetSeconds"])).isoformat(), "markedScam": False}
            for t in seed["transactions"]
            if t["type"] == "TRANSFER" and t["sender"] == code
        ]
        request = ScoreRequest.model_validate({
            "requestId": f"scenario-{case_id}",
            "mode": mode,
            "user": {"ageYears": p["ageYears"], "accountAgeDays": p["accountAgeDays"]},
            "settings": {k: prot[k] for k in ("thresholdUnusual", "thresholdGuardian", "thresholdSource", "usualAmountAnswer")},
            "transaction": {"recipientKey": key, "recipientType": "WALLET" if key.startswith("W:") else "BANK",
                            "amount": amount, "note": note, "createdAt": LOAD.isoformat()},
            "history": history,
            "chatSignals": chat,
        })
        result = score(request)
        ok = result.decision.value == expected
        failures += not ok
        print(f"{'OK ' if ok else 'BAD'} {case_id:6} {code:4} {mode:4} amount={amount:>11,} -> {result.decision.value:17}"
              f" {result.familiarity.value:9} signals={[s.code for s in result.signals]} (expected {expected})")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
