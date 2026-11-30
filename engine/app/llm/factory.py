from app.config import LLM_EFFORT, LLM_TIMEOUT_SECONDS, Settings
from app.llm import LLMClient
from app.llm.anthropic_client import AnthropicClient, UnconfiguredClient


def build_llm_client(settings: Settings) -> LLMClient:
    if settings.llm_provider == "anthropic" and settings.llm_api_key:
        return AnthropicClient(
            api_key=settings.llm_api_key,
            model=settings.llm_model,
            effort=LLM_EFFORT,
            timeout_seconds=LLM_TIMEOUT_SECONDS,
        )
    return UnconfiguredClient()
