"""bankSimInterruptionRate, Risk Engine Spec 9.2 (DEC-34).

Runs the engine's own /thresholds/suggest and /score functions on legitimate BankSim customers
that are not used as personas, and reports two rates in safe mode: interruption (any decision other than ALLOW, DEC-26) and
strong intervention (AI_VERIFY or GUARDIAN_REQUIRED).

Method (fixed, decided 01/12):
- Customers: individuals only (gender E = enterprise is excluded), age code 1-6 (code 0 is 18 or
  younger and cannot hold a wallet, BR-29; U is unknown), no fraud row, not a persona source.
- Amounts: BankSim prices are in euro (paper, sections 4 and 7). One official rate for everyone:
  Vietcombank EUR/VND on 01/12/2026 16:23, middle of "mua chuyen khoan" 27,905.20 and "ban"
  29,083.15 = 28,494.175 VND per euro, rounded to 1,000 VND.
- Days 0-149 are history. Thresholds are computed once from that history (like the monthly
  recalculation); each payment in days 150-179 is then scored against everything before it.
- Payment time: BankSim has days only, so the k-th payment of a day is put at 08:00 + 2k hours
  Vietnam time. This avoids inventing night payments or bursts that the data does not show.
- Ages: one age per BankSim age group (paper, table 2: 1 = 19-25, 2 = 26-35, 3 = 36-45,
  4 = 46-55, 5 = 56-65, 6 = over 65); the engine only needs the group.

Usage (from the repo root, engine venv):
  engine\\.venv\\Scripts\\python -I data/scripts/banksim_interruption.py
"""

import csv
import hashlib
import json
import sys
from collections import Counter, defaultdict
from datetime import datetime, timedelta, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "engine"))

from app.config import EVALUATION_RESULT_PATH  # noqa: E402
from app.schemas import Decision, HistoryItem, Mode, ScoreRequest  # noqa: E402
from app.score import score  # noqa: E402
from app.thresholds import suggest_from  # noqa: E402

RAW = ROOT / "data" / "raw" / "bs140513_032310.csv"
RAW_SHA256 = "e37006f76d993bfaec3a02d717b4f0bdc1ebfa5d36449e91fb7c07e225278377"
EUR_TO_VND = 28_494.175  # Vietcombank 01/12/2026 16:23, middle of transfer buy and sell
RATE_SOURCE = "Vietcombank EUR/VND 01/12/2026 16:23: mua chuyen khoan 27,905.20, ban 29,083.15, trung binh 28,494.175"
HISTORY_DAYS = 150
LAST_DAY = 179
START = datetime(2026, 6, 4, tzinfo=timezone.utc)  # BankSim day 0; only relative time matters
VIETNAM_UTC_OFFSET_HOURS = 7
# BankSim paper, table 2. Code 0 (18 or younger) and U (unknown) are left out.
AGE_BY_CODE = {"1": 22, "2": 30, "3": 40, "4": 50, "5": 60, "6": 70}
INDIVIDUAL_GENDERS = {"F", "M", "U"}  # paper, table 3: E = ENTERPRISE
PERSONA_SOURCES = {"C1898673978", "C2056015074", "C947315968", "C1761368684", "C137986193", "C718589253", "C115986226"}


def load() -> dict[str, list[dict]]:
    if hashlib.sha256(RAW.read_bytes()).hexdigest() != RAW_SHA256:
        raise SystemExit(f"{RAW} is not the verified BankSim file")
    customers: dict[str, list[dict]] = defaultdict(list)
    with RAW.open(encoding="utf-8", newline="") as f:
        for r in csv.DictReader(f, quotechar="'"):
            customers[r["customer"]].append(r)
    return customers


def eligible(rows: list[dict]) -> bool:
    return (
        rows[0]["customer"] not in PERSONA_SOURCES
        and rows[0]["age"] in AGE_BY_CODE
        and rows[0]["gender"] in INDIVIDUAL_GENDERS
        and not any(r["fraud"] == "1" for r in rows)
    )


def to_payments(rows: list[dict]) -> list[tuple[datetime, str, int]]:
    paid = [r for r in rows if float(r["amount"]) > 0]
    per_day: Counter = Counter()
    payments = []
    for r in sorted(paid, key=lambda r: int(r["step"])):  # stable: file order within a day
        day = int(r["step"])
        hour_vn = 8 + 2 * per_day[day]
        per_day[day] += 1
        at = START + timedelta(days=day, hours=hour_vn - VIETNAM_UTC_OFFSET_HOURS)
        key = "B:BSIM:" + "".join(c for c in r["merchant"] if c.isdigit())
        vnd = max(1000, round(float(r["amount"]) * EUR_TO_VND / 1000) * 1000)
        payments.append((at, key, vnd))
    return payments


def evaluate_customer(rows: list[dict]) -> list[dict]:
    age = AGE_BY_CODE[rows[0]["age"]]
    payments = to_payments(rows)
    cutoff = START + timedelta(days=HISTORY_DAYS)
    history = [HistoryItem(recipient_key=k, amount=a, completed_at=t) for t, k, a in payments if t < cutoff]
    thresholds = suggest_from(history, age, None)
    results = []
    for at, key, amount in payments:
        if at < cutoff:
            continue
        request = ScoreRequest(
            request_id="banksim",
            mode=Mode.SAFE,
            user={"age_years": age, "account_age_days": 1095},
            settings={
                "threshold_unusual": thresholds.threshold_unusual,
                "threshold_guardian": thresholds.threshold_guardian,
                "threshold_source": thresholds.source,
            },
            transaction={"recipient_key": key, "recipient_type": "BANK", "amount": amount, "note": "", "created_at": at},
            history=history,
        )
        result = score(request)
        results.append({"decision": result.decision.value, "familiarity": result.familiarity.value,
                        "signals": [s.code for s in result.signals]})
        history.append(HistoryItem(recipient_key=key, amount=amount, completed_at=at))
    return results


def main() -> int:
    customers = load()
    chosen = {c: rows for c, rows in customers.items() if eligible(rows)}
    decisions: Counter = Counter()
    familiarity: Counter = Counter()
    signals: Counter = Counter()
    by_age: dict[int, Counter] = defaultdict(Counter)
    interrupted_customers = 0
    for rows in chosen.values():
        results = evaluate_customer(rows)
        age = AGE_BY_CODE[rows[0]["age"]]
        hit = False
        for r in results:
            decisions[r["decision"]] += 1
            familiarity[r["familiarity"]] += 1
            signals.update(r["signals"])
            by_age[age][r["decision"] != Decision.ALLOW.value] += 1
            hit = hit or r["decision"] != Decision.ALLOW.value
        interrupted_customers += hit

    total = sum(decisions.values())
    interrupted = total - decisions[Decision.ALLOW.value]
    rate = round(interrupted / total, 4)
    strong = decisions[Decision.AI_VERIFY.value] + decisions[Decision.GUARDIAN_REQUIRED.value]
    strong_rate = round(strong / total, 4)
    summary = {
        "customers": len(chosen),
        "scoredPayments": total,
        "interruptedPayments": interrupted,
        "bankSimInterruptionRate": rate,
        "bankSimStrongInterventionRate": strong_rate,
        "customersInterruptedAtLeastOnce": round(interrupted_customers / len(chosen), 4),
        "decisions": dict(decisions),
        "familiarity": dict(familiarity),
        "signals": dict(signals.most_common()),
        "rateByAge": {str(a): round(c[True] / (c[True] + c[False]), 4) for a, c in sorted(by_age.items())},
    }
    print(json.dumps(summary, ensure_ascii=False, indent=1))

    current = json.loads(EVALUATION_RESULT_PATH.read_text(encoding="utf-8")) if EVALUATION_RESULT_PATH.is_file() else {"testCases": 0}
    current["bankSimInterruptionRate"] = rate
    current["bankSimStrongInterventionRate"] = strong_rate
    # Extra field for slides and Test Plan 7; /evaluation ignores it.
    current["bankSimRun"] = {
        "source": "ealaxi/banksim1 (CC BY-NC-SA 4.0)",
        "customers": len(chosen),
        "scoredPayments": total,
        "method": "individuals aged 19+, days 0-149 history, days 150-179 scored in SAFE mode",
        "exchangeRate": RATE_SOURCE,
        "runAt": datetime.now(timezone.utc).isoformat(timespec="seconds"),
    }
    EVALUATION_RESULT_PATH.parent.mkdir(parents=True, exist_ok=True)
    EVALUATION_RESULT_PATH.write_text(json.dumps(current, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"result: {EVALUATION_RESULT_PATH}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
