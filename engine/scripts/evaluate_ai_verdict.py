"""aiVerdict numbers, Risk Engine Spec 9.2 (DEC-50).

Each story case is analyzed twice: with the full behavior profile and with an empty one (history
and memories removed, amount and familiarity kept). Raw LLM outcomes go to a run file named after
the model and time; the metrics are computed from that file, so they can be recomputed without
calling the LLM again (--from-run).

Story cases: data/testset/stories.jsonl, one JSON object per line:
  {"id": "ST-001", "label": "SCAM" | "LEGIT", "split": "dev" | "test", "pairId": "P01" | null,
   "request": <POST /verify/analyze body>}

Usage (from engine/):
  python -m scripts.evaluate_ai_verdict --fake               # format check, no network, no cost
  python -m scripts.evaluate_ai_verdict --yes                # real LLM, needs LLM_API_KEY; costs money
  python -m scripts.evaluate_ai_verdict --from-run <file>    # recompute metrics from a recorded run
"""

import argparse
import json
import os
import sys
from datetime import datetime, timezone
from pathlib import Path
from typing import Any

from app.config import ENGINE_ROOT, EVALUATION_RESULT_PATH, load_settings
from app.llm import LLMClient, LLMResult, LLMUnavailable
from app.llm.factory import build_llm_client
from app.schemas import AiVerdict, AiVerdictMetrics, VerifyAnalyzeRequest
from app.verification import analyze

STORIES_PATH = ENGINE_ROOT.parent / "data" / "testset" / "stories.jsonl"
RUNS_DIR = ENGINE_ROOT / "evaluation" / "runs"
FAKE_RESULT_PATH = ENGINE_ROOT / "evaluation" / "ai_verdict_fake_result.json"
PROFILES = ("withProfile", "withoutProfile")


class FixedAnswerLLM:
    """--fake: always UNCERTAIN, only to check that the pipeline and file format work."""

    provider = "fake"

    def complete_json(self, *, system: str, content: list[dict[str, Any]], schema: dict[str, Any]) -> LLMResult:
        return LLMResult(
            data={
                "verdict": "UNCERTAIN",
                "scenarioType": "NONE",
                "signals": [],
                "guardianSummary": "Bản chạy thử, không gọi LLM.",
                "memoryFeatures": {"purpose": "OTHER", "relation": "UNKNOWN", "isRecurring": False, "scenarioType": "NONE"},
            }
        )


def load_cases(path: Path, split: str) -> list[dict[str, Any]]:
    cases = []
    for line_no, line in enumerate(path.read_text(encoding="utf-8").splitlines(), start=1):
        if not line.strip():
            continue
        case = json.loads(line)
        if case.get("label") not in ("SCAM", "LEGIT"):
            raise ValueError(f"{path.name}:{line_no}: label must be SCAM or LEGIT")
        if split == "all" or case.get("split") == split:
            cases.append(case)
    return cases


def without_profile(body: dict[str, Any]) -> dict[str, Any]:
    return {**body, "history": [], "memories": []}


def _analyze_once(body: dict[str, Any], llm: LLMClient) -> dict[str, Any]:
    request = VerifyAnalyzeRequest.model_validate(body)
    try:
        response, result = analyze(request, llm)
    except LLMUnavailable:
        # The backend treats an engine/LLM failure as UNCERTAIN -> GUARDIAN_REQUIRED (BR-38).
        return {"verdict": "UNCERTAIN", "outcome": "GUARDIAN_REQUIRED", "source": "ERROR", "inputTokens": 0, "outputTokens": 0}
    return {
        "verdict": response.verdict.value,
        "outcome": response.outcome.value,
        "source": "LLM",
        "inputTokens": result.input_tokens,
        "outputTokens": result.output_tokens,
    }


def run(cases: list[dict[str, Any]], llm: LLMClient, model: str) -> dict[str, Any]:
    records = []
    for case in cases:
        records.append(
            {
                "id": case["id"],
                "label": case["label"],
                "pairId": case.get("pairId"),
                "withProfile": _analyze_once(case["request"], llm),
                "withoutProfile": _analyze_once(without_profile(case["request"]), llm),
            }
        )
    return {"model": model, "runAt": datetime.now(timezone.utc).isoformat(timespec="seconds"), "cases": records}


def _rate(part: int, whole: int) -> float:
    return round(part / whole, 4) if whole else 0.0


def metrics(run_record: dict[str, Any], profile: str) -> AiVerdictMetrics:
    rows = [(c["label"], c[profile]) for c in run_record["cases"]]
    scam = [r for label, r in rows if label == "SCAM"]
    legit = [r for label, r in rows if label == "LEGIT"]
    correct = sum(r["verdict"] == "SCAM_LIKELY" for r in scam) + sum(r["verdict"] == "PLAUSIBLE" for r in legit)
    return AiVerdictMetrics(
        accuracy=_rate(correct, len(rows)),
        scam_likely_recall=_rate(sum(r["verdict"] == "SCAM_LIKELY" for r in scam), len(scam)),
        plausible_on_scam_rate=_rate(sum(r["verdict"] == "PLAUSIBLE" for r in scam), len(scam)),
        legit_to_guardian_rate=_rate(sum(r["outcome"] == "GUARDIAN_REQUIRED" for r in legit), len(legit)),
    )


def ai_verdict(run_record: dict[str, Any]) -> AiVerdict:
    return AiVerdict(
        story_cases=len(run_record["cases"]),
        with_profile=metrics(run_record, "withProfile"),
        without_profile=metrics(run_record, "withoutProfile"),
    )


def write_result(result_path: Path, verdict: AiVerdict, run_record: dict[str, Any], run_path: Path) -> None:
    """Merge aiVerdict into the result file; other numbers come from the full evaluation script."""
    current = json.loads(result_path.read_text(encoding="utf-8")) if result_path.is_file() else {"testCases": 0}
    current["aiVerdict"] = verdict.model_dump(by_alias=True)
    # Extra fields for slides and Test Plan 7; /evaluation ignores them.
    current["aiVerdictRun"] = {"model": run_record["model"], "runAt": run_record["runAt"], "runFile": run_path.name}
    result_path.write_text(json.dumps(current, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--stories", type=Path, default=STORIES_PATH)
    parser.add_argument("--split", choices=("dev", "test", "all"), default="test")
    parser.add_argument("--fake", action="store_true", help="fixed answers, no network")
    parser.add_argument("--yes", action="store_true", help="confirm a real, paid LLM run")
    parser.add_argument("--from-run", type=Path, help="recompute metrics from a recorded run file")
    args = parser.parse_args(argv)

    fake = args.fake
    result_path = FAKE_RESULT_PATH if fake else EVALUATION_RESULT_PATH

    if args.from_run:
        run_path = args.from_run
        run_record = json.loads(run_path.read_text(encoding="utf-8"))
        fake = run_record["model"] == "fake"
        result_path = FAKE_RESULT_PATH if fake else EVALUATION_RESULT_PATH
    else:
        cases = load_cases(args.stories, args.split)
        if fake:
            llm, model = FixedAnswerLLM(), "fake"
        else:
            os.environ.setdefault("INTERNAL_KEY", "evaluation-script")  # not used, load_settings needs it
            settings = load_settings()
            llm, model = build_llm_client(settings), settings.llm_model
            if llm.provider != "anthropic":
                print("LLM_PROVIDER=anthropic and LLM_API_KEY are required for a real run.", file=sys.stderr)
                return 2
            if not args.yes:
                print(f"A real run makes {2 * len(cases)} paid LLM calls. Re-run with --yes to confirm.", file=sys.stderr)
                return 2
        run_record = run(cases, llm, model)
        RUNS_DIR.mkdir(parents=True, exist_ok=True)
        stamp = datetime.now(timezone.utc).strftime("%Y%m%d-%H%M%S")
        run_path = RUNS_DIR / f"ai_verdict_{model}_{stamp}.json"
        run_path.write_text(json.dumps(run_record, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

    verdict = ai_verdict(run_record)
    write_result(result_path, verdict, run_record, run_path)
    print(json.dumps(verdict.model_dump(by_alias=True), ensure_ascii=False, indent=2))
    print(f"run file: {run_path}\nresult:   {result_path}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
