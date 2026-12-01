"""data/scripts/banksim_interruption.py helpers, on synthetic rows (the BankSim file is not in git)."""

import importlib.util
from datetime import timedelta

import pytest

from app.config import ENGINE_ROOT

_spec = importlib.util.spec_from_file_location(
    "banksim_interruption", ENGINE_ROOT.parent / "data" / "scripts" / "banksim_interruption.py"
)
bi = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(bi)


def _row(step, amount, merchant="M348934600", customer="C1", age="3", fraud="0", gender="F"):
    return {"step": str(step), "customer": customer, "age": age, "gender": gender, "merchant": merchant, "amount": str(amount), "fraud": fraud}


@pytest.mark.parametrize(
    "rows,ok",
    [
        ([_row(0, 10)], True),
        ([_row(0, 10), _row(1, 10, fraud="1")], False),  # any fraud row excludes the customer
        ([_row(0, 10, age="U")], False),  # unknown age code
        ([_row(0, 10, age="0")], False),  # 18 or younger: no wallet (BR-29)
        ([_row(0, 10, gender="E")], False),  # enterprise, not a person
        ([_row(0, 10, gender="U")], True),  # unknown gender is still a person
        ([_row(0, 10, customer="C1898673978")], False),  # persona source customer
    ],
)
def test_eligible(rows, ok):
    assert bi.eligible(rows) is ok


def test_euro_converted_at_one_official_rate_and_zero_dropped():
    payments = bi.to_payments([_row(0, 10), _row(1, 26.9), _row(2, 0)])
    # 10 EUR x 28,494.175 = 284,941.75 -> 285,000; 26.9 EUR -> 766,493.3 -> 766,000.
    assert [a for _, _, a in payments] == [285_000, 766_000]


def test_same_day_payments_are_two_hours_apart_in_daytime():
    payments = bi.to_payments([_row(5, 10), _row(5, 10), _row(5, 10)])
    times = [t for t, _, _ in payments]
    assert times[1] - times[0] == timedelta(hours=2)
    vietnam_hours = [(t + timedelta(hours=7)).hour for t in times]
    assert vietnam_hours == [8, 10, 12]


def test_merchant_becomes_a_valid_recipient_key():
    (_, key, _), = bi.to_payments([_row(0, 10, merchant="M1823072687")])
    assert key == "B:BSIM:1823072687"


def test_only_last_30_days_are_scored():
    rows = [_row(day, 10 + day % 3) for day in range(0, 180, 3)]
    results = bi.evaluate_customer(rows)
    assert len(results) == len([d for d in range(0, 180, 3) if d >= 150])
    assert all(r["familiarity"] == "FAMILIAR" for r in results)  # same merchant all along
