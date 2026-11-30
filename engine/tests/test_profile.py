"""Behavior profile, Risk Engine Spec 3 and 6.2 (Test Plan 6.1, "Hồ sơ hành vi")."""

import json

import pytest

from app import history, profile
from app.schemas import HistoryItem, VerifyAnalyzeRequest


def _build(body: dict) -> dict:
    return profile.build(VerifyAnalyzeRequest.model_validate(body))


def test_profile_has_every_spec_group(analyze_body):
    built = _build(analyze_body)
    assert set(built) == {"user", "amountHabits", "recipientHabits", "timeHabits", "memory", "currentTransaction"}
    assert built["user"] == {"ageGroup": "18-24", "accountAgeDays": 365}
    assert built["amountHabits"] == {
        "transactions180d": 4,
        "medianAmount": 1310000,
        "thresholdUnusual": 1000000,
        "thresholdGuardian": 5000000,
        "comparedAmountTimesMedian": 1.5,
    }
    assert built["recipientHabits"] == {
        "distinctRecipients": 2,
        "firstTimeRecipientShare": 0.5,
        "currentRecipientFamiliarity": "NEW",
    }
    assert built["timeHabits"]["currentHourBand"] == "afternoon"  # 07:05 UTC = 14:05 in Vietnam
    assert built["timeHabits"]["currentIsUnusualHour"] is False
    assert built["memory"]["byPurposeAndRelation"] == [
        {"purpose": "DEPOSIT_SERVICE", "relation": "LANDLORD", "count": 1, "recurringCount": 1}
    ]
    assert built["memory"]["currentRecipient"] == []
    assert built["currentTransaction"] == {
        "purpose": "ONLINE_JOB",
        "scoreDecision": "AI_VERIFY",
        "scoreSignals": ["NEW_RECIPIENT", "AMOUNT_ABOVE_UNUSUAL"],
        "chatSignals": [],
    }


def test_hour_bands_use_vietnam_time(analyze_body):
    shares = _build(analyze_body)["timeHabits"]["hourBandShares"]
    # 03:00Z -> 10h, 05:00Z -> 12h, 11:00Z -> 18h.
    assert shares == {"morning": 0.5, "afternoon": 0.25, "evening": 0.25, "night": 0.0}


def test_memories_of_the_current_recipient_are_listed(analyze_body):
    analyze_body["memories"].append(
        {"recipientKey": "B:TCB:999902458812", "purpose": "GOODS", "relation": "SUPPLIER", "isRecurring": False, "scenarioType": "NONE"}
    )
    assert _build(analyze_body)["memory"]["currentRecipient"] == [
        {"purpose": "GOODS", "relation": "SUPPLIER", "isRecurring": False, "scenarioType": "NONE"}
    ]


def test_empty_profile_is_valid(analyze_body):
    analyze_body["history"] = []
    analyze_body["memories"] = []
    built = _build(analyze_body)
    assert built["amountHabits"]["transactions180d"] == 0
    assert built["amountHabits"]["medianAmount"] is None
    assert built["amountHabits"]["comparedAmountTimesMedian"] is None
    assert built["recipientHabits"]["firstTimeRecipientShare"] is None
    assert built["memory"] == {"byPurposeAndRelation": [], "currentRecipient": []}


def test_marked_scam_and_old_rows_are_excluded(analyze_body):
    analyze_body["history"] += [
        {"recipientKey": "B:VCB:999901236789", "amount": 9000000, "completedAt": "2026-11-20T03:00:00Z", "markedScam": True},
        {"recipientKey": "B:VCB:999901236789", "amount": 9000000, "completedAt": "2026-05-01T03:00:00Z", "markedScam": False},
        {"recipientKey": "B:VCB:999901236789", "amount": 9000000, "completedAt": "2026-12-01T08:00:00Z", "markedScam": False},
    ]
    assert _build(analyze_body)["amountHabits"]["transactions180d"] == 4


def test_profile_never_contains_identifiers(analyze_body):
    analyze_body["chatSignals"] = []
    text = json.dumps(_build(analyze_body), ensure_ascii=False)
    for key in ("999902458812", "999900000000", "999900000011", "TCB", "BIDV", "W:", "B:"):
        assert key not in text
    assert "Facebook" not in text  # the story goes to the LLM separately, never inside the profile


def test_unusual_hour_comes_from_score_signal(analyze_body):
    analyze_body["score"]["signals"].append({"code": "UNUSUAL_HOUR", "detail": "Giờ lạ"})
    assert _build(analyze_body)["timeHabits"]["currentIsUnusualHour"] is True


@pytest.mark.parametrize("age,group", [(18, "18-24"), (24, "18-24"), (25, "25-54"), (54, "25-54"), (55, "55+"), (90, "55+")])
def test_age_groups_match_spec_4_3(age, group):
    assert profile.age_group(age) == group


def test_prepare_keeps_window_edges_and_sorts():
    from datetime import datetime, timezone

    as_of = datetime(2026, 12, 1, tzinfo=timezone.utc)
    rows = [
        HistoryItem(recipient_key="W:0900000002", amount=1, completed_at=datetime(2026, 12, 1, tzinfo=timezone.utc)),
        HistoryItem(recipient_key="W:0900000002", amount=2, completed_at=datetime(2026, 6, 4, tzinfo=timezone.utc)),
        HistoryItem(recipient_key="W:0900000002", amount=3, completed_at=datetime(2026, 6, 3, tzinfo=timezone.utc)),
    ]
    kept = history.prepare(rows, as_of)
    assert [h.amount for h in kept] == [2, 1]  # 180 days back is 2026-06-04
