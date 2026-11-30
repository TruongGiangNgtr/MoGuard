"""Mock-vs-engine parity cases, Test Plan 6.3 (DEC-37).

One shared input file feeds both the backend's C# Mock and the real engine; RISK_ENGINE_URL is
set again only when every case agrees on decision, familiarity and comparedAmount (/score) and on
thresholdUnusual, thresholdGuardian and source (/thresholds/suggest).

Usage (from the repo root, engine venv):
  engine\\.venv\\Scripts\\python -I data/scripts/parity.py build      # writes data/parity/cases.json
  engine\\.venv\\Scripts\\python -I data/scripts/parity.py engine     # writes data/parity/engine_results.json
  engine\\.venv\\Scripts\\python -I data/scripts/parity.py compare data/parity/mock_results.json

The backend side reads cases.json, calls MockRiskEngineClient for every case and writes
mock_results.json in the same shape: {"score": {id: response}, "thresholds": {id: response}}.
Demo scenarios use the simulated thresholds of Spec 4.4 until the official seed exists.
"""

import json
import sys
import uuid
from datetime import datetime, timedelta, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PARITY_DIR = ROOT / "data" / "parity"
CASES_PATH = PARITY_DIR / "cases.json"
ENGINE_RESULTS_PATH = PARITY_DIR / "engine_results.json"

NOW = datetime(2026, 12, 1, 7, 5, tzinfo=timezone.utc)
TARGET = "B:VCB:999901236789"
SHOP = "B:ACB:999900000011"


def iso(moment: datetime) -> str:
    return moment.isoformat().replace("+00:00", "Z")


def row(key=TARGET, amount=1_000_000, days_ago=10.0, scam=False, hours_ago=None):
    moment = NOW - (timedelta(hours=hours_ago) if hours_ago is not None else timedelta(days=days_ago))
    return {"recipientKey": key, "amount": amount, "completedAt": iso(moment), "markedScam": scam}


def score_request(case_id, amount, history=(), key=TARGET, mode="SAFE", note="", age=62, account_days=1095,
                  unusual=5_000_000, guardian=15_000_000, chat=()):
    return {
        # The backend's ScoreRequest.RequestId is a Guid; derive a stable one from the case id.
        "requestId": str(uuid.uuid5(uuid.NAMESPACE_URL, f"moguard-parity/{case_id}")),
        "mode": mode,
        "user": {"ageYears": age, "accountAgeDays": account_days},
        "settings": {"thresholdUnusual": unusual, "thresholdGuardian": guardian, "thresholdSource": "AI", "usualAmountAnswer": None},
        "transaction": {
            "recipientKey": key,
            "recipientType": "WALLET" if key.startswith("W:") else "BANK",
            "amount": amount,
            "note": note,
            "createdAt": iso(NOW),
        },
        "history": list(history),
        "chatSignals": list(chat),
    }


def build_cases() -> dict:
    familiar = [row(amount=3_000_000, days_ago=d) for d in (70, 40, 10)]
    previous = [row(days_ago=40)]
    chat = [{"type": "AUTHORITY_IMPERSONATION", "quote": "Tôi là cán bộ công an quận"}]
    score = []

    def add(case_id, description, *args, **kwargs):
        score.append({"id": case_id, "description": description, "request": score_request(case_id, *args, **kwargs)})

    # Matrix (SRS 5), boundaries belong to the higher cell.
    add("M-NEW-LOW", "Mới, dưới U", 4_999_999)
    add("M-NEW-U", "Mới, đúng U", 5_000_000)
    add("M-NEW-MID", "Mới, giữa U và G", 14_999_999)
    add("M-NEW-G", "Mới, đúng G", 15_000_000)
    add("M-PREV-LOW", "Từng chuyển, dưới U", 4_999_999, previous)
    add("M-PREV-U", "Từng chuyển, đúng U", 5_000_000, previous)
    add("M-PREV-G", "Từng chuyển, từ G", 15_000_000, previous)
    add("M-FAM-LOW", "Quen thuộc, dưới P-05 (6M)", 5_999_999, familiar)
    add("M-FAM-P05", "Quen thuộc, đúng P-05", 6_000_000, familiar)
    add("M-FAM-G", "Quen thuộc, từ G", 50_000_000, familiar)
    fam_p90 = [row(amount=a, days_ago=d) for a, d in ((1_000_000, 90), (1_000_000, 60), (1_000_000, 40), (10_000_000, 30))]
    add("M-FAM-P90", "Quen thuộc, P90 nội suy tuyến tính = 7,3M", 7_300_000, fam_p90)
    # Familiarity (Spec 5.2).
    add("F-TWO", "2 lần chuyển: Từng chuyển", 100_000, [row(days_ago=70), row(days_ago=10)])
    add("F-SPAN-29", "3 lần, trải 29 ngày", 100_000, [row(days_ago=34), row(days_ago=20), row(days_ago=5)])
    add("F-SPAN-30", "3 lần, trải 30 ngày", 100_000, [row(days_ago=35), row(days_ago=20), row(days_ago=5)])
    add("F-LAST-24H", "Lần thứ 3 trong 24 giờ gần nhất", 100_000, [row(days_ago=60), row(days_ago=20), row(hours_ago=2)])
    add("F-SCAM", "Giao dịch markedScam bị loại", 100_000, [row(days_ago=60), row(days_ago=20), row(days_ago=5, scam=True)])
    add("F-OLD", "Giao dịch quá 180 ngày bị loại", 100_000, [row(days_ago=200), row(days_ago=190), row(days_ago=185)])
    # Cumulative 24 h (BR-05).
    add("C-CROSS-U", "Mới, 3M trong 24 giờ + 3M", 3_000_000, [row(amount=3_000_000, hours_ago=3)])
    add("C-CROSS-G", "Mới, 8M trong 24 giờ + 8M", 8_000_000, [row(amount=8_000_000, hours_ago=1)])
    add("C-OLDER", "Lần trước cách 25 giờ: Từng chuyển", 3_000_000, [row(amount=3_000_000, hours_ago=25)])
    # Base layer, chat, auxiliary signals.
    add("B-BASE-G", "Lớp nền, từ G", 15_000_000, mode="BASE")
    add("R-NOTE", "Một tín hiệu phụ (RISKY_NOTE)", 100_000, note="nop tien tam giu")
    add("R-TWO-AUX", "Hai tín hiệu phụ (RISKY_NOTE + NEW_ACCOUNT)", 100_000, note="nop tien tam giu", account_days=5)
    add("R-CHAT", "Đoạn chat có dấu hiệu", 100_000, chat=chat)
    add("D-NO-THRESHOLD", "Chưa có ngưỡng: mặc định theo tuổi 62", 2_000_000, unusual=None, guardian=None)

    # Demo scenarios (Data Model 8.3) with Spec 4.4 simulated thresholds.
    khang = "W:0900000002"
    lan_khang = [row(key=khang, amount=3_000_000, days_ago=d) for d in (160, 130, 100, 70, 40, 10)]
    add("S1", "LAN → KHANG 3M", 3_000_000, lan_khang, key=khang, unusual=2_300_000, guardian=8_900_000)
    add("S2", "LAN → KHANG 30M", 30_000_000, lan_khang, key=khang, unusual=2_300_000, guardian=8_900_000)
    add("S3", "LAN → SCAM-POLICE 50M", 50_000_000, lan_khang, note="nop tien tam giu", unusual=2_300_000, guardian=8_900_000)
    add("S4", "BAO → SCAM-JOB 2M", 2_000_000, key="B:TCB:999902458812", age=20, account_days=365, unusual=400_000, guardian=6_000_000)
    add("S5", "AN → LANDLORD-NEW 6M", 6_000_000, key="B:BIDV:999905634218", age=21, account_days=730, unusual=600_000, guardian=8_000_000)
    add("S6", "TU → SUPPLIER-NEW 5M (lớp nền)", 5_000_000, key="B:VPB:999906987150", mode="BASE", age=27, unusual=11_900_000, guardian=35_000_000)
    add("S7", "TU → SCAM-INVEST, có đoạn chat (lớp nền)", 2_000_000, key="B:MB:999903771045", mode="BASE", age=27,
        unusual=11_900_000, guardian=35_000_000, chat=[{"type": "INVESTMENT_PROMISE", "quote": "lãi 30% mỗi tháng"}])
    add("S8-THU", "THU → SUPPLIER-NEW2, vùng U–G", 5_000_000, key="B:TPB:999908451326", age=48, account_days=1460, unusual=4_000_000, guardian=12_000_000)
    add("S8-BAO", "BAO → SUPPLIER-NEW2, vùng U–G", 2_000_000, key="B:TPB:999908451326", age=20, account_days=365, unusual=400_000, guardian=6_000_000)

    def thresholds(case_id, description, amounts, age=62, usual=None, scam_amounts=()):
        history = [row(key=SHOP, amount=a, days_ago=1 + i) for i, a in enumerate(amounts)]
        history += [row(key=SHOP, amount=a, days_ago=2, scam=True) for a in scam_amounts]
        return {"id": case_id, "description": description,
                "request": {"user": {"ageYears": age, "accountAgeDays": 1095}, "history": history, "usualAmountAnswer": usual}}

    threshold_cases = [
        thresholds("T-EMPTY-20", "Không lịch sử, 20 tuổi", [], age=20),
        thresholds("T-EMPTY-24", "Không lịch sử, 24 tuổi", [], age=24),
        thresholds("T-EMPTY-25", "Không lịch sử, 25 tuổi", [], age=25),
        thresholds("T-EMPTY-54", "Không lịch sử, 54 tuổi", [], age=54),
        thresholds("T-EMPTY-55", "Không lịch sử, 55 tuổi", [], age=55),
        thresholds("T-ANSWER", "Câu trả lời FR-SAFE-03 1.234.567", [], usual=1_234_567),
        thresholds("T-1-10M", "1..10 triệu, 62 tuổi", [i * 1_000_000 for i in range(1, 11)]),
        thresholds("T-BOUNDARY", "20 lần 2M: biên 100.000", [2_000_000] * 20),
        thresholds("T-SCAM", "markedScam bị loại", [i * 1_000_000 for i in range(1, 11)], scam_amounts=[90_000_000] * 5),
        thresholds("T-SMALL", "Khoản nhỏ kiểu sinh viên", [30_000 + 7_000 * i for i in range(60)], age=20),
        thresholds("T-MIXED", "Khoản hỗn hợp", [300_000, 7_000_000, 1_250_000, 90_000, 2_500_000] * 8, age=40),
    ]
    return {"generatedFor": "Test Plan 6.3", "now": iso(NOW), "score": score, "thresholds": threshold_cases}


def run_engine(cases: dict) -> dict:
    sys.path.insert(0, str(ROOT / "engine"))
    from app.schemas import ScoreRequest, ThresholdsRequest  # noqa: E402
    from app.score import score  # noqa: E402
    from app.thresholds import suggest  # noqa: E402

    return {
        "score": {c["id"]: score(ScoreRequest.model_validate(c["request"])).model_dump(by_alias=True, mode="json") for c in cases["score"]},
        "thresholds": {c["id"]: suggest(ThresholdsRequest.model_validate(c["request"])).model_dump(by_alias=True, mode="json") for c in cases["thresholds"]},
    }


SCORE_FIELDS = ("decision", "familiarity", "comparedAmount")
THRESHOLD_FIELDS = ("thresholdUnusual", "thresholdGuardian", "source")


def compare(engine: dict, mock: dict, cases: dict) -> list[str]:
    mismatches = []
    for kind, fields in (("score", SCORE_FIELDS), ("thresholds", THRESHOLD_FIELDS)):
        for case in cases[kind]:
            a, b = engine[kind].get(case["id"]), mock[kind].get(case["id"])
            if b is None:
                mismatches.append(f"{kind} {case['id']}: missing in mock results")
                continue
            for field in fields:
                if a[field] != b[field]:
                    mismatches.append(f"{kind} {case['id']} ({case['description']}): {field} engine={a[field]} mock={b[field]}")
    return mismatches


def _write(path: Path, data: dict) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")


def main(argv: list[str]) -> int:
    command = argv[0] if argv else ""
    if command == "build":
        _write(CASES_PATH, build_cases())
        print(f"wrote {CASES_PATH}")
        return 0
    cases = json.loads(CASES_PATH.read_text(encoding="utf-8"))
    if command == "engine":
        _write(ENGINE_RESULTS_PATH, run_engine(cases))
        print(f"wrote {ENGINE_RESULTS_PATH}")
        return 0
    if command == "compare" and len(argv) == 2:
        engine = json.loads(ENGINE_RESULTS_PATH.read_text(encoding="utf-8"))
        mock = json.loads(Path(argv[1]).read_text(encoding="utf-8"))
        mismatches = compare(engine, mock, cases)
        total = len(cases["score"]) + len(cases["thresholds"])
        print("\n".join(mismatches) or "all cases agree")
        print(f"{total} cases, {len(mismatches)} mismatching fields")
        return 1 if mismatches else 0
    print(__doc__)
    return 2


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
