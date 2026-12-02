import pytest
from fastapi.testclient import TestClient

from app.config import load_settings
from app.main import create_app
from tests.conftest import TEST_KEY, make_settings

PROTECTED_ENDPOINTS = [
    ("POST", "/internal/v1/score"),
    ("POST", "/internal/v1/thresholds/suggest"),
    ("POST", "/internal/v1/chat/analyze"),
    ("POST", "/internal/v1/verify/prompts"),
    ("POST", "/internal/v1/verify/analyze"),
    ("GET", "/internal/v1/evaluation"),
]


@pytest.mark.parametrize("method,path", PROTECTED_ENDPOINTS)
def test_missing_key_is_rejected(anon_client, method, path):
    response = anon_client.request(method, path, json={})
    assert response.status_code == 401
    assert response.json()["error"]["code"] == "UNAUTHORIZED"


@pytest.mark.parametrize("method,path", PROTECTED_ENDPOINTS)
def test_wrong_key_is_rejected(anon_client, method, path):
    response = anon_client.request(method, path, json={}, headers={"X-Internal-Key": "wrong"})
    assert response.status_code == 401


def test_unknown_path_still_requires_key(anon_client):
    assert anon_client.get("/internal/v1/nope").status_code == 401


def test_unknown_path_with_key_uses_error_envelope(client):
    response = client.get("/internal/v1/nope")
    assert response.status_code == 404
    assert response.json()["error"]["code"] == "NOT_FOUND"


def test_docs_disabled_by_default(client):
    assert client.get("/docs").status_code == 404
    assert client.get("/openapi.json").status_code == 404


def test_docs_enabled_are_reachable_without_key():
    anon = TestClient(create_app(make_settings(docs_enabled=True)))
    assert anon.get("/openapi.json").status_code == 200
    assert anon.post("/internal/v1/score", json={}).status_code == 401


def test_engine_refuses_to_start_without_key(monkeypatch):
    monkeypatch.delenv("INTERNAL_KEY", raising=False)
    with pytest.raises(RuntimeError):
        load_settings()


def test_key_is_read_from_environment(monkeypatch):
    # Same variable name as the backend (backend/.env.example, Risk Engine Spec 10).
    monkeypatch.setenv("INTERNAL_KEY", TEST_KEY)
    assert load_settings().internal_key == TEST_KEY


@pytest.mark.parametrize("headers", [{}, {"X-Internal-Key": "wrong"}])
def test_health_needs_no_key(anon_client, headers):
    # DEC-36, API Contract 1 and 5, TC-OPS-05: monitors ping /health without the key.
    response = anon_client.get("/internal/v1/health", headers=headers)
    assert response.status_code == 200
    assert set(response.json()) == {"status", "engineVersion", "llmProvider"}


def test_health_accepts_head(anon_client):
    # UptimeRobot's free plan cannot change its method from HEAD.
    assert anon_client.head("/internal/v1/health").status_code == 200


def test_request_log_has_no_body_content(client, caplog):
    caplog.set_level("INFO", logger="engine.request")
    client.post("/internal/v1/chat/analyze", json={"requestId": "log-test-1", "text": "Bí mật riêng tư"})
    lines = [r.getMessage() for r in caplog.records if r.name == "engine.request"]
    assert any("requestId=log-test-1" in line and "status=200" in line for line in lines)
    assert all("riêng tư" not in line for line in lines)
