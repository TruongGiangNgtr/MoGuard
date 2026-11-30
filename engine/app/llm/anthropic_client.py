"""Claude via the official `anthropic` SDK (DEC-31, Risk Engine Spec 8, 10.1)."""

import json
import time
from typing import Any

import anthropic

from app.llm import LLMResult, LLMUnavailable

# Own name so tests can fake the clock without touching the global time module.
_now = time.monotonic

# Thinking runs inside max_tokens; the JSON answers are short, so this leaves ample room.
MAX_TOKENS = 8000


class AnthropicClient:
    provider = "anthropic"

    def __init__(self, *, api_key: str, model: str, effort: str, timeout_seconds: float):
        # max_retries=0: the backend already waits at most 15 s and never retries (API Contract 1.2).
        self._client = anthropic.Anthropic(api_key=api_key, max_retries=0, timeout=timeout_seconds)
        self._model = model
        self._effort = effort
        self._timeout_seconds = timeout_seconds

    def complete_json(self, *, system: str, content: list[dict[str, Any]], schema: dict[str, Any]) -> LLMResult:
        started = _now()
        try:
            # No temperature: Haiku 5.5 rejects non-default sampling values (Spec 8).
            response = self._client.messages.create(
                model=self._model,
                max_tokens=MAX_TOKENS,
                system=system,
                messages=[{"role": "user", "content": content}],
                output_config={"effort": self._effort, "format": {"type": "json_schema", "schema": schema}},
            )
        except anthropic.APITimeoutError:
            raise LLMUnavailable("timeout") from None
        except anthropic.APIStatusError as exc:
            raise LLMUnavailable(f"api status {exc.status_code}") from None
        except anthropic.APIError as exc:
            raise LLMUnavailable(type(exc).__name__) from None

        if _now() - started > self._timeout_seconds:
            raise LLMUnavailable("timeout")
        # refusal, max_tokens and anything else unexpected all mean "no usable answer".
        if response.stop_reason != "end_turn":
            raise LLMUnavailable(f"stop_reason {response.stop_reason}")

        text = next((block.text for block in response.content if block.type == "text"), None)
        try:
            data = json.loads(text) if text else None
        except json.JSONDecodeError:
            data = None
        if not isinstance(data, dict):
            raise LLMUnavailable("answer is not a JSON object")

        usage = response.usage
        return LLMResult(data=data, input_tokens=usage.input_tokens, output_tokens=usage.output_tokens)


class UnconfiguredClient:
    """Used while LLM_PROVIDER / LLM_API_KEY are not set: every call fails as LLM_UNAVAILABLE."""

    provider = "none"

    def complete_json(self, *, system: str, content: list[dict[str, Any]], schema: dict[str, Any]) -> LLMResult:
        raise LLMUnavailable("LLM is not configured")
