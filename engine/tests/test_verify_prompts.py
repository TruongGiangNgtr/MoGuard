"""POST /verify/prompts: Risk Engine Spec 6.1, API Contract 5.4, Test Plan 6.1 (Câu hỏi gợi ý)."""

import pytest

from app import question_bank

EXPECTED_IDS = {
    "GOODS": ["GD1", "GD2", "G1", "G2"],
    "FAMILY": ["FM1", "FM2", "G1", "G2"],
    "DEPOSIT_SERVICE": ["DS1", "DS2", "G1", "G2"],
    "INVESTMENT": ["IV1", "IV2", "G1", "G2"],
    "GOVERNMENT": ["GV1", "GV2", "G1", "G2"],
    "ONLINE_JOB": ["OJ1", "OJ2", "G1", "G2"],
    "OTHER": ["G1", "G2", "G3"],
}


@pytest.mark.parametrize("purpose,expected_ids", EXPECTED_IDS.items())
def test_prompts_follow_spec_order(client, purpose, expected_ids):
    response = client.post("/internal/v1/verify/prompts", json={"purpose": purpose})
    assert response.status_code == 200
    prompts = response.json()["prompts"]
    assert [p["id"] for p in prompts] == expected_ids
    assert all(set(p) == {"id", "text"} and p["text"] for p in prompts)


def test_every_purpose_is_covered():
    assert set(question_bank.BY_PURPOSE) == set(EXPECTED_IDS)


def test_prompt_text_matches_spec(client):
    prompts = client.post("/internal/v1/verify/prompts", json={"purpose": "ONLINE_JOB"}).json()["prompts"]
    assert prompts[0] == {"id": "OJ1", "text": "Bạn có phải nạp tiền trước để nhận nhiệm vụ hoặc hoa hồng không?"}


@pytest.mark.parametrize("payload", [{"purpose": "CRYPTO"}, {"purpose": None}, {}])
def test_unknown_purpose_is_rejected(client, payload):
    response = client.post("/internal/v1/verify/prompts", json=payload)
    assert response.status_code == 400
    assert response.json()["error"]["code"] == "VALIDATION_ERROR"


def test_prompts_are_deterministic(client):
    first = client.post("/internal/v1/verify/prompts", json={"purpose": "FAMILY"}).json()
    assert client.post("/internal/v1/verify/prompts", json={"purpose": "FAMILY"}).json() == first


@pytest.mark.parametrize("path", ["/internal/v1/verify/questions", "/internal/v1/verify/evaluate"])
def test_old_verify_endpoints_are_gone(client, path):
    # DEC-52 replaced them with /verify/prompts and /verify/analyze.
    assert client.post(path, json={}).status_code == 404
