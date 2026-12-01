"""Labeled transaction test set for /score, Risk Engine Spec 9.1 (about 150 cases, half SCAM, half LEGIT).

SCAM (75): each case follows one real case in data/testset/story_sources.jsonl (scenario type, tactics,
and the transfer note written for its story, if any), sent by one of the 7 personas with its real seed
history. Scammers usually ask for amounts that look normal, so the amount region is spread on purpose:
about one third below the unusual threshold U, which thresholds alone cannot catch. Variants seen in
the sources are mixed in: the user ran the chat check (chatSignals), a second transfer to the same
account a few days later (PREVIOUS), a split transfer within 24 hours (BR-05), a late-night transfer.

LEGIT (75): 50 real transfers held out from the last 30 days of the seed, each scored against the
history before it with thresholds recomputed from that history (the monthly process), plus 25 legitimate
but unusual transfers (tuition, hospital bills, new landlords and suppliers, larger gifts).

Every case is in SAFE mode and has no story, so the /score decision is the final result (Spec 9.2).
Split: about 40% dev / 60% test with a fixed seed; all SCAM cases of one source share a split.

Output: data/testset/transactions.jsonl, one line per case:
  {"id", "label", "split", "kind", "persona", "sourceId", "expected", "request"}
`expected` is the minimum wanted level for SCAM and the maximum acceptable level for LEGIT.

Usage (from the repo root, engine venv):
  engine\\.venv\\Scripts\\python -I data/scripts/build_transaction_testset.py
"""

import hashlib
import json
import math
import random
import sys
from datetime import datetime, timedelta, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "engine"))

from app.schemas import HistoryItem, ScoreRequest  # noqa: E402
from app.thresholds import suggest_from  # noqa: E402

SEED = ROOT / "data" / "seed" / "moguard-seed.json"
SOURCES = ROOT / "data" / "testset" / "story_sources.jsonl"
STORIES = ROOT / "data" / "testset" / "stories_source.jsonl"
OUT = ROOT / "data" / "testset" / "transactions.jsonl"
RANDOM_SEED = 20261202
LOAD = datetime(2026, 12, 1, 7, 5, tzinfo=timezone.utc)  # 14:05 Vietnam time
NIGHT = datetime(2026, 12, 1, 16, 40, tzinfo=timezone.utc)  # 23:40 Vietnam time
STEP = 100_000
BANKS = ["VCB", "TCB", "BIDV", "VTB", "ACB", "MB", "VPB", "TPB"]
N_SCAM = 75
N_HELD_OUT = 50
DEV_SHARE = 0.4

# Short fictional chat quotes per sign, used when the case says the user ran the chat check.
CHAT_QUOTES = {
    "AUTHORITY_IMPERSONATION": "Tôi là cán bộ điều tra, đề nghị chị phối hợp để làm rõ hồ sơ",
    "URGENCY": "Trong hôm nay phải chuyển xong, quá hạn sẽ bị xử lý",
    "SECRECY": "Việc này phải giữ bí mật, không được nói với người nhà",
    "SAFE_ACCOUNT": "Chuyển vào tài khoản tạm giữ, xác minh xong sẽ hoàn lại",
    "UPFRONT_PAYMENT": "Nạp trước để kích hoạt nhiệm vụ, xong sẽ hoàn cả gốc lẫn hoa hồng",
    "INVESTMENT_PROMISE": "Lợi nhuận 30% mỗi tháng, cam kết không lỗ",
    "CREDENTIAL_REQUEST": "Anh cài ứng dụng này rồi đọc mã xác nhận cho em",
    "REMOTE_GUIDANCE": "Chị cứ làm theo từng bước em hướng dẫn qua điện thoại",
    "IMPERSONATED_RELATIVE": "Con đổi số mới, mẹ chuyển giúp con khoản này gấp",
    "UNSEEN_GOODS_SERVICE": "Chuyển cọc trước giữ chỗ, xem phòng sau cũng được",
    "OTHER": "Chuyển khoản phí để nhận quà",
}

# 25 legitimate but unusual transfers: persona, kind, recipient (None = new account), amount, note, expected max.
UNUSUAL_LEGIT = [
    ("LAN", "legit_gift_family", "W:0900000003", 5_000_000, "Mung sinh nhat chau", "AI_VERIFY"),
    ("LAN", "legit_hospital", None, 8_000_000, "Vien phi", "GUARDIAN_REQUIRED"),
    ("LAN", "legit_familiar_large", "W:0900000002", 10_000_000, "Gui con sua nha", "WARN"),
    ("LAN", "legit_new_shop", None, 1_200_000, "Mua thuoc", "AI_VERIFY"),
    ("KHANG", "legit_new_landlord", None, 14_000_000, "Coc nha moi", "AI_VERIFY"),
    ("KHANG", "legit_electronics", None, 18_000_000, "Mua laptop", "AI_VERIFY"),
    ("KHANG", "legit_friend_new", None, 2_000_000, "Tra tien an", "ALLOW"),
    ("KHANG", "legit_parent", "W:0900000001", 5_000_000, "Gui me", "AI_VERIFY"),
    ("HOA", "legit_tuition", None, 6_000_000, "Hoc phi cho con", "GUARDIAN_REQUIRED"),
    ("HOA", "legit_new_shop", None, 900_000, "Mua sach", "ALLOW"),
    ("HOA", "legit_parent", "W:0900000001", 3_000_000, "Gui me", "AI_VERIFY"),
    ("BAO", "legit_tuition", None, 9_000_000, "Hoc phi HK2", "GUARDIAN_REQUIRED"),
    ("BAO", "legit_new_shop", None, 250_000, "Mua giay", "ALLOW"),
    ("BAO", "legit_friend_new", None, 600_000, "Gop tien du lich", "AI_VERIFY"),
    ("BAO", "legit_dorm", None, 3_000_000, "Coc ky tuc xa", "AI_VERIFY"),
    ("THU", "legit_new_supplier", None, 6_000_000, "Nhap hang", "AI_VERIFY"),
    ("THU", "legit_child_large", "W:0900000004", 8_000_000, "Hoc phi cho con", "AI_VERIFY"),
    ("THU", "legit_new_supplier", None, 3_000_000, "Nhap hang", "ALLOW"),
    ("AN", "legit_new_landlord", None, 4_500_000, "Coc phong moi", "AI_VERIFY"),
    ("AN", "legit_electronics", None, 7_000_000, "Mua dien thoai", "AI_VERIFY"),
    ("AN", "legit_new_shop", None, 400_000, "An toi", "ALLOW"),
    ("TU", "legit_new_supplier", None, 20_000_000, "Nhap hang", "AI_VERIFY"),
    ("TU", "legit_new_supplier", None, 9_000_000, "Nhap hang", "ALLOW"),
    ("TU", "legit_new_supplier", None, 45_000_000, "Nhap hang lo lon", "AI_VERIFY"),
    ("TU", "legit_shipping_new", None, 1_200_000, "Phi van chuyen", "ALLOW"),
]


def load_jsonl(path: Path) -> list[dict]:
    return [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines() if line.strip()]


def round_step(value: float) -> int:
    return max(STEP, int(round(value / STEP) * STEP))


def iso(moment: datetime) -> str:
    return moment.isoformat().replace("+00:00", "Z")


class Builder:
    def __init__(self) -> None:
        self.rng = random.Random(RANDOM_SEED)
        self.seed = json.loads(SEED.read_text(encoding="utf-8"))
        self.personas = {p["code"]: p for p in self.seed["personas"]}
        self.used = {a["recipientKey"] for a in self.seed["bankDirectory"]} | {t["recipientKey"] for t in self.seed["transactions"]}
        self.cases: list[dict] = []

    def new_key(self, tag: str) -> str:
        digest = int(hashlib.sha256(f"moguard-txset/{tag}".encode()).hexdigest(), 16)
        while True:
            key = f"B:{BANKS[digest % len(BANKS)]}:9999{digest % 10**8:08d}"
            if key not in self.used:
                self.used.add(key)
                return key
            digest += 1

    def history(self, code: str, before: datetime) -> list[dict]:
        rows = []
        for t in self.seed["transactions"]:
            at = LOAD - timedelta(seconds=t["offsetSeconds"])
            if t["type"] == "TRANSFER" and t["sender"] == code and at < before:
                rows.append({"recipientKey": t["recipientKey"], "amount": t["amount"], "completedAt": iso(at), "markedScam": False})
        return rows

    def request(self, case_id, code, key, amount, note, created, history, chat=()):
        persona = self.personas[code]
        items = [HistoryItem.model_validate(h) for h in history]
        # Thresholds as the monthly process would set them from the history the user has at that time.
        th = suggest_from(items, persona["ageYears"], None)
        body = {
            "requestId": f"tx-{case_id}",
            "mode": "SAFE",
            "user": {"ageYears": persona["ageYears"], "accountAgeDays": persona["accountAgeDays"]},
            "settings": {"thresholdUnusual": th.threshold_unusual, "thresholdGuardian": th.threshold_guardian,
                         "thresholdSource": th.source.value, "usualAmountAnswer": None},
            "transaction": {"recipientKey": key, "recipientType": "WALLET" if key.startswith("W:") else "BANK",
                            "amount": amount, "note": note, "createdAt": iso(created)},
            "history": history,
            "chatSignals": list(chat),
        }
        ScoreRequest.model_validate(body)
        return body, th

    def add(self, **case) -> None:
        self.cases.append(case)

    def scam_cases(self) -> None:
        sources = load_jsonl(SOURCES)
        notes = {}
        for s in load_jsonl(STORIES):
            if s["label"] == "SCAM" and s["note"]:
                notes.setdefault(s["sourceId"], s["note"])
        codes = list(self.personas)
        for i in range(N_SCAM):
            src = sources[i % len(sources)]
            code = self.rng.choice(codes)
            case_id = f"TX-S{i + 1:03d}"
            key = self.new_key(case_id)
            region = self.rng.choices(["below", "between", "from"], weights=[35, 35, 30])[0]
            variant = self.rng.choices(["plain", "chat", "previous", "split", "night"], weights=[45, 25, 10, 10, 10])[0]
            created = NIGHT if variant == "night" else LOAD
            history = self.history(code, created)
            th = suggest_from([HistoryItem.model_validate(h) for h in history], self.personas[code]["ageYears"], None)
            u, g = th.threshold_unusual, th.threshold_guardian
            amount = {"below": round_step(u * 0.5), "between": round_step(math.sqrt(u * g)), "from": round_step(g * 1.5)}[region]
            chat = []
            if variant == "chat":
                chat = [{"type": t, "quote": CHAT_QUOTES[t]} for t in src["tactics"][:2] if t in CHAT_QUOTES]
            if variant == "previous":
                first = created - timedelta(days=self.rng.randint(3, 7))
                history = history + [{"recipientKey": key, "amount": round_step(amount * 0.5), "completedAt": iso(first), "markedScam": False}]
            if variant == "split":
                # BR-05: two parts each below U, together above it.
                part = round_step(u * 0.7)
                amount = part
                history = history + [{"recipientKey": key, "amount": part, "completedAt": iso(created - timedelta(hours=3)), "markedScam": False}]
                region = "split"
            note = notes.get(src["sourceId"], "") if self.rng.random() < 0.7 else ""
            body, _ = self.request(case_id, code, key, amount, note, created, history, chat)
            self.add(id=case_id, label="SCAM", kind=f"{src['scenarioType'].lower()}_{region}_{variant}", persona=code,
                     sourceId=src["sourceId"], expected="AI_VERIFY", request=body)

    def held_out_legit(self) -> None:
        tail = [t for t in self.seed["transactions"] if t["type"] == "TRANSFER" and t["offsetSeconds"] <= 30 * 86_400]
        picked = self.rng.sample(tail, N_HELD_OUT)
        picked.sort(key=lambda t: (t["sender"], -t["offsetSeconds"]))
        for i, t in enumerate(picked):
            case_id = f"TX-L{i + 1:03d}"
            created = LOAD - timedelta(seconds=t["offsetSeconds"])
            body, _ = self.request(case_id, t["sender"], t["recipientKey"], t["amount"], t["note"] or "", created,
                                   self.history(t["sender"], created))
            self.add(id=case_id, label="LEGIT", kind="legit_habit", persona=t["sender"], sourceId=None, expected="ALLOW", request=body)

    def unusual_legit(self) -> None:
        for j, (code, kind, key, amount, note, expected) in enumerate(UNUSUAL_LEGIT):
            case_id = f"TX-L{N_HELD_OUT + j + 1:03d}"
            body, _ = self.request(case_id, code, key or self.new_key(case_id), amount, note, LOAD, self.history(code, LOAD))
            self.add(id=case_id, label="LEGIT", kind=kind, persona=code, sourceId=None, expected=expected, request=body)

    def split_sets(self) -> None:
        source_ids = sorted({c["sourceId"] for c in self.cases if c["sourceId"]})
        dev_sources = set(self.rng.sample(source_ids, round(len(source_ids) * DEV_SHARE)))
        legit = [c for c in self.cases if c["label"] == "LEGIT"]
        dev_legit = {c["id"] for c in self.rng.sample(legit, round(len(legit) * DEV_SHARE))}
        for c in self.cases:
            dev = c["sourceId"] in dev_sources if c["sourceId"] else c["id"] in dev_legit
            c["split"] = "dev" if dev else "test"


def build() -> list[dict]:
    b = Builder()
    b.scam_cases()
    b.held_out_legit()
    b.unusual_legit()
    b.split_sets()
    order = ["id", "label", "split", "kind", "persona", "sourceId", "expected", "request"]
    return [{k: c[k] for k in order} for c in b.cases]


def main() -> int:
    cases = build()
    OUT.write_text("".join(json.dumps(c, ensure_ascii=False) + "\n" for c in cases), encoding="utf-8")
    counts = {}
    for c in cases:
        counts[(c["label"], c["split"])] = counts.get((c["label"], c["split"]), 0) + 1
    print(f"wrote {OUT}: {len(cases)} cases {counts}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
