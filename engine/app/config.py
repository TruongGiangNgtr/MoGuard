import os
from dataclasses import dataclass, field
from pathlib import Path

ENGINE_ROOT = Path(__file__).resolve().parent.parent
# Risk Engine Spec 9.2: the evaluation script writes this file; /evaluation only reads it.
EVALUATION_RESULT_PATH = ENGINE_ROOT / "evaluation" / "result.json"

DEFAULT_LLM_MODEL = "claude-haiku-5-5"  # DEC-31
LLM_EFFORT = "low"  # P-16
# Spec 6.6: the engine gives up at 12 s so the backend still answers within its 15 s budget.
LLM_TIMEOUT_SECONDS = 12.0
MAX_MEMORIES = 50  # P-15: newest first, sent by the backend

# Thresholds, Risk Engine Spec 2 and 4.
UNUSUAL_PERCENTILE = 90  # P-03
GUARDIAN_PERCENTILE = 95  # P-04
GUARDIAN_MULTIPLIER = 3  # P-04
# P-06 (BR-26): w = min(1, n / 30). From 30 transactions on, thresholds come only from the user's
# own history; the age defaults are simulated starting values for new users.
FULL_PERSONAL_AT = 30
THRESHOLD_ROUND_STEP = 100_000  # P-08, rounded up
# P-07, Spec 4.3: (min age, max age, default unusual, default guardian)
AGE_DEFAULTS = (
    (18, 24, 1_000_000, 5_000_000),
    (25, 54, 5_000_000, 20_000_000),
    (55, 200, 2_000_000, 10_000_000),
)
USUAL_ANSWER_UNUSUAL_FACTOR = 2  # Spec 4.3, FR-SAFE-03
USUAL_ANSWER_GUARDIAN_FACTOR = 6


@dataclass(frozen=True)
class Settings:
    internal_key: str = field(repr=False)
    llm_provider: str = ""
    llm_model: str = DEFAULT_LLM_MODEL
    evaluation_result_path: Path = EVALUATION_RESULT_PATH
    docs_enabled: bool = False
    # repr=False keeps the key out of any log line or traceback that prints Settings.
    llm_api_key: str = field(default="", repr=False)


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
        llm_provider=os.getenv("LLM_PROVIDER", "").strip().lower(),
        llm_model=os.getenv("LLM_MODEL", "").strip() or DEFAULT_LLM_MODEL,
        evaluation_result_path=EVALUATION_RESULT_PATH,
        docs_enabled=_env_flag("ENGINE_DOCS_ENABLED"),
        # A missing key is allowed: LLM endpoints then answer 502 (Spec 6.6) instead of crashing.
        llm_api_key=os.getenv("LLM_API_KEY", "").strip(),
    )

# Behavior scoring, Risk Engine Spec 2 and 5.
FAMILIAR_MIN_COUNT = 3  # P-01
FAMILIAR_MIN_SPAN_DAYS = 30  # P-02
FAMILIAR_EXCLUDE_HOURS = 24  # Spec 5.2: the last 24 h never count toward familiarity
CUMULATIVE_WINDOW_HOURS = 24  # BR-05
FAMILIAR_MEDIAN_FACTOR = 2  # P-05: max(2 x median, P90) of amounts to that recipient
NEW_ACCOUNT_DAYS = 30  # P-09
UNUSUAL_HOUR_START, UNUSUAL_HOUR_END = 23, 5  # P-10: 23:00-04:59 Vietnam time
UNUSUAL_HOUR_MAX_SHARE = 0.05  # P-10
UNUSUAL_HOUR_MIN_HISTORY = 10  # P-10
HIGH_FREQUENCY_WINDOW_MINUTES = 60  # P-11
HIGH_FREQUENCY_MIN_COUNT = 2  # P-11
AUXILIARY_SIGNALS_TO_RAISE = 2  # P-12

# Spec 5.7: phrases after normalization (lowercase, no Vietnamese accents, single spaces).
# Additions go to the Decision Log (RE-OPEN-03).
RISKY_NOTE_PHRASES = (
    "tam giu", "phong toa", "dieu tra", "nop phat", "ho so vu an", "tai khoan an toan", "xac minh tai khoan",
    "nhiem vu", "hoa hong", "nap tien kich hoat", "phi kich hoat", "phi giai ngan",
    "loi nhuan", "dau tu", "san giao dich", "cam ket lai",
    "phi rut tien", "phi bao hiem khoan vay", "phi nhan qua", "nhan thuong",
)
