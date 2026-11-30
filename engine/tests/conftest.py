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


@pytest.fixture
def analyze_body() -> dict:
    # API Contract 5.5 example (BAO, scenario 4), with a small history filled in.
    return {
        "requestId": "verify-1",
        "purpose": "ONLINE_JOB",
        "story": {
            "text": "Có chị trên Facebook nhận em làm cộng tác viên, bảo nạp 2 triệu mới nhận được nhiệm vụ…",
            "images": [],
        },
        "user": {"ageYears": 20, "accountAgeDays": 365},
        "settings": {"thresholdUnusual": 1000000, "thresholdGuardian": 5000000, "thresholdSource": "AI", "usualAmountAnswer": None},
        "transaction": {
            "recipientKey": "B:TCB:999902458812",
            "recipientType": "BANK",
            "amount": 2000000,
            "note": "",
            "createdAt": "2026-12-01T07:05:00Z",
        },
        "history": [
            {"recipientKey": "B:BIDV:999900000000", "amount": 2500000, "completedAt": "2026-11-01T03:00:00Z", "markedScam": False},
            {"recipientKey": "B:ACB:999900000011", "amount": 80000, "completedAt": "2026-11-05T05:00:00Z", "markedScam": False},
            {"recipientKey": "B:ACB:999900000011", "amount": 120000, "completedAt": "2026-11-12T11:00:00Z", "markedScam": False},
            {"recipientKey": "B:BIDV:999900000000", "amount": 2500000, "completedAt": "2026-10-01T03:00:00Z", "markedScam": False},
        ],
        "memories": [
            {"recipientKey": "B:BIDV:999900000000", "purpose": "DEPOSIT_SERVICE", "relation": "LANDLORD", "isRecurring": True, "scenarioType": "NONE"}
        ],
        "score": {
            "decision": "AI_VERIFY",
            "familiarity": "NEW",
            "comparedAmount": 2000000,
            "redWarning": False,
            "signals": [
                {"code": "NEW_RECIPIENT", "detail": "Chưa từng chuyển cho tài khoản này"},
                {"code": "AMOUNT_ABOVE_UNUSUAL", "detail": "Vượt ngưỡng bất thường"},
            ],
        },
        "chatSignals": [],
    }
