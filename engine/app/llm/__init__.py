"""LLM access behind one small interface (Risk Engine Spec 6.3, 8).

The engine only talks to `LLMClient`. Production uses `AnthropicClient`; without a key the
engine runs with `UnconfiguredClient`, so LLM endpoints answer 502 instead of crashing.
Tests inject a fake client and never touch the network.
"""

from dataclasses import dataclass
from typing import Any, Protocol


class LLMUnavailable(Exception):
    """Any LLM failure the backend must treat as LLM_UNAVAILABLE (Spec 6.6, 8).

    The message is a short internal reason and never contains user content (BR-34).
    """


@dataclass(frozen=True)
class LLMResult:
    data: dict[str, Any]
    input_tokens: int = 0
    output_tokens: int = 0


class LLMClient(Protocol):
    provider: str

    def complete_json(self, *, system: str, content: list[dict[str, Any]], schema: dict[str, Any]) -> LLMResult:
        """One model call whose answer is a JSON object matching `schema`."""
        ...
