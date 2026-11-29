import os
from dataclasses import dataclass
from pathlib import Path

ENGINE_ROOT = Path(__file__).resolve().parent.parent


@dataclass(frozen=True)
class Settings:
    internal_api_key: str
    llm_provider: str
    evaluation_results_path: Path
    docs_enabled: bool


def _env_flag(name: str) -> bool:
    return os.getenv(name, "").strip().lower() in {"1", "true", "yes"}


def load_settings() -> Settings:
    key = os.getenv("INTERNAL_API_KEY", "").strip()
    if not key:
        # Fail fast: an engine without a key would accept requests from anyone.
        raise RuntimeError("INTERNAL_API_KEY environment variable is required")
    return Settings(
        internal_api_key=key,
        llm_provider=os.getenv("LLM_PROVIDER", "mock").strip().lower(),
        evaluation_results_path=Path(
            os.getenv("EVALUATION_RESULTS_PATH", str(ENGINE_ROOT / "evaluation" / "results.json"))
        ),
        docs_enabled=_env_flag("ENGINE_DOCS_ENABLED"),
    )
