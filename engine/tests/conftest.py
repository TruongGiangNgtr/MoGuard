import pytest
from fastapi.testclient import TestClient

from app.config import ENGINE_ROOT, Settings
from app.main import create_app

TEST_KEY = "test-internal-key"


def make_settings(**overrides) -> Settings:
    values = {
        "internal_api_key": TEST_KEY,
        "llm_provider": "mock",
        "evaluation_results_path": ENGINE_ROOT / "evaluation" / "does-not-exist.json",
        "docs_enabled": False,
    }
    values.update(overrides)
    return Settings(**values)


@pytest.fixture
def client() -> TestClient:
    return TestClient(create_app(make_settings()), headers={"X-Internal-Key": TEST_KEY})


@pytest.fixture
def anon_client() -> TestClient:
    return TestClient(create_app(make_settings()))


@pytest.fixture
def score_body() -> dict:
    # Example from API Contract 5.1.
    return {
        "requestId": "6f1c0d7e-2b1a-4e0e-9d55-0c1f3b2a7a10",
        "mode": "SAFE",
        "user": {"ageYears": 62, "accountAgeDays": 1095},
        "settings": {
            "thresholdUnusual": 5000000,
            "thresholdGuardian": 15000000,
            "thresholdSource": "AI",
            "usualAmountAnswer": None,
        },
        "transaction": {
            "recipientKey": "B:VCB:999901236789",
            "recipientType": "BANK",
            "amount": 50000000,
            "note": "nop tien tam giu",
            "createdAt": "2026-12-01T07:05:00Z",
        },
        "history": [
            {"recipientKey": "W:0900000002", "amount": 3000000, "completedAt": "2026-11-10T02:00:00Z", "markedScam": False}
        ],
        "chatSignals": [{"type": "AUTHORITY_IMPERSONATION", "quote": "Tôi là cán bộ công an quận…"}],
    }


@pytest.fixture
def evaluate_body() -> dict:
    # Example from API Contract 5.5.
    return {
        "purpose": "ONLINE_JOB",
        "questions": [{"id": "q1", "text": "Câu 1"}, {"id": "q2", "text": "Câu 2"}],
        "answers": [{"id": "q1", "value": "YES"}, {"id": "q2", "value": "YES"}],
        "score": {"decision": "AI_VERIFY", "familiarity": "NEW", "signals": []},
        "chatSignals": [],
    }
