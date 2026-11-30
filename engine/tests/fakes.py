"""Fake LLM for tests: fixed answers, no network (Test Plan 6.1, "LLM giả lập")."""

from typing import Any

from app.llm import LLMResult, LLMUnavailable

DEFAULT_CHAT_ANSWER = {"signals": [], "summary": "Không thấy dấu hiệu rõ ràng."}


class FakeLLM:
    provider = "fake"

    def __init__(self, answer: dict[str, Any] | Exception | None = None):
        self.answer: dict[str, Any] | Exception = answer if answer is not None else DEFAULT_CHAT_ANSWER
        self.calls: list[dict[str, Any]] = []

    def complete_json(self, *, system: str, content: list[dict[str, Any]], schema: dict[str, Any]) -> LLMResult:
        self.calls.append({"system": system, "content": content, "schema": schema})
        if isinstance(self.answer, Exception):
            raise self.answer
        return LLMResult(data=self.answer, input_tokens=1234, output_tokens=56)

    def sent_text(self) -> str:
        """All text blocks of the last call, for checks on what the prompt contains."""
        return "\n".join(b["text"] for b in self.calls[-1]["content"] if b["type"] == "text")


def unavailable(reason: str = "fake failure") -> LLMUnavailable:
    return LLMUnavailable(reason)
