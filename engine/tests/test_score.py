"""POST /score, Risk Engine Spec 5 and 7 (Test Plan 6.1: Ma trận, Mức quen thuộc, Cộng dồn,
Nâng mức, Lớp nền, Lý do, Hiệu năng, Tất định)."""

import time
from datetime import datetime, timedelta, timezone

import pytest

URL = "/internal/v1/score"
NOW = datetime(2026, 12, 1, 7, 5, tzinfo=timezone.utc)  # 14:05 in Vietnam
U, G = 5_000_000, 15_000_000
TARGET = "B:VCB:999901236789"
KHANG = "W:0900000002"


def iso(moment: datetime) -> str:
    return moment.isoformat().replace("+00:00", "Z")


def row(key=TARGET, amount=1_000_000, days_ago=10.0, scam=False, at=None):
    moment = at or NOW - timedelta(days=days_ago)
    return {"recipientKey": key, "amount": amount, "completedAt": iso(moment), "markedScam": scam}


def body(amount, history=(), key=TARGET, mode="SAFE", note="", chat=(), age_days=1095, created=NOW, unusual=U, guardian=G):
    return {
        "requestId": "score-test",
        "mode": mode,
        "user": {"ageYears": 62, "accountAgeDays": age_days},
        "settings": {"thresholdUnusual": unusual, "thresholdGuardian": guardian, "thresholdSource": "AI", "usualAmountAnswer": None},
        "transaction": {
            "recipientKey": key,
            "recipientType": "WALLET" if key.startswith("W:") else "BANK",
            "amount": amount,
            "note": note,
            "createdAt": iso(created),
        },
        "history": list(history),
        "chatSignals": list(chat),
    }


def score(client, *args, **kwargs) -> dict:
    response = client.post(URL, json=body(*args, **kwargs))
    assert response.status_code == 200, response.text
    result = response.json()
    assert len(result["reasons"]) <= 2 and all(len(r) <= 80 for r in result["reasons"])
    return result


def codes(result) -> list[str]:
    return [s["code"] for s in result["signals"]]


PREVIOUS = [row(days_ago=40)]
FAMILIAR = [row(amount=3_000_000, days_ago=d) for d in (70, 40, 10)]  # median 3M -> P-05 = 6M
CHAT = [{"type": "AUTHORITY_IMPERSONATION", "quote": "Tôi là cán bộ công an quận"}]


# ---------- Matrix: 9 cells, a boundary value belongs to the higher cell ----------


@pytest.mark.parametrize(
    "history,amount,expected",
    [
        ([], U - 1, "ALLOW"),
        ([], U, "AI_VERIFY"),
        ([], G - 1, "AI_VERIFY"),
        ([], G, "GUARDIAN_REQUIRED"),
        (PREVIOUS, U - 1, "ALLOW"),
        (PREVIOUS, U, "AI_VERIFY"),
        (PREVIOUS, G, "AI_VERIFY"),
        (FAMILIAR, 6_000_000 - 1, "ALLOW"),
        (FAMILIAR, 6_000_000, "WARN"),
        (FAMILIAR, 10_000_000, "WARN"),  # between U and G
        (FAMILIAR, 50_000_000, "WARN"),  # above G: still WARN for a familiar recipient
    ],
)
def test_matrix(client, history, amount, expected):
    assert score(client, amount, history)["decision"] == expected


def test_familiar_threshold_uses_p90_when_above_twice_median(client):
    # To-recipient amounts 1, 1, 1, 10 M: 2 x median = 2M, P90 = 7.3M -> threshold 7.3M.
    history = [row(amount=a, days_ago=d) for a, d in ((1_000_000, 90), (1_000_000, 60), (1_000_000, 40), (10_000_000, 30))]
    assert score(client, 7_299_999, history)["decision"] == "ALLOW"
    assert score(client, 7_300_000, history)["decision"] == "WARN"


def test_new_recipient_example_from_api_contract(client, score_body):
    result = client.post(URL, json=score_body).json()
    assert (result["decision"], result["familiarity"], result["comparedAmount"], result["redWarning"]) == (
        "GUARDIAN_REQUIRED", "NEW", 50_000_000, True,
    )
    assert codes(result) == ["NEW_RECIPIENT", "AMOUNT_ABOVE_GUARDIAN", "RISKY_NOTE", "CHAT_SCAM_SIGNALS"]
    assert result["rulesApplied"] == ["BR-04", "BR-07"]
    assert result["reasons"] == ["Đoạn chat có dấu hiệu giống kịch bản lừa đảo", "Số tiền gấp 17 lần mức thường chuyển"]


def test_missing_thresholds_fall_back_to_age_defaults(client):
    # Age 62 -> 2M / 10M (Spec 4.3).
    assert score(client, 2_000_000, unusual=None, guardian=None)["decision"] == "AI_VERIFY"
    assert score(client, 10_000_000, unusual=None, guardian=None)["decision"] == "GUARDIAN_REQUIRED"


# ---------- Familiarity (Spec 5.2) ----------


def test_two_transfers_are_previous_three_are_familiar(client):
    two = [row(days_ago=d) for d in (70, 10)]
    assert score(client, 100_000, two)["familiarity"] == "PREVIOUS"
    assert score(client, 100_000, two + [row(days_ago=40)])["familiarity"] == "FAMILIAR"


@pytest.mark.parametrize("span_days,expected", [(29, "PREVIOUS"), (30, "FAMILIAR")])
def test_span_of_30_days(client, span_days, expected):
    history = [row(days_ago=5 + span_days), row(days_ago=20), row(days_ago=5)]
    assert score(client, 100_000, history)["familiarity"] == expected


def test_last_24_hours_do_not_change_familiarity(client):
    # Three transfers, but the third one is 2 hours old: still PREVIOUS (Spec 5.2).
    history = [row(days_ago=60), row(days_ago=20), row(at=NOW - timedelta(hours=2))]
    assert score(client, 100_000, history)["familiarity"] == "PREVIOUS"
    assert score(client, 100_000, [row(at=NOW - timedelta(hours=2))])["familiarity"] == "NEW"


def test_marked_scam_rows_do_not_count(client):
    history = [row(days_ago=60), row(days_ago=20), row(days_ago=5, scam=True)]
    assert score(client, 100_000, history)["familiarity"] == "PREVIOUS"
    assert score(client, 100_000, [row(days_ago=5, scam=True)])["familiarity"] == "NEW"


def test_rows_older_than_180_days_or_in_the_future_are_ignored(client):
    history = [row(days_ago=200), row(days_ago=190), row(days_ago=185), row(at=NOW + timedelta(hours=1))]
    assert score(client, 100_000, history)["familiarity"] == "NEW"


# ---------- Cumulative 24 h (BR-05) ----------


def test_new_recipient_cumulative_crosses_threshold(client):
    history = [row(amount=3_000_000, at=NOW - timedelta(hours=3))]
    result = score(client, 3_000_000, history)
    assert (result["decision"], result["comparedAmount"]) == ("AI_VERIFY", 6_000_000)
    assert "CUMULATIVE_24H" in codes(result) and "BR-05" in result["rulesApplied"]


def test_cumulative_needs_each_part_below_the_threshold(client):
    history = [row(amount=3_000_000, at=NOW - timedelta(hours=3))]
    result = score(client, 6_000_000, history)  # the new amount alone is already above U
    assert result["comparedAmount"] == 9_000_000 and "CUMULATIVE_24H" not in codes(result)


def test_cumulative_ignores_transfers_older_than_24h(client):
    history = [row(amount=3_000_000, at=NOW - timedelta(hours=25))]
    result = score(client, 3_000_000, history)
    assert result["familiarity"] == "PREVIOUS" and result["comparedAmount"] == 3_000_000


def test_cumulative_can_reach_guardian(client):
    history = [row(amount=8_000_000, at=NOW - timedelta(hours=1))]
    assert score(client, 8_000_000, history)["decision"] == "GUARDIAN_REQUIRED"


# ---------- Signals (Spec 5.5, 5.7) ----------


@pytest.mark.parametrize(
    "note,hit",
    [("nop tien tam giu", True), ("Nộp tiền TẠM   GIỮ", True), ("Đầu tư", True), ("dau tuan", False), ("tien nha", False)],
)
def test_risky_note_phrases(client, note, hit):
    assert ("RISKY_NOTE" in codes(score(client, 100_000, note=note))) is hit


def test_new_account_signal(client):
    assert "NEW_ACCOUNT" in codes(score(client, 100_000, age_days=29))
    assert "NEW_ACCOUNT" not in codes(score(client, 100_000, age_days=30))


def _day_history(n=20):
    # Afternoon transfers to a shop, so the night share is 0%.
    return [row(key="B:ACB:999900000011", amount=200_000, days_ago=i + 2) for i in range(n)]


def test_unusual_hour_at_night_with_daytime_habit(client):
    night = NOW.replace(hour=17, minute=30)  # 00:30 in Vietnam
    assert "UNUSUAL_HOUR" in codes(score(client, 100_000, _day_history(), created=night))
    assert "UNUSUAL_HOUR" not in codes(score(client, 100_000, _day_history(), created=NOW))


def test_unusual_hour_needs_ten_history_rows(client):
    night = NOW.replace(hour=17, minute=30)
    assert "UNUSUAL_HOUR" not in codes(score(client, 100_000, _day_history(9), created=night))


def test_unusual_hour_not_for_night_owls(client):
    night = NOW.replace(hour=17, minute=30)
    history = _day_history(18) + [row(key="B:ACB:999900000011", at=night - timedelta(days=d)) for d in (3, 4)]
    assert "UNUSUAL_HOUR" not in codes(score(client, 100_000, history, created=night))  # 2/20 = 10% at night


def test_high_frequency(client):
    burst = [
        row(key="B:TCB:999900000021", amount=500_000, at=NOW - timedelta(minutes=50)),
        row(key="B:TCB:999900000022", amount=800_000, at=NOW - timedelta(minutes=20)),
    ]
    assert "HIGH_FREQUENCY" in codes(score(client, 900_000, burst))
    assert "HIGH_FREQUENCY" not in codes(score(client, 700_000, burst))  # amount fell
    assert "HIGH_FREQUENCY" not in codes(score(client, 900_000, burst[1:]))  # only one in 60 minutes


# ---------- Escalation R1-R3 (Spec 5.6) ----------


def test_r1_chat_raises_one_step_and_sets_red_warning(client):
    result = score(client, 100_000, chat=CHAT)
    assert (result["decision"], result["redWarning"]) == ("WARN", True)
    assert score(client, U, chat=CHAT)["decision"] == "GUARDIAN_REQUIRED"


def test_r2_needs_two_auxiliary_signals(client):
    assert score(client, 100_000, note="nop tien tam giu")["decision"] == "ALLOW"
    assert score(client, 100_000, note="nop tien tam giu", age_days=5)["decision"] == "WARN"


def test_r1_and_r2_add_up_but_never_above_guardian(client):
    assert score(client, 100_000, note="tam giu", age_days=5, chat=CHAT)["decision"] == "AI_VERIFY"
    assert score(client, G, note="tam giu", age_days=5, chat=CHAT)["decision"] == "GUARDIAN_REQUIRED"


def test_r3_familiar_capped_at_warn(client):
    result = score(client, 50_000_000, FAMILIAR, note="tam giu", age_days=5, chat=CHAT)
    assert (result["decision"], result["redWarning"]) == ("WARN", True)


def test_no_red_warning_without_chat(client):
    assert score(client, G)["redWarning"] is False


# ---------- Base layer (BR-01) ----------


@pytest.mark.parametrize("amount,chat", [(U, ()), (G, ()), (G, CHAT), (100_000, CHAT)])
def test_base_mode_never_above_warn(client, amount, chat):
    result = score(client, amount, mode="BASE", chat=chat)
    assert result["decision"] in {"ALLOW", "WARN"}
    assert result["redWarning"] is bool(chat)


def test_base_mode_records_br01_only_when_it_lowers(client):
    assert "BR-01" in score(client, G, mode="BASE")["rulesApplied"]
    assert "BR-01" not in score(client, 100_000, mode="BASE")["rulesApplied"]


# ---------- Reasons (Spec 7) ----------


def test_allow_has_no_reasons(client):
    assert score(client, 100_000)["reasons"] == []


def test_reasons_follow_priority(client):
    result = score(client, G, note="tam giu", history=[row(key=KHANG, amount=1_000_000, days_ago=30)])
    assert result["reasons"] == ["Số tiền gấp 15 lần mức thường chuyển", "Nội dung chuyển khoản có cụm từ thường gặp trong lừa đảo"]


def test_amount_times_omitted_without_history(client):
    assert score(client, G)["reasons"][0] == "Số tiền vượt mức cần người thân xác nhận"


def test_familiar_warn_reason(client):
    assert score(client, 10_000_000, FAMILIAR)["reasons"] == ["Số tiền cao hơn mức thường chuyển cho người nhận này"]


def test_signal_details_never_contain_the_recipient(client):
    result = score(client, G, history=[row(days_ago=40)], note="tam giu", chat=CHAT)
    assert all("999901236789" not in s["detail"] for s in result["signals"])


# ---------- Performance and determinism ----------


def _big_history(n=500):
    keys = [f"B:ACB:9999000{i:05d}" for i in range(40)] + [TARGET]
    return [row(key=keys[i % len(keys)], amount=50_000 + (i * 7919) % 3_000_000, days_ago=(i % 175) + 0.3) for i in range(n)]


def test_500_history_rows_under_half_a_second(client):
    payload = body(4_000_000, _big_history(), note="phi rut tien")
    client.post(URL, json=payload)  # warm-up
    started = time.perf_counter()
    response = client.post(URL, json=payload)
    elapsed = time.perf_counter() - started
    assert response.status_code == 200
    assert elapsed < 0.5, f"{elapsed:.3f}s"


def test_same_input_same_output(client):
    payload = body(4_000_000, _big_history(), note="phi rut tien", chat=CHAT)
    assert client.post(URL, json=payload).json() == client.post(URL, json=payload).json()
