"""Request/response models for the internal Risk Engine API (API Contract section 5).

Python attributes are snake_case; JSON on the wire is camelCase via aliases.
"""

import base64
import binascii
import re
from enum import Enum
from typing import Annotated

from pydantic import AwareDatetime, BaseModel, ConfigDict, Field, StringConstraints, field_validator, model_validator
from pydantic.alias_generators import to_camel

from app.config import MAX_MEMORIES

MAX_REASONS = 2
MAX_REASON_CHARS = 80  # API Contract 5.1
MAX_QUOTE_CHARS = 120  # API Contract 5.3
MAX_CHAT_IMAGES = 3  # BR-08
MAX_IMAGE_BYTES = 5 * 1024 * 1024  # BR-08
MAX_CHAT_TEXT_CHARS = 5000  # BR-08
MAX_NOTE_CHARS = 200  # Data Model 3.7

# W:<phone> or B:<bank_code>:<account_number> (Data Model 3.7, BR-02)
RECIPIENT_KEY_PATTERN = re.compile(r"^(W:0\d{9}|B:[A-Z]{2,10}:\d{6,20})$")


class CamelModel(BaseModel):
    model_config = ConfigDict(alias_generator=to_camel, populate_by_name=True, extra="ignore")


# ---------- Enums (Data Model section 4, API Contract section 6) ----------


class Decision(str, Enum):
    ALLOW = "ALLOW"
    WARN = "WARN"
    AI_VERIFY = "AI_VERIFY"
    GUARDIAN_REQUIRED = "GUARDIAN_REQUIRED"


class VerifyOutcome(str, Enum):
    WARN = "WARN"
    GUARDIAN_REQUIRED = "GUARDIAN_REQUIRED"


class Mode(str, Enum):
    BASE = "BASE"
    SAFE = "SAFE"


class Familiarity(str, Enum):
    FAMILIAR = "FAMILIAR"
    PREVIOUS = "PREVIOUS"
    NEW = "NEW"


class RecipientType(str, Enum):
    WALLET = "WALLET"
    BANK = "BANK"


class ThresholdSource(str, Enum):
    DEFAULT = "DEFAULT"
    AI = "AI"
    USER = "USER"


class Purpose(str, Enum):
    GOODS = "GOODS"
    FAMILY = "FAMILY"
    DEPOSIT_SERVICE = "DEPOSIT_SERVICE"
    INVESTMENT = "INVESTMENT"
    GOVERNMENT = "GOVERNMENT"
    ONLINE_JOB = "ONLINE_JOB"
    OTHER = "OTHER"


class Verdict(str, Enum):
    PLAUSIBLE = "PLAUSIBLE"
    UNCERTAIN = "UNCERTAIN"
    SCAM_LIKELY = "SCAM_LIKELY"


class ScenarioType(str, Enum):
    NONE = "NONE"
    AUTHORITY_IMPERSONATION = "AUTHORITY_IMPERSONATION"
    ONLINE_JOB = "ONLINE_JOB"
    INVESTMENT = "INVESTMENT"
    FAKE_RELATIVE = "FAKE_RELATIVE"
    DEPOSIT_RENTAL = "DEPOSIT_RENTAL"
    FAKE_GOODS = "FAKE_GOODS"
    LOAN_FEE = "LOAN_FEE"
    ROMANCE = "ROMANCE"
    OTHER_SCAM = "OTHER_SCAM"


class Relation(str, Enum):
    FAMILY = "FAMILY"
    FRIEND = "FRIEND"
    LANDLORD = "LANDLORD"
    SUPPLIER = "SUPPLIER"
    SHOP = "SHOP"
    SERVICE = "SERVICE"
    AUTHORITY = "AUTHORITY"
    EMPLOYER = "EMPLOYER"
    STRANGER = "STRANGER"
    UNKNOWN = "UNKNOWN"


class ChatSignalType(str, Enum):
    AUTHORITY_IMPERSONATION = "AUTHORITY_IMPERSONATION"
    URGENCY = "URGENCY"
    SECRECY = "SECRECY"
    SAFE_ACCOUNT = "SAFE_ACCOUNT"
    UPFRONT_PAYMENT = "UPFRONT_PAYMENT"
    INVESTMENT_PROMISE = "INVESTMENT_PROMISE"
    CREDENTIAL_REQUEST = "CREDENTIAL_REQUEST"
    REMOTE_GUIDANCE = "REMOTE_GUIDANCE"
    IMPERSONATED_RELATIVE = "IMPERSONATED_RELATIVE"
    UNSEEN_GOODS_SERVICE = "UNSEEN_GOODS_SERVICE"
    OTHER = "OTHER"


class BehaviorSignalCode(str, Enum):
    NEW_RECIPIENT = "NEW_RECIPIENT"
    AMOUNT_ABOVE_UNUSUAL = "AMOUNT_ABOVE_UNUSUAL"
    AMOUNT_ABOVE_GUARDIAN = "AMOUNT_ABOVE_GUARDIAN"
    FAMILIAR_ABOVE_USUAL = "FAMILIAR_ABOVE_USUAL"
    CUMULATIVE_24H = "CUMULATIVE_24H"
    HIGH_FREQUENCY = "HIGH_FREQUENCY"
    UNUSUAL_HOUR = "UNUSUAL_HOUR"
    RISKY_NOTE = "RISKY_NOTE"
    NEW_ACCOUNT = "NEW_ACCOUNT"
    CHAT_SCAM_SIGNALS = "CHAT_SCAM_SIGNALS"
    # Never produced by /score; listed so a score echoed back by the backend still validates.
    STORY_SCAM_SIGNALS = "STORY_SCAM_SIGNALS"
    AI_HOLD_CARRY_OVER = "AI_HOLD_CARRY_OVER"


SIGNAL_CODES = {c.value for c in BehaviorSignalCode}

Money = Annotated[int, Field(gt=0)]
Reason = Annotated[str, StringConstraints(min_length=1, max_length=MAX_REASON_CHARS)]
Quote = Annotated[str, StringConstraints(max_length=MAX_QUOTE_CHARS)]


# ---------- Shared pieces ----------


class Signal(CamelModel):
    code: str
    detail: str

    @field_validator("code")
    @classmethod
    def known_code(cls, value: str) -> str:
        if value in SIGNAL_CODES:
            return value
        raise ValueError("unknown signal code (API Contract 6)")


class ChatSignal(CamelModel):
    type: ChatSignalType
    quote: Quote


class UserProfile(CamelModel):
    age_years: int = Field(ge=18, le=120)  # BR-29: users are at least 18
    account_age_days: int = Field(ge=0)


class HistoryItem(CamelModel):
    recipient_key: str
    amount: Money
    completed_at: AwareDatetime
    marked_scam: bool = False

    @field_validator("recipient_key")
    @classmethod
    def valid_key(cls, value: str) -> str:
        return _check_recipient_key(value)


def _check_recipient_key(value: str) -> str:
    if not RECIPIENT_KEY_PATTERN.match(value):
        raise ValueError("recipientKey must be W:<phone> or B:<bankCode>:<accountNumber>")
    return value


# ---------- 5.1 POST /score ----------


class ScoreSettings(CamelModel):
    threshold_unusual: Money | None = None
    threshold_guardian: Money | None = None
    threshold_source: ThresholdSource
    usual_amount_answer: Money | None = None

    @model_validator(mode="after")
    def unusual_below_guardian(self) -> "ScoreSettings":
        if (
            self.threshold_unusual is not None
            and self.threshold_guardian is not None
            and self.threshold_unusual >= self.threshold_guardian
        ):
            raise ValueError("thresholdUnusual must be lower than thresholdGuardian")
        return self


class ScoreTransaction(CamelModel):
    recipient_key: str
    recipient_type: RecipientType
    amount: Money
    note: Annotated[str, StringConstraints(max_length=MAX_NOTE_CHARS)] | None = None
    created_at: AwareDatetime

    @field_validator("recipient_key")
    @classmethod
    def valid_key(cls, value: str) -> str:
        return _check_recipient_key(value)

    @model_validator(mode="after")
    def type_matches_key(self) -> "ScoreTransaction":
        expected = "W:" if self.recipient_type is RecipientType.WALLET else "B:"
        if not self.recipient_key.startswith(expected):
            raise ValueError("recipientType does not match recipientKey prefix")
        return self


class ScoreRequest(CamelModel):
    request_id: str = Field(min_length=1, max_length=64)
    mode: Mode
    user: UserProfile
    settings: ScoreSettings
    transaction: ScoreTransaction
    history: list[HistoryItem] = Field(default_factory=list)
    chat_signals: list[ChatSignal] = Field(default_factory=list)


class ScoreResponse(CamelModel):
    decision: Decision
    familiarity: Familiarity
    compared_amount: Money
    red_warning: bool
    signals: list[Signal]
    rules_applied: list[str]
    reasons: list[Reason] = Field(max_length=MAX_REASONS)
    engine_version: str


# ---------- 5.2 POST /thresholds/suggest ----------


class ThresholdsRequest(CamelModel):
    user: UserProfile
    history: list[HistoryItem] = Field(default_factory=list)
    usual_amount_answer: Money | None = None


class ThresholdsResponse(CamelModel):
    threshold_unusual: Money
    threshold_guardian: Money
    source: ThresholdSource
    based_on_transactions: int = Field(ge=0)
    personal_weight: float = Field(ge=0.0, le=1.0)


# ---------- 5.3 POST /chat/analyze ----------


class ChatImage(CamelModel):
    mime_type: Annotated[str, StringConstraints(pattern=r"^image/(png|jpeg|webp)$")]
    data: str

    @field_validator("data")
    @classmethod
    def valid_base64_within_limit(cls, value: str) -> str:
        # Decoded size estimate first, so oversized payloads are rejected cheaply.
        if len(value) * 3 // 4 > MAX_IMAGE_BYTES + 3:
            raise ValueError("image exceeds 5 MB")
        try:
            decoded = base64.b64decode(value, validate=True)
        except (binascii.Error, ValueError):
            raise ValueError("image data must be valid base64") from None
        if not decoded:
            raise ValueError("image data is empty")
        if len(decoded) > MAX_IMAGE_BYTES:
            raise ValueError("image exceeds 5 MB")
        return value


class ChatAnalyzeRequest(CamelModel):
    request_id: str = Field(min_length=1, max_length=64)
    images: list[ChatImage] | None = Field(default=None, max_length=MAX_CHAT_IMAGES)
    text: Annotated[str, StringConstraints(max_length=MAX_CHAT_TEXT_CHARS)] | None = None

    @model_validator(mode="after")
    def exactly_one_input(self) -> "ChatAnalyzeRequest":
        has_images = bool(self.images)
        has_text = bool(self.text and self.text.strip())
        if has_images == has_text:
            raise ValueError("provide either images (1-3) or text, not both")
        return self


class ChatAnalyzeResponse(CamelModel):
    has_scam_signals: bool
    signals: list[ChatSignal]
    summary: str


# ---------- 5.4 POST /verify/prompts ----------


class StoryPrompt(CamelModel):
    id: str
    text: str


class VerifyPromptsRequest(CamelModel):
    purpose: Purpose


class VerifyPromptsResponse(CamelModel):
    prompts: list[StoryPrompt]


# ---------- 5.5 POST /verify/analyze ----------


class Story(CamelModel):
    text: Annotated[str, StringConstraints(max_length=MAX_CHAT_TEXT_CHARS)] | None = None
    images: list[ChatImage] = Field(default_factory=list, max_length=MAX_CHAT_IMAGES)

    @model_validator(mode="after")
    def text_or_images(self) -> "Story":
        # API Contract 5.5: at least one of text and images. The 30-character minimum (BR-38)
        # is the backend's check, not the engine's.
        if not (self.text and self.text.strip()) and not self.images:
            raise ValueError("story needs text or images")
        return self


class Memory(CamelModel):
    recipient_key: str
    purpose: Purpose
    relation: Relation
    is_recurring: bool
    scenario_type: ScenarioType

    @field_validator("recipient_key")
    @classmethod
    def valid_key(cls, value: str) -> str:
        return _check_recipient_key(value)


class VerifyScore(CamelModel):
    decision: Decision
    familiarity: Familiarity
    compared_amount: Money
    red_warning: bool = False
    signals: list[Signal] = Field(default_factory=list)

    @field_validator("decision")
    @classmethod
    def needs_verification(cls, value: Decision) -> Decision:
        if value not in (Decision.AI_VERIFY, Decision.GUARDIAN_REQUIRED):
            raise ValueError("score.decision must be AI_VERIFY or GUARDIAN_REQUIRED")
        return value


class VerifyAnalyzeRequest(CamelModel):
    request_id: str = Field(min_length=1, max_length=64)
    purpose: Purpose
    story: Story
    user: UserProfile
    settings: ScoreSettings
    transaction: ScoreTransaction
    history: list[HistoryItem] = Field(default_factory=list)
    memories: list[Memory] = Field(default_factory=list, max_length=MAX_MEMORIES)
    score: VerifyScore
    chat_signals: list[ChatSignal] = Field(default_factory=list)


class MemoryFeatures(CamelModel):
    purpose: Purpose
    relation: Relation
    is_recurring: bool
    scenario_type: ScenarioType


GuardianSummary = Annotated[str, StringConstraints(max_length=1000)]


class VerifyAnalyzeResponse(CamelModel):
    verdict: Verdict
    scenario_type: ScenarioType
    signals: list[ChatSignal]
    guardian_summary: GuardianSummary
    outcome: VerifyOutcome
    ai_hold: bool
    red_warning: bool
    reasons: list[Reason] = Field(max_length=MAX_REASONS)
    memory_features: MemoryFeatures
    rules_applied: list[str]
    engine_version: str


# ---------- 5.6 GET /evaluation ----------


class ConfusionMatrix(CamelModel):
    labels: list[Decision]
    scam: list[int] = Field(min_length=4, max_length=4)
    legit: list[int] = Field(min_length=4, max_length=4)


Rate = Annotated[float, Field(ge=0.0, le=1.0)]


class AiVerdictMetrics(CamelModel):
    accuracy: Rate
    scam_likely_recall: Rate
    plausible_on_scam_rate: Rate
    legit_to_guardian_rate: Rate


class AiVerdict(CamelModel):
    story_cases: int = Field(ge=0)
    with_profile: AiVerdictMetrics
    without_profile: AiVerdictMetrics


class EvaluationResponse(CamelModel):
    """API Contract 5.6. Before a real test-set run every number is null, never a fake 0.0."""

    generated_at: AwareDatetime | None = None
    test_cases: int = Field(default=0, ge=0)
    recall: Rate | None = None
    recall_extended: Rate | None = None
    precision: Rate | None = None
    interruption_rate: Rate | None = None  # LEGIT with a decision other than ALLOW (DEC-26)
    # LEGIT with AI_VERIFY or GUARDIAN_REQUIRED: the interventions that stop the user.
    strong_intervention_rate: Rate | None = None
    bank_sim_interruption_rate: Rate | None = None
    bank_sim_strong_intervention_rate: Rate | None = None
    confusion_matrix: ConfusionMatrix | None = None
    ai_verdict: AiVerdict | None = None


# ---------- GET /health ----------


class HealthResponse(CamelModel):
    status: str
    engine_version: str
    llm_provider: str
