import os
from dataclasses import dataclass
from pathlib import Path

ENGINE_ROOT = Path(__file__).resolve().parent.parent
# Risk Engine Spec 9.2: the evaluation script writes this file; /evaluation only reads it.
EVALUATION_RESULT_PATH = ENGINE_ROOT / "evaluation" / "result.json"


@dataclass(frozen=True)
class Settings:
    internal_key: str
    llm_provider: str
    llm_model: str
    evaluation_result_path: Path
    docs_enabled: bool


def _env_flag(name: str) -> bool:
    return os.getenv(name, "").strip().lower() in {"1", "true", "yes"}


def load_settings() -> Settings:
    # Variable names follow Risk Engine Spec 10 and backend/.env.example.
    key = os.getenv("INTERNAL_KEY", "").strip()
    if not key:
        # Fail fast: an engine without a key would accept requests from anyone.
        raise RuntimeError("INTERNAL_KEY environment variable is required")
    return Settings(
        internal_key=key,
        llm_provider=os.getenv("LLM_PROVIDER", "").strip().lower() or "mock",
        llm_model=os.getenv("LLM_MODEL", "").strip(),
        evaluation_result_path=EVALUATION_RESULT_PATH,
        docs_enabled=_env_flag("ENGINE_DOCS_ENABLED"),
    )
