"""Integrity of the committed test sets in data/testset/ (Risk Engine Spec 9.1)."""

import json
from collections import Counter

import pytest

from app.config import ENGINE_ROOT
from app.schemas import Decision, ScoreRequest, VerifyAnalyzeRequest
from scripts import evaluate_testset

TESTSET = ENGINE_ROOT.parent / "data" / "testset"


def _load(name):
    return [json.loads(line) for line in (TESTSET / name).read_text(encoding="utf-8").splitlines() if line.strip()]


@pytest.fixture(scope="module")
def transactions():
    return _load("transactions.jsonl")


@pytest.fixture(scope="module")
def stories():
    return _load("stories.jsonl")


def test_transaction_set_size_and_balance(transactions):
    assert len(transactions) == 150
    assert Counter(c["label"] for c in transactions) == {"SCAM": 75, "LEGIT": 75}
    assert len({c["id"] for c in transactions}) == 150
    dev = sum(c["split"] == "dev" for c in transactions) / len(transactions)
    assert 0.3 <= dev <= 0.5


def test_every_transaction_case_is_a_valid_safe_mode_request(transactions):
    for case in transactions:
        request = ScoreRequest.model_validate(case["request"])
        assert request.mode.value == "SAFE"
        assert "scenarioTag" not in json.dumps(case["request"])  # the engine never sees labels


def test_one_source_never_crosses_dev_and_test(transactions):
    splits = {}
    for c in transactions:
        if c["sourceId"]:
            splits.setdefault(c["sourceId"], set()).add(c["split"])
    assert all(len(s) == 1 for s in splits.values())


def test_story_requests_are_valid_and_reach_ai_verification(stories):
    assert len(stories) == 60
    for case in stories:
        request = VerifyAnalyzeRequest.model_validate(case["request"])
        assert request.score.decision in (Decision.AI_VERIFY, Decision.GUARDIAN_REQUIRED)
        assert len(request.story.text.strip()) >= 30  # BR-38: the backend would forward it


def test_story_pairs_share_text_and_recipient(stories):
    pairs = {}
    for c in stories:
        if c["pairId"]:
            pairs.setdefault(c["pairId"], []).append(c)
    assert len(pairs) >= 10
    for rows in pairs.values():
        a, b = (r["request"] for r in rows)
        assert a["story"]["text"] == b["story"]["text"]
        assert a["transaction"]["recipientKey"] == b["transaction"]["recipientKey"]
        assert rows[0]["persona"] != rows[1]["persona"] and rows[0]["label"] != rows[1]["label"]


def test_metrics_definitions():
    rows = [
        {"label": "SCAM", "decision": "GUARDIAN_REQUIRED"},
        {"label": "SCAM", "decision": "WARN"},
        {"label": "SCAM", "decision": "ALLOW"},
        {"label": "LEGIT", "decision": "AI_VERIFY"},
        {"label": "LEGIT", "decision": "WARN"},
        {"label": "LEGIT", "decision": "ALLOW"},
    ]
    numbers = evaluate_testset.metrics(rows)
    assert numbers["recall"] == round(1 / 3, 4)
    assert numbers["recallExtended"] == round(2 / 3, 4)
    assert numbers["precision"] == 0.5
    assert numbers["interruptionRate"] == round(2 / 3, 4)
    assert numbers["strongInterventionRate"] == round(1 / 3, 4)
    assert numbers["confusionMatrix"] == {
        "labels": ["ALLOW", "WARN", "AI_VERIFY", "GUARDIAN_REQUIRED"], "scam": [1, 1, 0, 1], "legit": [1, 1, 1, 0],
    }
