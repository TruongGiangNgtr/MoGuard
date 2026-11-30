"""AnthropicClient error mapping and settings, with the SDK call replaced (no network)."""

from types import SimpleNamespace

import anthropic
import httpx2
import pytest

from app.config import DEFAULT_LLM_MODEL, Settings, load_settings
from app.llm import LLMUnavailable
from app.llm.anthropic_client import AnthropicClient, UnconfiguredClient
from app.llm.factory import build_llm_client
from tests.conftest import TEST_KEY

FAKE_KEY = "sk-test-not-a-real-key"


def _message(stop_reason="end_turn", text='{"signals": [], "summary": "ok"}'):
    return SimpleNamespace(
        stop_reason=stop_reason,
        content=[SimpleNamespace(type="thinking", thinking=""), SimpleNamespace(type="text", text=text)],
        usage=SimpleNamespace(input_tokens=900, output_tokens=40),
    )


def _client(monkeypatch, outcome) -> tuple[AnthropicClient, list[dict]]:
    client = AnthropicClient(api_key=FAKE_KEY, model=DEFAULT_LLM_MODEL, effort="low", timeout_seconds=12.0)
    calls: list[dict] = []

    def create(**kwargs):
        calls.append(kwargs)
        if isinstance(outcome, Exception):
            raise outcome
        return outcome

    monkeypatch.setattr(client._client.messages, "create", create)
    return client, calls


def _call(client):
    return client.complete_json(system="s", content=[{"type": "text", "text": "t"}], schema={"type": "object"})


def test_request_uses_spec_configuration(monkeypatch):
    client, calls = _client(monkeypatch, _message())
    result = _call(client)
    assert result.data == {"signals": [], "summary": "ok"}
    assert (result.input_tokens, result.output_tokens) == (900, 40)
    sent = calls[0]
    assert sent["model"] == "claude-haiku-5-5"
    assert sent["output_config"] == {"effort": "low", "format": {"type": "json_schema", "schema": {"type": "object"}}}
    # Spec 8: no temperature; thinking left at the model default.
    assert "temperature" not in sent and "thinking" not in sent


def test_sdk_client_never_retries_and_times_out_at_12s():
    client = AnthropicClient(api_key=FAKE_KEY, model=DEFAULT_LLM_MODEL, effort="low", timeout_seconds=12.0)
    assert client._client.max_retries == 0
    assert client._client.timeout == 12.0


@pytest.mark.parametrize("stop_reason", ["refusal", "max_tokens", "pause_turn"])
def test_non_end_turn_is_unavailable(monkeypatch, stop_reason):
    client, _ = _client(monkeypatch, _message(stop_reason=stop_reason))
    with pytest.raises(LLMUnavailable):
        _call(client)


@pytest.mark.parametrize("text", ["not json", "[1, 2]", ""])
def test_non_object_answer_is_unavailable(monkeypatch, text):
    client, _ = _client(monkeypatch, _message(text=text))
    with pytest.raises(LLMUnavailable):
        _call(client)


def _status_error(status: int) -> anthropic.APIStatusError:
    request = httpx2.Request("POST", "https://api.anthropic.com/v1/messages")
    response = httpx2.Response(status, request=request)
    return anthropic.APIStatusError("error", response=response, body=None)


@pytest.mark.parametrize(
    "error",
    [
        anthropic.APITimeoutError(request=httpx2.Request("POST", "https://api.anthropic.com/v1/messages")),
        anthropic.APIConnectionError(request=httpx2.Request("POST", "https://api.anthropic.com/v1/messages")),
        _status_error(401),
        _status_error(429),
        _status_error(500),
    ],
)
def test_sdk_errors_become_unavailable(monkeypatch, error):
    client, _ = _client(monkeypatch, error)
    with pytest.raises(LLMUnavailable):
        _call(client)


def test_slow_answer_over_12s_is_unavailable(monkeypatch):
    client, _ = _client(monkeypatch, _message())
    ticks = iter([100.0, 112.5])
    monkeypatch.setattr("app.llm.anthropic_client.time.monotonic", lambda: next(ticks))
    with pytest.raises(LLMUnavailable, match="timeout"):
        _call(client)


def test_unconfigured_client_always_fails():
    with pytest.raises(LLMUnavailable):
        _call(UnconfiguredClient())


@pytest.mark.parametrize(
    "provider,key,expected",
    [("anthropic", FAKE_KEY, "anthropic"), ("anthropic", "", "none"), ("", FAKE_KEY, "none"), ("mock", "", "none")],
)
def test_factory_needs_provider_and_key(provider, key, expected):
    settings = Settings(internal_key=TEST_KEY, llm_provider=provider, llm_api_key=key)
    assert build_llm_client(settings).provider == expected


def test_settings_read_llm_env_and_hide_key(monkeypatch):
    monkeypatch.setenv("INTERNAL_KEY", TEST_KEY)
    monkeypatch.setenv("LLM_PROVIDER", "Anthropic")
    monkeypatch.setenv("LLM_API_KEY", FAKE_KEY)
    monkeypatch.delenv("LLM_MODEL", raising=False)
    settings = load_settings()
    assert (settings.llm_provider, settings.llm_model, settings.llm_api_key) == ("anthropic", "claude-haiku-5-5", FAKE_KEY)
    assert FAKE_KEY not in repr(settings) and TEST_KEY not in repr(settings)


def test_missing_llm_key_does_not_stop_startup(monkeypatch):
    monkeypatch.setenv("INTERNAL_KEY", TEST_KEY)
    monkeypatch.delenv("LLM_API_KEY", raising=False)
    assert load_settings().llm_api_key == ""
