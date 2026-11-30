import pytest
from fastapi.testclient import TestClient

from app.config import ENGINE_ROOT, Settings
from app.main import create_app
from tests.fakes import FakeLLM

TEST_KEY = "test-internal-key"


def make_settings(**overrides) -> Settings:
    values = {
        "internal_key": TEST_KEY,
        "evaluation_result_path": ENGINE_ROOT / "evaluation" / "does-not-exist.json",
    }
    values.update(overrides)
    return Settings(**values)


@pytest.fixture
def fake_llm() -> FakeLLM:
    return FakeLLM()


@pytest.fixture
def client(fake_llm) -> TestClient:
    return TestClient(create_app(make_settings(), llm_client=fake_llm), headers={"X-Internal-Key": TEST_KEY})


@pytest.fixture
def anon_client(fake_llm) -> TestClient:
    return TestClient(create_app(make_settings(), llm_client=fake_llm))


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
