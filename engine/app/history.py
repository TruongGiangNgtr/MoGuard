"""Shared history preparation, Risk Engine Spec 3.

Used by the behavior profile now; /score and /thresholds/suggest move onto it when their real
logic lands, so every calculation starts from the same rows.
"""

from datetime import datetime, timedelta, timezone

from app.schemas import HistoryItem

HISTORY_WINDOW = timedelta(days=180)  # Spec 3 step 2
VIETNAM_TZ = timezone(timedelta(hours=7))  # Spec 3 step 3


def prepare(history: list[HistoryItem], as_of: datetime) -> list[HistoryItem]:
    """Drop markedScam rows (BR-24), keep the 180 days before `as_of`, oldest first."""
    start = as_of - HISTORY_WINDOW
    kept = [h for h in history if not h.marked_scam and start <= h.completed_at <= as_of]
    return sorted(kept, key=lambda h: h.completed_at)


def vietnam_hour(moment: datetime) -> int:
    return moment.astimezone(VIETNAM_TZ).hour
