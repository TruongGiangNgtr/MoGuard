"""POST /thresholds/suggest, Risk Engine Spec 4 (Test Plan 6.1, "Ngưỡng")."""

import random
from fractions import Fraction

import pytest

from app import thresholds

URL = "/internal/v1/thresholds/suggest"
MILLION = 1_000_000


def _history(amounts, marked_scam=False):
    return [
        {"recipientKey": "W:0900000002", "amount": a, "completedAt": "2026-11-10T02:00:00Z", "markedScam": marked_scam}
        for a in amounts
    ]


def _suggest(client, amounts, age=62, usual=None, extra=()):
    body = {"user": {"ageYears": age, "accountAgeDays": 1095}, "history": _history(amounts) + list(extra), "usualAmountAnswer": usual}
    response = client.post(URL, json=body)
    assert response.status_code == 200, response.text
    return response.json()


def test_worked_example(client):
    # 1..10 million: P90 = 9.1M, 3 x P95 = 3 x 9.55M = 28.65M, w = min(1, 10/30) = 1/3, age 62 -> 2M / 10M.
    # unusual  = 9.1/3 + 2 x 2/3   = 4.3667M -> 4.4M
    # guardian = 28.65/3 + 10 x 2/3 = 16.2167M -> 16.3M
    body = _suggest(client, [i * MILLION for i in range(1, 11)])
    assert body == {
        "thresholdUnusual": 4_400_000,
        "thresholdGuardian": 16_300_000,
        "source": "AI",
        "basedOnTransactions": 10,
        "personalWeight": 0.33,
    }


@pytest.mark.parametrize(
    "age,expected",
    [(18, (1, 5)), (24, (1, 5)), (25, (5, 20)), (54, (5, 20)), (55, (2, 10)), (90, (2, 10))],
)
def test_empty_history_uses_age_defaults(client, age, expected):
    body = _suggest(client, [], age=age)
    assert (body["thresholdUnusual"], body["thresholdGuardian"]) == (expected[0] * MILLION, expected[1] * MILLION)
    assert (body["source"], body["basedOnTransactions"], body["personalWeight"]) == ("DEFAULT", 0, 0.0)


def test_usual_amount_answer_replaces_age_table(client):
    # FR-SAFE-03: 2x and 6x the answer, rounded up: 2,469,134 -> 2.5M; 7,407,402 -> 7.5M.
    body = _suggest(client, [], age=62, usual=1_234_567)
    assert (body["thresholdUnusual"], body["thresholdGuardian"]) == (2_500_000, 7_500_000)


def test_usual_amount_answer_is_blended_like_the_age_default(client):
    # n = 20 -> w = 2/3. Personal 2M / 6M, answer 1M -> defaults 2M / 6M: result 2M / 6M.
    body = _suggest(client, [2 * MILLION] * 20, age=30, usual=MILLION)
    assert (body["thresholdUnusual"], body["thresholdGuardian"], body["personalWeight"]) == (2_000_000, 6_000_000, 0.67)


def test_exact_boundary_is_not_rounded_up_again(client):
    # n = 15 -> w = 1/2; unusual = 0.5 x 2M + 0.5 x 2M = 2M exactly; guardian = 0.5 x 6M + 0.5 x 10M = 8M.
    body = _suggest(client, [2 * MILLION] * 15)
    assert (body["thresholdUnusual"], body["thresholdGuardian"]) == (2_000_000, 8_000_000)


@pytest.mark.parametrize("n,weight", [(1, 0.03), (5, 0.17), (15, 0.5), (29, 0.97), (30, 1.0), (180, 1.0)])
def test_personal_weight_is_min_1_n_over_30(client, n, weight):
    assert _suggest(client, [MILLION] * n)["personalWeight"] == weight


def test_from_30_transactions_age_defaults_no_longer_count(client):
    # BR-26: same history, different age groups -> same thresholds once n >= 30.
    amounts = [300_000 + 10_000 * i for i in range(30)]
    young, middle, old = (_suggest(client, amounts, age=a) for a in (20, 40, 70))
    assert young == middle == old
    assert young["personalWeight"] == 1.0


def test_below_30_transactions_age_defaults_still_count(client):
    amounts = [300_000 + 10_000 * i for i in range(29)]
    assert _suggest(client, amounts, age=20) != _suggest(client, amounts, age=40)


def test_marked_scam_rows_are_ignored(client):
    scam = _history([90 * MILLION] * 5, marked_scam=True)
    plain = _suggest(client, [i * MILLION for i in range(1, 11)])
    with_scam = _suggest(client, [i * MILLION for i in range(1, 11)], extra=scam)
    assert with_scam == plain


def test_only_marked_scam_rows_means_default(client):
    body = _suggest(client, [], extra=_history([MILLION] * 3, marked_scam=True))
    assert (body["source"], body["basedOnTransactions"]) == ("DEFAULT", 0)


def test_results_are_multiples_of_100k_and_guardian_above_unusual(client):
    rng = random.Random(7)
    for _ in range(200):
        amounts = [rng.randint(1, 500) * 10_000 for _ in range(rng.randint(1, 120))]
        body = _suggest(client, amounts, age=rng.choice([20, 40, 70]))
        assert body["thresholdUnusual"] % 100_000 == 0 and body["thresholdGuardian"] % 100_000 == 0
        assert body["thresholdGuardian"] > body["thresholdUnusual"]


def test_deterministic_and_order_independent(client):
    amounts = [300_000, 7_000_000, 1_250_000, 90_000, 2_500_000]
    first = _suggest(client, amounts)
    assert _suggest(client, list(reversed(amounts))) == first


@pytest.mark.parametrize(
    "values,q,expected",
    [
        ([5], 90, Fraction(5)),
        ([1, 2], 90, Fraction(19, 10)),
        ([10, 20, 30, 40], 95, Fraction(385, 10)),  # position 2.85 -> 30 + 0.85 x 10
        ([3, 1, 2], 50, Fraction(2)),
    ],
)
def test_percentile_matches_numpy_linear(values, q, expected):
    assert thresholds.percentile(values, q) == expected


@pytest.mark.parametrize("value,expected", [(Fraction(1), 100_000), (Fraction(100_000), 100_000), (Fraction(100_001), 200_000)])
def test_round_up_to_100k(value, expected):
    assert thresholds.round_up(value) == expected


def test_guardian_is_lifted_when_rounding_makes_it_equal():
    # The P-04 multiplier keeps this rare; the guard still holds when it happens.
    original = thresholds.round_up

    def fake_round(value, step=100_000):
        return 1_000_000

    try:
        thresholds.round_up = fake_round
        body = thresholds.suggest_from([], 62, None)
    finally:
        thresholds.round_up = original
    assert (body.threshold_unusual, body.threshold_guardian) == (1_000_000, 1_100_000)
