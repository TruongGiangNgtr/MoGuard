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

from app import question_bank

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


class AnswerValue(str, Enum):
    YES = "YES"
    NO = "NO"


class ChatSignalType(str, Enum):
    AUTHORITY_IMPERSONATION = "AUTHORITY_IMPERSONATION"
    URGENCY = "URGENCY"
    SECRECY = "SECRECY"
    SAFE_ACCOUNT = "SAFE_ACCOUNT"
    UPFRONT_PAYMENT = "UPFRONT_PAYMENT"
    INVESTMENT_PROMISE = "INVESTMENT_PROMISE"
    CREDENTIAL_REQUEST = "CREDENTIAL_REQUEST"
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


BEHAVIOR_CODES = {c.value for c in BehaviorSignalCode}

# Full VERIFY_* list from Risk Engine Spec 6.1 (API Contract 6 points there).
VERIFY_CODES = {
    "VERIFY_REMOTE_GUIDANCE",
    "VERIFY_SECRECY",
    "VERIFY_URGENCY",
    "VERIFY_UNSEEN_GOODS",
    "VERIFY_NAME_MISMATCH",
    "VERIFY_UNCONFIRMED_RELATIVE",
    "VERIFY_NEW_CONTACT_CHANNEL",
    "VERIFY_UNSEEN_SERVICE",
    "VERIFY_NO_CONTRACT",
    "VERIFY_GUARANTEED_PROFIT",
    "VERIFY_STRANGER_REFERRAL",
    "VERIFY_AUTHORITY_REQUEST",
    "VERIFY_SAFE_ACCOUNT",
    "VERIFY_UPFRONT_PAYMENT",
    "VERIFY_TASK_REFUND_PROMISE",
}
SIGNAL_CODES = BEHAVIOR_CODES | VERIFY_CODES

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
        raise ValueError("unknown signal code (API Contract 6, Risk Engine Spec 6.1)")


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


# ---------- 5.4 POST /verify/questions ----------


class Question(CamelModel):
    id: Annotated[str, StringConstraints(min_length=1, max_length=40)]
    text: Annotated[str, StringConstraints(min_length=1, max_length=200)]


class VerifyQuestionsRequest(CamelModel):
    purpose: Purpose
    familiarity: Familiarity
    amount: Money
    signals: list[Signal] = Field(default_factory=list)
    chat_signals: list[ChatSignal] = Field(default_factory=list)


class VerifyQuestionsResponse(CamelModel):
    questions: list[Question] = Field(min_length=2, max_length=2)


# ---------- 5.5 POST /verify/evaluate ----------


class Answer(CamelModel):
    id: str
    value: AnswerValue


class VerifyScoreContext(CamelModel):
    decision: Decision
    familiarity: Familiarity
    signals: list[Signal] = Field(default_factory=list)


class VerifyEvaluateRequest(CamelModel):
    purpose: Purpose
    questions: list[Question] = Field(min_length=2, max_length=2)
    answers: list[Answer] = Field(min_length=2, max_length=2)
    score: VerifyScoreContext
    chat_signals: list[ChatSignal] = Field(default_factory=list)

    @model_validator(mode="after")
    def consistent(self) -> "VerifyEvaluateRequest":
        question_ids = [q.id for q in self.questions]
        if len(set(question_ids)) != len(question_ids):
            raise ValueError("question ids must be unique")
        if sorted(a.id for a in self.answers) != sorted(question_ids):
            raise ValueError("answers must cover exactly the given questions")
        # Questions come from /verify/questions, so an id outside the bank cannot be graded.
        if any(qid not in question_bank.BY_ID for qid in question_ids):
            raise ValueError("question id is not in the question bank (Risk Engine Spec 6.1)")
        # BR-06: verification only starts from AI_VERIFY and never for familiar recipients.
        if self.score.decision is not Decision.AI_VERIFY:
            raise ValueError("score.decision must be AI_VERIFY (BR-06)")
        if self.score.familiarity is Familiarity.FAMILIAR:
            raise ValueError("verification does not apply to FAMILIAR recipients (BR-06)")
        return self


class VerifyEvaluateResponse(CamelModel):
    outcome: VerifyOutcome
    reasons: list[Reason] = Field(max_length=MAX_REASONS)
    signals: list[Signal]


# ---------- 5.6 GET /evaluation ----------


class ConfusionMatrix(CamelModel):
    labels: list[Decision]
    scam: list[int] = Field(min_length=4, max_length=4)
    legit: list[int] = Field(min_length=4, max_length=4)


class EvaluationResponse(CamelModel):
    generated_at: AwareDatetime | None
    test_cases: int = Field(ge=0)
    recall: float = Field(ge=0.0, le=1.0)
    precision: float = Field(ge=0.0, le=1.0)
    interruption_rate: float = Field(ge=0.0, le=1.0)
    confusion_matrix: ConfusionMatrix


# ---------- GET /health ----------


class HealthResponse(CamelModel):
    status: str
    engine_version: str
    llm_provider: str
