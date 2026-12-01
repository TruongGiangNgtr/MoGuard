"""Turn the labeled stories (data/testset/stories_source.jsonl) into /verify/analyze requests.

Each story is attached to its persona's real seed profile (data/seed/moguard-seed.json): history of
outgoing transfers, context memories and thresholds. The recipient is a new bank account that never
appears in the seed, so familiarity is NEW. The amount follows `amountRegion` (Test Plan 4, DEC-35):
`between` = geometric mean of U and G, `from` = 1.5 x G, both rounded to 100,000 and at least 20%
away from the thresholds. The `score` part is the engine's own /score result for that transaction.

Output: data/testset/stories.jsonl, one line per story, read by engine/scripts/evaluate_ai_verdict.py:
  {"id", "label", "split", "pairId", "persona", "expectedVerdict", "request"}

Usage (from the repo root, engine venv):
  engine\\.venv\\Scripts\\python -I data/scripts/build_story_requests.py
"""

import hashlib
import json
import math
import sys
from datetime import datetime, timedelta, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "engine"))

from app.schemas import Decision, ScoreRequest, VerifyAnalyzeRequest  # noqa: E402
from app.score import score  # noqa: E402

SEED = ROOT / "data" / "seed" / "moguard-seed.json"
SOURCE = ROOT / "data" / "testset" / "stories_source.jsonl"
OUT = ROOT / "data" / "testset" / "stories.jsonl"
LOAD = datetime(2026, 12, 1, 7, 5, tzinfo=timezone.utc)  # 14:05 in Vietnam, a normal hour (no UNUSUAL_HOUR)
STEP = 100_000
BANKS = ["VCB", "TCB", "BIDV", "VTB", "ACB", "MB", "VPB", "TPB"]


def round_step(value: float) -> int:
    return int(round(value / STEP) * STEP)


def amount_for(region: str, unusual: int, guardian: int) -> int:
    if region == "between":
        value = round_step(math.sqrt(unusual * guardian))
        assert unusual * 1.2 <= value <= guardian * 0.8, (unusual, guardian, value)
        return value
    if region == "from":
        return round_step(guardian * 1.5)
    raise ValueError(f"unknown amountRegion {region}")


def recipient_for(story: dict, used: set[str]) -> str:
    """A stable new account per story (per pair, so both personas send to the same account)."""
    seed = story.get("pairId") or story["id"]
    digest = int(hashlib.sha256(f"moguard-story/{seed}".encode()).hexdigest(), 16)
    while True:
        key = f"B:{BANKS[digest % len(BANKS)]}:9999{digest % 10**8:08d}"
        if key not in used:
            return key
        digest += 1


def load_jsonl(path: Path) -> list[dict]:
    return [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines() if line.strip()]


def build() -> list[dict]:
    seed = json.loads(SEED.read_text(encoding="utf-8"))
    personas = {p["code"]: p for p in seed["personas"]}
    used_keys = {a["recipientKey"] for a in seed["bankDirectory"]} | {t["recipientKey"] for t in seed["transactions"]}
    cases = []
    for story in load_jsonl(SOURCE):
        persona = personas[story["persona"]]
        protection = persona["protection"]
        history = [
            {"recipientKey": t["recipientKey"], "amount": t["amount"],
             "completedAt": (LOAD - timedelta(seconds=t["offsetSeconds"])).isoformat(), "markedScam": False}
            for t in seed["transactions"]
            if t["type"] == "TRANSFER" and t["sender"] == story["persona"]
        ]
        memories = [
            {k: m[k] for k in ("recipientKey", "purpose", "relation", "isRecurring", "scenarioType")}
            for m in seed["contextMemories"]
            if m["persona"] == story["persona"]
        ]
        key = recipient_for(story, used_keys)
        amount = amount_for(story["amountRegion"], protection["thresholdUnusual"], protection["thresholdGuardian"])
        common = {
            "requestId": f"story-{story['id']}",
            "user": {"ageYears": persona["ageYears"], "accountAgeDays": persona["accountAgeDays"]},
            "settings": {k: protection[k] for k in ("thresholdUnusual", "thresholdGuardian", "thresholdSource", "usualAmountAnswer")},
            "transaction": {"recipientKey": key, "recipientType": "BANK", "amount": amount,
                            "note": story["note"], "createdAt": LOAD.isoformat()},
            "history": history,
        }
        scored = score(ScoreRequest.model_validate({**common, "mode": "SAFE", "chatSignals": []}))
        if scored.decision not in (Decision.AI_VERIFY, Decision.GUARDIAN_REQUIRED):
            raise SystemExit(f"{story['id']}: /score gave {scored.decision.value}, AI verification would not run")
        request = {
            **common,
            "purpose": story["purpose"],
            "story": {"text": story["text"], "images": []},
            "memories": memories,
            "score": {
                "decision": scored.decision.value,
                "familiarity": scored.familiarity.value,
                "comparedAmount": scored.compared_amount,
                "redWarning": scored.red_warning,
                "signals": [s.model_dump(by_alias=True) for s in scored.signals],
            },
            "chatSignals": [],
        }
        VerifyAnalyzeRequest.model_validate(request)  # fail early on a contract mismatch
        cases.append({
            "id": story["id"], "label": story["label"], "split": story["split"], "pairId": story.get("pairId"),
            "persona": story["persona"], "expectedVerdict": story["expectedVerdict"], "request": request,
        })
    return cases


def main() -> int:
    cases = build()
    OUT.write_text("".join(json.dumps(c, ensure_ascii=False) + "\n" for c in cases), encoding="utf-8")
    decisions = {}
    for c in cases:
        decisions[c["request"]["score"]["decision"]] = decisions.get(c["request"]["score"]["decision"], 0) + 1
    print(f"wrote {OUT} ({len(cases)} stories, /score decisions {decisions})")
    return 0


if __name__ == "__main__":
    sys.exit(main())
