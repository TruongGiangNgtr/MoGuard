"""Post-checks shared by /chat/analyze and /verify/analyze (Risk Engine Spec 6.3, 8).

The schema sent to the model already restricts the shape; these checks still run because the
engine must never pass on a value outside the contract.
"""

import re
from typing import Any

from app.llm import LLMUnavailable
from app.schemas import MAX_QUOTE_CHARS, ChatSignal, ChatSignalType

SIGNAL_TYPES = [t.value for t in ChatSignalType]

SIGNAL_LIST_SCHEMA: dict[str, Any] = {
    "type": "array",
    "items": {
        "type": "object",
        "properties": {
            "type": {"type": "string", "enum": SIGNAL_TYPES},
            "quote": {"type": "string"},
        },
        "required": ["type", "quote"],
        "additionalProperties": False,
    },
}

_SENTENCE_END = re.compile(r"(?<=[.!?…])\s+")


def require(data: dict[str, Any], key: str, kind: type) -> Any:
    value = data.get(key)
    if not isinstance(value, kind):
        raise LLMUnavailable(f"answer field {key} has the wrong shape")
    return value


def clean_signals(raw: list[Any]) -> list[ChatSignal]:
    """Drop unknown types and signals without a quote; cut quotes to 120 characters."""
    signals: list[ChatSignal] = []
    for item in raw:
        if not isinstance(item, dict):
            raise LLMUnavailable("signal item has the wrong shape")
        signal_type, quote = item.get("type"), item.get("quote")
        if signal_type not in SIGNAL_TYPES or not isinstance(quote, str):
            continue
        quote = " ".join(quote.split())
        if quote:
            signals.append(ChatSignal(type=signal_type, quote=quote[:MAX_QUOTE_CHARS]))
    return signals


def first_sentences(text: str, limit: int) -> str:
    sentences = [s for s in _SENTENCE_END.split(" ".join(text.split())) if s]
    return " ".join(sentences[:limit])
