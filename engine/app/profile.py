"""Behavior profile sent to the LLM, Risk Engine Spec 6.2.

A short JSON object built only from statistics. It never contains names, phone numbers or
account numbers: recipient keys are used for counting and are not copied out.
"""

from collections import Counter
from statistics import median
from typing import Any

from app import history as history_prep
from app.schemas import BehaviorSignalCode, VerifyAnalyzeRequest

# Same groups as the default thresholds (Spec 4.3).
AGE_GROUPS = ((18, 24, "18-24"), (25, 54, "25-54"), (55, 200, "55+"))

# Hour bands in Vietnam time; "night" matches the unusual-hour window of P-10.
HOUR_BANDS = (("morning", 5, 11), ("afternoon", 11, 17), ("evening", 17, 23))
NIGHT = "night"


def age_group(age_years: int) -> str:
    return next(label for low, high, label in AGE_GROUPS if low <= age_years <= high)


def hour_band(hour: int) -> str:
    return next((name for name, start, end in HOUR_BANDS if start <= hour < end), NIGHT)


def _share(part: int, whole: int) -> float | None:
    return round(part / whole, 2) if whole else None


def build(request: VerifyAnalyzeRequest) -> dict[str, Any]:
    tx = request.transaction
    rows = history_prep.prepare(request.history, tx.created_at)
    amounts = [h.amount for h in rows]
    median_amount = int(median(amounts)) if amounts else None

    seen: set[str] = set()
    first_time = 0
    for row in rows:  # oldest first, so the first row per recipient is its first time
        if row.recipient_key not in seen:
            first_time += 1
            seen.add(row.recipient_key)

    bands = Counter(hour_band(history_prep.vietnam_hour(h.completed_at)) for h in rows)
    score_codes = [s.code for s in request.score.signals]

    pairs = Counter((m.purpose.value, m.relation.value) for m in request.memories)
    recurring = Counter((m.purpose.value, m.relation.value) for m in request.memories if m.is_recurring)
    same_recipient = [m for m in request.memories if m.recipient_key == tx.recipient_key]

    return {
        "user": {"ageGroup": age_group(request.user.age_years), "accountAgeDays": request.user.account_age_days},
        "amountHabits": {
            "transactions180d": len(rows),
            "medianAmount": median_amount,
            "thresholdUnusual": request.settings.threshold_unusual,
            "thresholdGuardian": request.settings.threshold_guardian,
            "comparedAmountTimesMedian": round(request.score.compared_amount / median_amount, 1) if median_amount else None,
        },
        "recipientHabits": {
            "distinctRecipients": len(seen),
            "firstTimeRecipientShare": _share(first_time, len(rows)),
            "currentRecipientFamiliarity": request.score.familiarity.value,
        },
        "timeHabits": {
            "hourBandShares": {name: _share(bands[name], len(rows)) for name in (*(b[0] for b in HOUR_BANDS), NIGHT)},
            "currentHourBand": hour_band(history_prep.vietnam_hour(tx.created_at)),
            "currentIsUnusualHour": BehaviorSignalCode.UNUSUAL_HOUR.value in score_codes,
        },
        "memory": {
            "byPurposeAndRelation": [
                {"purpose": purpose, "relation": relation, "count": count, "recurringCount": recurring[(purpose, relation)]}
                for (purpose, relation), count in sorted(pairs.items())
            ],
            "currentRecipient": [
                {
                    "purpose": m.purpose.value,
                    "relation": m.relation.value,
                    "isRecurring": m.is_recurring,
                    "scenarioType": m.scenario_type.value,
                }
                for m in same_recipient
            ],
        },
        "currentTransaction": {
            "purpose": request.purpose.value,
            "scoreDecision": request.score.decision.value,
            "scoreSignals": score_codes,
            "chatSignals": [{"type": s.type.value, "quote": s.quote} for s in request.chat_signals],
        },
    }
