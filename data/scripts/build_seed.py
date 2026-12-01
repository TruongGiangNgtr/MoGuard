"""Build data/seed/moguard-seed.json (schema: data/seed-schema.md).

Shopping lines of every persona, and TU's stock purchases, come from one real BankSim customer each
(DEC-34, team decision 01/12): the customer's rows are sub-sampled evenly to the Data Model 8.2
frequency (order, relative spacing, repeat pattern and amount shape kept), amounts become VND as
(amount / customer median) x the anchor median of that line, rounded to 1,000. Merchants map to
directory accounts by how often the customer used them. Every other line (income, rent, utilities,
transfers between personas, THU's suppliers, friends) is laid over from Data Model 8.2 so the demo
scenarios of Data Model 8.3 hold.

Thresholds are computed with the engine's own function (DEC-32). Fixed random seed: the same
input always gives the same file.

Usage (from the repo root, engine venv):
  engine\\.venv\\Scripts\\python -I data/scripts/build_seed.py
"""

import csv
import hashlib
import json
import random
import statistics
import sys
from collections import Counter
from datetime import datetime, timedelta, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "engine"))

from app import ENGINE_VERSION  # noqa: E402
from app.schemas import HistoryItem  # noqa: E402
from app.thresholds import suggest_from  # noqa: E402

RAW = ROOT / "data" / "raw" / "bs140513_032310.csv"
RAW_SHA256 = "e37006f76d993bfaec3a02d717b4f0bdc1ebfa5d36449e91fb7c07e225278377"
OUT = ROOT / "data" / "seed" / "moguard-seed.json"
RANDOM_SEED = 20261201
DAY = 86_400
WINDOW_DAYS = 180
OPENING_OFFSET = WINDOW_DAYS * DAY
MIN_FINAL_BALANCE = 200_000_000
MONTHS = 6

# ---------- Personas (Data Model 8.1) ----------

PERSONAS = [
    # code, name, age, phone, account age (days), safe mode
    ("LAN", "Nguyễn Thị Lan", 62, "0900000001", 3 * 365, "ON"),
    ("KHANG", "Trần Minh Khang", 36, "0900000002", 5 * 365, "OFF"),
    ("HOA", "Trần Thu Hoa", 33, "0900000003", 4 * 365, "OFF"),
    ("BAO", "Lê Quốc Bảo", 20, "0900000004", 1 * 365, "ON"),
    ("THU", "Phạm Thị Thu", 48, "0900000005", 4 * 365, "ON"),
    ("AN", "Đỗ Minh An", 21, "0900000006", 2 * 365, "ON"),
    ("TU", "Võ Thanh Tú", 27, "0900000007", 3 * 365, "OFF"),
]
WALLET = {code: f"W:{phone}" for code, _, _, phone, _, _ in PERSONAS}

GUARDIAN_LINKS = [
    ("LAN", "KHANG", "Con trai"),
    ("LAN", "HOA", "Con gái"),
    ("BAO", "THU", "Mẹ"),
    ("THU", "BAO", "Con trai"),
    ("AN", "HOA", "Chị họ"),
]

# BankSim source customer per persona (chosen 01/12). THU has no shopping line in Data Model 8.2,
# so her customer is not used (see data/README.md).
SOURCE_CUSTOMERS = {
    "LAN": "C1898673978",
    "KHANG": "C2056015074",
    "HOA": "C947315968",
    "BAO": "C1761368684",
    "AN": "C718589253",
    "TU": "C115986226",
}
# BankSim-filled line: (category, target count over 6 months, anchor median VND), Data Model 8.2.
BANKSIM_LINES = {
    "LAN": ("SHOP", 30, 250_000),  # 4-6 a month, 100k-400k
    "KHANG": ("SHOP", 60, 800_000),  # 8-12 a month, 100k-1.5M
    "HOA": ("SHOP", 48, 550_000),  # 6-10 a month, 100k-1M
    "BAO": ("SHOP", 75, 90_000),  # 10-15 a month, 30k-150k
    "AN": ("SHOP", 60, 275_000),  # 8-12 a month, 50k-500k
    "TU": ("SUPPLIER", 48, 8_500_000),  # 6-10 a month, 2M-15M
}
NEW_SUPPLIER_AFTER_DAY = 30  # a TU supplier first seen after day 30 counts as new
TU_IMPORT_SUPPLIERS = 10  # supplier accounts reserved for TU stock purchases; then 2 shipping, 2 for THU

# ---------- Bank directory (Data Model 9) ----------

DEMO_ACCOUNTS = [
    ("SCAM-POLICE", "VCB", "999901236789", "TRAN VAN BINH", "INDIVIDUAL"),
    ("SCAM-JOB", "TCB", "999902458812", "NGUYEN THI MAI", "INDIVIDUAL"),
    ("SCAM-INVEST", "MB", "999903771045", "LE HOANG PHUC", "INDIVIDUAL"),
    ("SCAM-SHIPPER", "ACB", "999904120397", "PHAM VAN TOAN", "INDIVIDUAL"),
    ("LANDLORD-NEW", "BIDV", "999905634218", "HOANG THI NGOC", "LANDLORD"),
    ("SUPPLIER-NEW", "VPB", "999906987150", "CONG TY TNHH THOI TRANG SAO MOC", "SUPPLIER"),
    ("SUPPLIER-NEW2", "TPB", "999908451326", "CONG TY TNHH VAI SOI AN PHAT", "SUPPLIER"),
    ("UTILITY-POWER", "VTB", "999907000111", "CONG TY DIEN LUC DEMO", "UTILITY"),
    ("UTILITY-WATER", "VTB", "999907000222", "CONG TY CAP NUOC DEMO", "UTILITY"),
]
BANKS = ["VCB", "TCB", "BIDV", "VTB", "ACB", "MB", "VPB", "TPB"]
SHOP_NAMES = [
    "TAP HOA CO BA", "CUA HANG MINH TAM", "SIEU THI MINI AN BINH", "QUAN COM HONG PHUC", "TIEM BANH THANH HUONG",
    "NHA THUOC KIM NGAN", "CUA HANG GAO PHU AN", "QUAN PHO HAI THANH", "SHOP THOI TRANG MAI LINH",
    "CUA HANG DIEN MAY THANH CONG", "TIEM CAT TOC HAI DANG", "QUAN CA PHE GIO NAM",
]
SUPPLIER_NAMES = [
    "CONG TY TNHH VAI HOANG LONG", "CO SO MAY MAC THANH BINH", "CONG TY TNHH PHU LIEU NAM VIET",
    "CO SO DONG GOI AN KHANG", "CONG TY TNHH GIAO NHAN TOC DO", "CONG TY TNHH VAN CHUYEN BAC NAM",
    "CO SO TUI XACH MINH ANH", "CONG TY TNHH GIAY DEP PHUONG DONG", "CO SO PHU KIEN NGOC TRAM",
    "CONG TY TNHH MY PHAM HOA SEN", "CO SO GOM SU BINH MINH", "CONG TY TNHH DO CHOI TRI VIET",
    "CO SO NHAN MAC DUC TAI", "CONG TY TNHH BAO BI THANH DAT",
]
LANDLORD_NAMES = ["NGUYEN VAN HUNG", "TRAN THI THU HA", "LE VAN DUC", "PHAM THI HONG"]
INDIVIDUAL_NAMES = ["VU MINH TUAN", "DANG THI LAN ANH", "BUI QUANG HUY", "NGO THANH TAM", "DO THI KIM CHI", "HO VAN PHAT"]


def _validate_raw() -> None:
    digest = hashlib.sha256(RAW.read_bytes()).hexdigest()
    if digest != RAW_SHA256:
        raise SystemExit(f"{RAW} is not the verified BankSim file (sha256 {digest})")


def load_customers(ids: set[str]) -> dict[str, list[tuple[int, str, float]]]:
    rows: dict[str, list[tuple[int, str, float]]] = {i: [] for i in ids}
    with RAW.open(encoding="utf-8", newline="") as f:
        reader = csv.DictReader(f, quotechar="'")
        for r in reader:
            if r["customer"] in rows:
                rows[r["customer"]].append((int(r["step"]), r["merchant"], float(r["amount"])))
    for customer, items in rows.items():
        items.sort(key=lambda x: x[0])
        if not items:
            raise SystemExit(f"customer {customer} not found in BankSim")
    return rows


def subsample(items: list, target: int) -> list:
    """Evenly spaced picks: keeps order and the relative spacing of the original sequence."""
    if len(items) <= target:
        return list(items)
    return [items[round(i * (len(items) - 1) / (target - 1))] for i in range(target)]


class Builder:
    def __init__(self) -> None:
        self.rng = random.Random(RANDOM_SEED)
        self.directory: list[dict] = []
        self.used_numbers = {a[2] for a in DEMO_ACCOUNTS}
        self.transactions: list[dict] = []
        for tag, bank, number, holder, category in DEMO_ACCOUNTS:
            self._add_account(bank, number, holder, category, tag)
        self.pools = {
            "SHOP": [self._new_account("SHOP", n) for n in SHOP_NAMES],
            "SUPPLIER": [self._new_account("SUPPLIER", n) for n in SUPPLIER_NAMES],
            "LANDLORD": [self._new_account("LANDLORD", n) for n in LANDLORD_NAMES],
            "INDIVIDUAL": [self._new_account("INDIVIDUAL", n) for n in INDIVIDUAL_NAMES],
        }

    def _add_account(self, bank, number, holder, category, tag=None) -> str:
        key = f"B:{bank}:{number}"
        self.directory.append(
            {"recipientKey": key, "bankCode": bank, "accountNumber": number, "holderName": holder, "category": category, "scenarioTag": tag}
        )
        return key

    def _new_account(self, category: str, holder: str) -> str:
        while True:
            number = "9999" + "".join(self.rng.choice("0123456789") for _ in range(8))
            if number not in self.used_numbers:
                self.used_numbers.add(number)
                break
        return self._add_account(self.rng.choice(BANKS), number, holder, category)

    # ---------- transactions ----------

    def offset(self, days_ago: float) -> int:
        # Whole days back from load time plus up to 2 hours, so history keeps the load time of day.
        # Round to a whole day first: a fractional day would land at a random hour, including the
        # night, and the unusual-hour signal (P-10) could then never fire for that persona.
        whole_days = min(max(round(days_ago), 2), WINDOW_DAYS - 1)
        return whole_days * DAY + self.rng.randint(0, 2 * 3600)

    def add(self, tx_type, sender, recipient_key, amount, note, days_ago) -> None:
        self.transactions.append(
            {"type": tx_type, "sender": sender, "recipientKey": recipient_key, "amount": int(amount), "note": note, "offsetSeconds": self.offset(days_ago)}
        )

    def monthly(self, tx_type, sender, key, amount, note, phase_day) -> None:
        """Once a month, Data Model 8.2 "ngày X hằng tháng", within +-2 days."""
        for m in range(MONTHS):
            self.add(tx_type, sender, key, amount, note, WINDOW_DAYS - (phase_day + 30 * m) + self.rng.uniform(-2, 2))

    def spread(self, tx_type, sender, keys, low, high, count, note=None) -> None:
        """`count` rows spread over 6 months, amounts uniform in [low, high] rounded to 1,000."""
        for i in range(count):
            days_ago = WINDOW_DAYS - (i + self.rng.random()) * WINDOW_DAYS / count
            amount = round(self.rng.uniform(low, high) / 1000) * 1000
            self.add(tx_type, sender, keys[i % len(keys)] if keys else None, amount, note, days_ago)

    def banksim_line(self, persona: str, rows: list[tuple[int, str, float]]) -> dict:
        category, target, anchor = BANKSIM_LINES[persona]
        rows = [r for r in rows if r[2] > 0]  # amount 0 rows are dropped
        source_median = statistics.median(r[2] for r in rows)
        picked = subsample(rows, target)
        ranks = [m for m, _ in Counter(r[1] for r in picked).most_common()]
        pool = self.pools[category]
        # Shops are shared between personas (different start); TU uses suppliers 0-9 only.
        start = {"LAN": 0, "KHANG": 3, "HOA": 6, "BAO": 9, "AN": 1, "TU": 0}[persona]
        size = TU_IMPORT_SUPPLIERS if category == "SUPPLIER" else len(pool)
        accounts = {m: pool[(start + i) % size] for i, m in enumerate(ranks)}
        for step, merchant, amount in picked:
            vnd = max(1000, round(amount / source_median * anchor / 1000) * 1000)
            self.add("TRANSFER", persona, accounts[merchant], vnd, None, WINDOW_DAYS - step)
        first_step = {}
        for step, merchant, _ in picked:
            first_step.setdefault(merchant, step)
        return {
            "sourceCustomer": SOURCE_CUSTOMERS[persona],
            "line": category,
            "sourceRows": len(rows),
            "keptRows": len(picked),
            "sourceMedian": source_median,
            "anchorMedianVnd": anchor,
            "accounts": len(ranks),
            "newAfterDay30": sum(s >= NEW_SUPPLIER_AFTER_DAY for s in first_step.values()),
        }


def build() -> dict:
    _validate_raw()
    customers = load_customers(set(SOURCE_CUSTOMERS.values()))
    b = Builder()
    sup = b.pools["SUPPLIER"]
    land = b.pools["LANDLORD"]
    friends = b.pools["INDIVIDUAL"]
    power, water = "B:VTB:999907000111", "B:VTB:999907000222"
    tu_shipping = sup[TU_IMPORT_SUPPLIERS:TU_IMPORT_SUPPLIERS + 2]
    thu_suppliers = sup[TU_IMPORT_SUPPLIERS + 2:TU_IMPORT_SUPPLIERS + 4]

    calibration = {p: b.banksim_line(p, customers[c]) for p, c in SOURCE_CUSTOMERS.items()}

    # LAN
    b.monthly("INCOME", None, WALLET["LAN"], 6_500_000, "Luong huu", 5)
    b.monthly("TRANSFER", "LAN", WALLET["KHANG"], 3_000_000, "Gui con", 10)
    b.monthly("TRANSFER", "LAN", power, 600_000, "Tien dien", 15)
    b.monthly("TRANSFER", "LAN", water, 200_000, "Tien nuoc", 16)
    b.add("TRANSFER", "LAN", WALLET["HOA"], 1_000_000, "Mung chau", 120)
    b.add("TRANSFER", "LAN", WALLET["HOA"], 1_000_000, "Mung chau", 40)
    # KHANG
    b.monthly("INCOME", None, WALLET["KHANG"], 25_000_000, "Luong", 1)
    b.monthly("TRANSFER", "KHANG", land[0], 7_000_000, "Tien nha", 3)
    b.spread("TRANSFER", "KHANG", friends[0:3], 200_000, 2_000_000, 15)
    # HOA
    b.monthly("INCOME", None, WALLET["HOA"], 18_000_000, "Luong", 5)
    b.monthly("TRANSFER", "HOA", power, 900_000, "Tien dien", 15)
    b.add("TRANSFER", "HOA", WALLET["LAN"], 2_000_000, "Gui me", 150)
    b.add("TRANSFER", "HOA", WALLET["LAN"], 2_000_000, "Gui me", 60)
    # BAO (money from THU is THU's transfer below)
    b.monthly("TRANSFER", "BAO", land[1], 2_500_000, "Tien tro", 3)
    b.spread("TRANSFER", "BAO", friends[3:6], 50_000, 300_000, 9)
    # THU
    b.spread("INCOME", None, [WALLET["THU"]], 3_000_000, 6_000_000, 24, "Doanh thu")
    b.monthly("TRANSFER", "THU", WALLET["BAO"], 4_000_000, "Gui con", 1)
    b.spread("TRANSFER", "THU", thu_suppliers, 2_000_000, 5_000_000, 21, "Nhap hang")
    # AN
    b.monthly("INCOME", None, WALLET["AN"], 7_000_000, "Luong lam them", 10)
    b.monthly("TRANSFER", "AN", land[2], 3_000_000, "Tien phong", 3)
    # TU (stock purchases come from BankSim above)
    b.spread("INCOME", None, [WALLET["TU"]], 200_000, 3_000_000, 120, "Khach thanh toan")
    b.spread("TRANSFER", "TU", tu_shipping, 500_000, 1_500_000, 24, "Phi van chuyen")

    # Opening balance: one INCOME at 180 days so no balance goes negative and each ends >= 200M.
    events = sorted(b.transactions, key=lambda t: -t["offsetSeconds"])
    balance = {code: 0 for code in WALLET}
    lowest = {code: 0 for code in WALLET}
    wallet_owner = {v: k for k, v in WALLET.items()}
    for t in events:
        if t["sender"]:
            balance[t["sender"]] -= t["amount"]
            lowest[t["sender"]] = min(lowest[t["sender"]], balance[t["sender"]])
        owner = wallet_owner.get(t["recipientKey"])
        if owner:
            balance[owner] += t["amount"]
    for code in WALLET:
        need = max(-lowest[code], MIN_FINAL_BALANCE - balance[code], 0)
        opening = -(-need // 1_000_000) * 1_000_000
        b.transactions.append(
            {"type": "INCOME", "sender": None, "recipientKey": WALLET[code], "amount": opening, "note": "So du dau ky", "offsetSeconds": OPENING_OFFSET}
        )
    b.transactions.sort(key=lambda t: (-t["offsetSeconds"], t["type"] != "INCOME"))

    # Thresholds with the engine's own function (DEC-32), from each persona's outgoing transfers.
    load_time = datetime(2026, 12, 1, tzinfo=timezone.utc)  # only relative times matter
    personas = []
    for code, name, age, phone, account_days, safe_mode in PERSONAS:
        history = [
            HistoryItem(recipient_key=t["recipientKey"], amount=t["amount"], completed_at=load_time - timedelta(seconds=t["offsetSeconds"]))
            for t in b.transactions
            if t["type"] == "TRANSFER" and t["sender"] == code
        ]
        result = suggest_from(history, age, None)
        personas.append(
            {
                "code": code,
                "fullName": name,
                "phone": phone,
                "ageYears": age,
                "accountAgeDays": account_days,
                "protection": {
                    "safeMode": safe_mode,
                    "waitMinutes": 60,
                    "thresholdUnusual": result.threshold_unusual,
                    "thresholdGuardian": result.threshold_guardian,
                    "thresholdSource": result.source.value,
                    "usualAmountAnswer": None,
                    "initialSetupDone": safe_mode == "ON",
                },
                "thresholdBasis": {"basedOnTransactions": result.based_on_transactions, "personalWeight": result.personal_weight},
            }
        )

    memories = [
        {"persona": "LAN", "recipientKey": WALLET["KHANG"], "purpose": "FAMILY", "relation": "FAMILY", "isRecurring": True, "scenarioType": "NONE"},
        *[
            {"persona": "THU", "recipientKey": k, "purpose": "GOODS", "relation": "SUPPLIER", "isRecurring": True, "scenarioType": "NONE"}
            for k in thu_suppliers
        ],
        {"persona": "AN", "recipientKey": land[2], "purpose": "DEPOSIT_SERVICE", "relation": "LANDLORD", "isRecurring": True, "scenarioType": "NONE"},
        {"persona": "BAO", "recipientKey": land[1], "purpose": "DEPOSIT_SERVICE", "relation": "LANDLORD", "isRecurring": True, "scenarioType": "NONE"},
    ]

    body = {
        "personas": personas,
        "guardianLinks": [{"protected": p, "guardian": g, "relationLabel": label} for p, g, label in GUARDIAN_LINKS],
        "bankDirectory": b.directory,
        "transactions": b.transactions,
        "contextMemories": memories,
    }
    check(body)
    content_hash = hashlib.sha256(json.dumps(body, ensure_ascii=False, sort_keys=True).encode("utf-8")).hexdigest()
    meta = {
        "schemaVersion": 1,
        "generatedBy": "data/scripts/build_seed.py",
        "randomSeed": RANDOM_SEED,
        "engineVersion": ENGINE_VERSION,
        "source": {"dataset": "ealaxi/banksim1", "sha256": RAW_SHA256, "license": "CC BY-NC-SA 4.0"},
        "calibration": calibration,
        "contentSha256": content_hash,
    }
    return {"meta": meta, **body}


def check(body: dict) -> None:
    keys = {a["recipientKey"] for a in body["bankDirectory"]} | set(WALLET.values())
    demo = {a["recipientKey"] for a in body["bankDirectory"] if a["scenarioTag"]} - {
        "B:VTB:999907000111", "B:VTB:999907000222",  # utilities are used on purpose
    }
    for t in body["transactions"]:
        assert t["recipientKey"] in keys, t
        assert t["amount"] > 0 and 0 < t["offsetSeconds"] <= OPENING_OFFSET, t
        assert t["recipientKey"] not in demo, f"demo account in history: {t}"
    assert 30 <= len(body["bankDirectory"]) <= 50, len(body["bankDirectory"])  # BR-30


def main() -> int:
    seed = build()
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(json.dumps(seed, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
    print(f"wrote {OUT} ({len(seed['transactions'])} transactions, {len(seed['bankDirectory'])} accounts)")
    for p in seed["personas"]:
        prot = p["protection"]
        print(f"{p['code']:6} U={prot['thresholdUnusual']:>11,} G={prot['thresholdGuardian']:>11,} n={p['thresholdBasis']['basedOnTransactions']}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
