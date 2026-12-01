"""POST /thresholds/suggest, Risk Engine Spec 4.

Exact arithmetic (Fraction) so that a value sitting on a 100,000 boundary is never pushed over
it by float error, and the same history always gives the same thresholds. The seed script in
data/ calls `suggest` directly (DEC-32), so persona thresholds come from this exact code.
"""

from fractions import Fraction

from app import config
from app.schemas import HistoryItem, ThresholdSource, ThresholdsRequest, ThresholdsResponse


def percentile(values: list[int], q: int) -> Fraction:
    """Linear interpolation, same as numpy.percentile(method="linear") (Spec 3)."""
    ordered = sorted(values)
    position = Fraction(q, 100) * (len(ordered) - 1)
    low = int(position)
    high = min(low + 1, len(ordered) - 1)
    return ordered[low] + (ordered[high] - ordered[low]) * (position - low)


def round_up(value: Fraction, step: int = config.THRESHOLD_ROUND_STEP) -> int:
    """P-08: round up to a multiple of 100,000."""
    return -(-value // step) * step


def defaults(age_years: int, usual_amount_answer: int | None) -> tuple[int, int]:
    """Spec 4.3: the FR-SAFE-03 answer replaces the age table."""
    if usual_amount_answer is not None:
        return (
            config.USUAL_ANSWER_UNUSUAL_FACTOR * usual_amount_answer,
            config.USUAL_ANSWER_GUARDIAN_FACTOR * usual_amount_answer,
        )
    for low, high, unusual, guardian in config.AGE_DEFAULTS:
        if low <= age_years <= high:
            return unusual, guardian
    raise ValueError(f"no default threshold for age {age_years}")


def suggest_from(history: list[HistoryItem], age_years: int, usual_amount_answer: int | None) -> ThresholdsResponse:
    # Spec 3 step 1. The 180-day window is the backend's filter here: the request has no
    # transaction time to measure it from (API Contract 5.2).
    amounts = [h.amount for h in history if not h.marked_scam]
    n = len(amounts)
    default_unusual, default_guardian = defaults(age_years, usual_amount_answer)

    if n == 0:
        unusual, guardian, weight = Fraction(default_unusual), Fraction(default_guardian), Fraction(0)
    else:
        weight = min(Fraction(1), Fraction(n, config.FULL_PERSONAL_AT))  # P-06
        personal_unusual = percentile(amounts, config.UNUSUAL_PERCENTILE)  # P-03
        personal_guardian = config.GUARDIAN_MULTIPLIER * percentile(amounts, config.GUARDIAN_PERCENTILE)  # P-04
        unusual = weight * personal_unusual + (1 - weight) * default_unusual
        guardian = weight * personal_guardian + (1 - weight) * default_guardian

    threshold_unusual = round_up(unusual)
    threshold_guardian = round_up(guardian)
    if threshold_guardian <= threshold_unusual:
        threshold_guardian = threshold_unusual + config.THRESHOLD_ROUND_STEP

    return ThresholdsResponse(
        threshold_unusual=threshold_unusual,
        threshold_guardian=threshold_guardian,
        source=ThresholdSource.AI if n else ThresholdSource.DEFAULT,
        based_on_transactions=n,
        personal_weight=round(float(weight), 2),
    )


def suggest(request: ThresholdsRequest) -> ThresholdsResponse:
    return suggest_from(request.history, request.user.age_years, request.usual_amount_answer)
