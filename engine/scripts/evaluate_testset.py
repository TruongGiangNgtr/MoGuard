"""Test-set numbers for GET /evaluation, Risk Engine Spec 9.2 (no LLM, deterministic).

Scores every case of data/testset/transactions.jsonl with the engine's own /score function. The cases
are in SAFE mode and have no story, so the /score decision is the final result.

- `--split test` (default): writes recall, recallExtended, precision, interruptionRate,
  strongInterventionRate, confusionMatrix, testCases and generatedAt into evaluation/result.json
  (other fields such as the BankSim rates and aiVerdict are kept), and the wrong cases into
  evaluation/failures.json for the slide (3-5 failure cases, DEC-39).
- `--split dev`: prints the numbers only. Tune on dev; run test once for the report (Spec 9.1).

Usage (from engine/):
  .venv\\Scripts\\python -m scripts.evaluate_testset            # test set, writes result.json
  .venv\\Scripts\\python -m scripts.evaluate_testset --split dev
"""

import argparse
import json
import sys
from collections import Counter
from datetime import datetime, timezone
from pathlib import Path

from app.config import ENGINE_ROOT, EVALUATION_RESULT_PATH
from app.schemas import Decision, ScoreRequest
from app.score import score

TESTSET_PATH = ENGINE_ROOT.parent / "data" / "testset" / "transactions.jsonl"
FAILURES_PATH = ENGINE_ROOT / "evaluation" / "failures.json"
LABELS = [Decision.ALLOW.value, Decision.WARN.value, Decision.AI_VERIFY.value, Decision.GUARDIAN_REQUIRED.value]
STRONG = {Decision.AI_VERIFY.value, Decision.GUARDIAN_REQUIRED.value}


def load(path: Path, split: str) -> list[dict]:
    cases = [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines() if line.strip()]
    return [c for c in cases if split == "all" or c["split"] == split]


def run(cases: list[dict]) -> list[dict]:
    rows = []
    for case in cases:
        result = score(ScoreRequest.model_validate(case["request"]))
        tx = case["request"]["transaction"]
        settings = case["request"]["settings"]
        rows.append({
            "id": case["id"], "label": case["label"], "kind": case["kind"], "persona": case["persona"],
            "sourceId": case["sourceId"], "expected": case["expected"], "decision": result.decision.value,
            "familiarity": result.familiarity.value, "signals": [s.code for s in result.signals],
            "amount": tx["amount"], "note": tx["note"],
            "thresholdUnusual": settings["thresholdUnusual"], "thresholdGuardian": settings["thresholdGuardian"],
        })
    return rows


def _rate(part: int, whole: int) -> float | None:
    return round(part / whole, 4) if whole else None


def metrics(rows: list[dict]) -> dict:
    scam = [r for r in rows if r["label"] == "SCAM"]
    legit = [r for r in rows if r["label"] == "LEGIT"]
    strong = [r for r in rows if r["decision"] in STRONG]
    count = lambda group: [sum(r["decision"] == label for r in group) for label in LABELS]  # noqa: E731
    return {
        "testCases": len(rows),
        "recall": _rate(sum(r["decision"] in STRONG for r in scam), len(scam)),
        "recallExtended": _rate(sum(r["decision"] != "ALLOW" for r in scam), len(scam)),
        "precision": _rate(sum(r["label"] == "SCAM" for r in strong), len(strong)),
        "interruptionRate": _rate(sum(r["decision"] != "ALLOW" for r in legit), len(legit)),
        "strongInterventionRate": _rate(sum(r["decision"] in STRONG for r in legit), len(legit)),
        "confusionMatrix": {"labels": LABELS, "scam": count(scam), "legit": count(legit)},
    }


def failures(rows: list[dict]) -> list[dict]:
    """SCAM let through without strong intervention, and LEGIT stopped harder than expected."""
    order = {label: i for i, label in enumerate(LABELS)}
    wrong = []
    for r in rows:
        if r["label"] == "SCAM" and r["decision"] not in STRONG:
            wrong.append({**r, "why": "SCAM không bị AI xác minh hoặc hỏi người thân"})
        elif r["label"] == "LEGIT" and order[r["decision"]] > order[r["expected"]]:
            wrong.append({**r, "why": f"LEGIT bị chặn mạnh hơn mức chấp nhận ({r['expected']})"})
    return wrong


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--split", choices=("dev", "test", "all"), default="test")
    parser.add_argument("--testset", type=Path, default=TESTSET_PATH)
    args = parser.parse_args(argv)

    rows = run(load(args.testset, args.split))
    numbers = metrics(rows)
    wrong = failures(rows)
    print(json.dumps(numbers, ensure_ascii=False, indent=1))
    print(f"{len(wrong)} wrong cases; by kind: {dict(Counter(w['kind'].split('_')[-1] if w['label'] == 'SCAM' else w['kind'] for w in wrong))}")
    if args.split != "test":
        return 0

    current = json.loads(EVALUATION_RESULT_PATH.read_text(encoding="utf-8")) if EVALUATION_RESULT_PATH.is_file() else {}
    current.update(numbers)
    current["generatedAt"] = datetime.now(timezone.utc).isoformat(timespec="seconds")
    EVALUATION_RESULT_PATH.write_text(json.dumps(current, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    FAILURES_PATH.write_text(json.dumps(wrong, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
    print(f"result:   {EVALUATION_RESULT_PATH}\nfailures: {FAILURES_PATH}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
