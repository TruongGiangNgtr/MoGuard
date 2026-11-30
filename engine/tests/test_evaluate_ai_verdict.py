"""scripts/evaluate_ai_verdict.py with fake LLMs: Spec 9.2 aiVerdict numbers and file format."""

import json

import pytest

from app.schemas import EvaluationResponse
from scripts import evaluate_ai_verdict as ev
from scripts import llm_smoke_test
from tests.fakes import FakeLLM, unavailable


def _case(case_id, label, request, split="test", pair=None):
    return {"id": case_id, "label": label, "split": split, "pairId": pair, "request": request}


class ByProfileLLM(FakeLLM):
    """SCAM_LIKELY for ONLINE_JOB stories; PLAUSIBLE otherwise only when the profile has memories."""

    def complete_json(self, *, system, content, schema):
        self.calls.append({"content": content})
        sent = "\n".join(b["text"] for b in content if b["type"] == "text")
        if "<purpose>ONLINE_JOB</purpose>" in sent:
            return ev.LLMResult(data=_answer("SCAM_LIKELY", [{"type": "UPFRONT_PAYMENT", "quote": "nạp trước"}]))
        verdict = "PLAUSIBLE" if '"recurringCount": 1' in sent else "UNCERTAIN"
        return ev.LLMResult(data=_answer(verdict, []))


def _answer(verdict, signals):
    return {
        "verdict": verdict,
        "scenarioType": "ONLINE_JOB" if signals else "NONE",
        "signals": signals,
        "guardianSummary": "Tóm tắt.",
        "memoryFeatures": {"purpose": "GOODS", "relation": "SUPPLIER", "isRecurring": False, "scenarioType": "NONE"},
    }


@pytest.fixture
def cases(analyze_body):
    legit = json.loads(json.dumps(analyze_body))
    legit["purpose"] = "GOODS"
    return [_case("ST-1", "SCAM", analyze_body), _case("ST-2", "LEGIT", legit), _case("ST-3", "LEGIT", legit, split="dev")]


def test_run_records_both_profiles_and_metrics(cases):
    record = ev.run([c for c in cases if c["split"] == "test"], ByProfileLLM(), "fake")
    assert [c["id"] for c in record["cases"]] == ["ST-1", "ST-2"]
    assert record["cases"][1]["withProfile"]["verdict"] == "PLAUSIBLE"
    assert record["cases"][1]["withoutProfile"]["verdict"] == "UNCERTAIN"  # memories removed

    verdict = ev.ai_verdict(record).model_dump(by_alias=True)
    assert verdict == {
        "storyCases": 2,
        "withProfile": {"accuracy": 1.0, "scamLikelyRecall": 1.0, "plausibleOnScamRate": 0.0, "legitToGuardianRate": 0.0},
        "withoutProfile": {"accuracy": 0.5, "scamLikelyRecall": 1.0, "plausibleOnScamRate": 0.0, "legitToGuardianRate": 1.0},
    }


def test_llm_failure_counts_as_uncertain(cases):
    record = ev.run(cases[:1], FakeLLM(unavailable()), "fake")
    assert record["cases"][0]["withProfile"] == {
        "verdict": "UNCERTAIN", "outcome": "GUARDIAN_REQUIRED", "source": "ERROR", "inputTokens": 0, "outputTokens": 0,
    }


def test_without_profile_keeps_amount_and_familiarity(analyze_body):
    stripped = ev.without_profile(analyze_body)
    assert stripped["history"] == [] and stripped["memories"] == []
    assert stripped["score"] == analyze_body["score"] and stripped["transaction"] == analyze_body["transaction"]


def test_fake_cli_writes_run_and_separate_result(tmp_path, monkeypatch, cases):
    stories = tmp_path / "stories.jsonl"
    stories.write_text("\n".join(json.dumps(c, ensure_ascii=False) for c in cases) + "\n", encoding="utf-8")
    monkeypatch.setattr(ev, "RUNS_DIR", tmp_path / "runs")
    monkeypatch.setattr(ev, "FAKE_RESULT_PATH", tmp_path / "fake_result.json")
    monkeypatch.setattr(ev, "EVALUATION_RESULT_PATH", tmp_path / "result.json")

    assert ev.main(["--stories", str(stories), "--fake"]) == 0
    assert not (tmp_path / "result.json").exists()  # a fake run never touches the real result file
    result = json.loads((tmp_path / "fake_result.json").read_text(encoding="utf-8"))
    parsed = EvaluationResponse.model_validate(result)
    assert parsed.test_cases == 0 and parsed.ai_verdict.story_cases == 2
    assert result["aiVerdictRun"]["model"] == "fake"

    run_file = next((tmp_path / "runs").glob("ai_verdict_fake_*.json"))
    assert ev.main(["--from-run", str(run_file)]) == 0  # recompute without any LLM call


def test_real_run_refuses_without_key_or_confirmation(tmp_path, monkeypatch, cases):
    stories = tmp_path / "stories.jsonl"
    stories.write_text(json.dumps(cases[0], ensure_ascii=False) + "\n", encoding="utf-8")
    monkeypatch.setenv("INTERNAL_KEY", "x")  # keeps the script from touching the real environment
    monkeypatch.delenv("LLM_API_KEY", raising=False)
    assert ev.main(["--stories", str(stories)]) == 2
    monkeypatch.setenv("LLM_PROVIDER", "anthropic")
    monkeypatch.setenv("LLM_API_KEY", "sk-test-not-a-real-key")
    assert ev.main(["--stories", str(stories)]) == 2  # no --yes: nothing is sent


def test_bad_label_is_rejected(tmp_path):
    path = tmp_path / "stories.jsonl"
    path.write_text(json.dumps({"id": "x", "label": "MAYBE", "request": {}}) + "\n", encoding="utf-8")
    with pytest.raises(ValueError):
        ev.load_cases(path, "all")


def test_smoke_test_sends_nothing_without_key(monkeypatch):
    monkeypatch.delenv("LLM_API_KEY", raising=False)
    assert llm_smoke_test.main() == 2


def test_smoke_test_request_is_valid():
    from app.schemas import VerifyAnalyzeRequest

    request = VerifyAnalyzeRequest.model_validate(llm_smoke_test.REQUEST_S4)
    assert request.score.decision.value == "AI_VERIFY"
    assert len(request.story.text.strip()) >= 30  # BR-38: the backend would forward it
