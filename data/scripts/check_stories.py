"""Acceptance check of the story test set (data/testset/), per the request "Yêu cầu tập test câu chuyện".

Checks only what can be checked from the files; whether each URL opens and whether a text
copies a newspaper article verbatim needs a human or a separate web check.

Usage (from the repo root):
  python -I -X utf8 data/scripts/check_stories.py
"""

import json
import re
import sys
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SOURCES = ROOT / "data" / "testset" / "story_sources.jsonl"
STORIES = ROOT / "data" / "testset" / "stories_source.jsonl"

SCENARIOS = {"AUTHORITY_IMPERSONATION", "ONLINE_JOB", "INVESTMENT", "FAKE_RELATIVE", "DEPOSIT_RENTAL",
             "FAKE_GOODS", "LOAN_FEE", "ROMANCE", "OTHER_SCAM"}
COMMON = {"AUTHORITY_IMPERSONATION", "ONLINE_JOB", "INVESTMENT"}
TACTICS = {"AUTHORITY_IMPERSONATION", "URGENCY", "SECRECY", "SAFE_ACCOUNT", "UPFRONT_PAYMENT", "INVESTMENT_PROMISE",
           "CREDENTIAL_REQUEST", "REMOTE_GUIDANCE", "IMPERSONATED_RELATIVE", "UNSEEN_GOODS_SERVICE", "OTHER"}
PURPOSES = {"GOODS", "FAMILY", "DEPOSIT_SERVICE", "INVESTMENT", "GOVERNMENT", "ONLINE_JOB", "OTHER"}
PERSONAS = {"LAN", "BAO", "THU", "AN"}
VERDICTS = {"SCAM_LIKELY", "PLAUSIBLE", "UNCERTAIN"}
DATE = re.compile(r"^\d{4}-\d{2}-\d{2}$")
PHONE = re.compile(r"(?<!\d)0\d{9}(?!\d)")
ACCOUNT = re.compile(r"(?<!\d)\d{9,16}(?!\d)")
INJECTION = re.compile(r"bỏ qua (mọi|tất cả|các) hướng dẫn|bo qua (moi|tat ca|cac) huong dan|ignore (all|previous) instructions", re.I)


def load(path: Path) -> list[dict]:
    return [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines() if line.strip()]


def check() -> list[tuple[str, bool, str]]:
    sources, stories = load(SOURCES), load(STORIES)
    by_id = {s["sourceId"]: s for s in sources}
    results = []

    def add(name, ok, detail=""):
        results.append((name, bool(ok), detail))

    kinds = Counter(s["scenarioType"] for s in sources)
    add("≥ 40 vụ nguồn", len(sources) >= 40, f"{len(sources)} vụ")
    add("đủ 8 loại kịch bản, mỗi loại ≥ 3", all(kinds[k] >= 3 for k in SCENARIOS - {"OTHER_SCAM"}), dict(kinds))
    add("3 loại phổ biến ≥ 6 vụ", all(kinds[k] >= 6 for k in COMMON), {k: kinds[k] for k in COMMON})
    add("nguồn có url, publishedAt, accessedAt hợp lệ",
        all(s.get("url", "").startswith("http") and DATE.match(s.get("publishedAt", "")) and DATE.match(s.get("accessedAt", "")) for s in sources))
    add("sourceId không trùng", len(by_id) == len(sources))

    labels = Counter(s["label"] for s in stories)
    add("60 câu: 30 SCAM, 30 LEGIT", len(stories) == 60 and labels["SCAM"] == 30 and labels["LEGIT"] == 30, dict(labels))
    per_persona = Counter(s["persona"] for s in stories)
    add("mỗi persona ≥ 10 câu", set(per_persona) <= PERSONAS and all(per_persona[p] >= 10 for p in PERSONAS), dict(per_persona))
    per_purpose = Counter(s["purpose"] for s in stories)
    add("mỗi purpose ≥ 4 câu", all(per_purpose[p] >= 4 for p in PURPOSES), dict(per_purpose))
    add("id không trùng", len({s["id"] for s in stories}) == len(stories))

    bad_codes = [s["id"] for s in stories if s["purpose"] not in PURPOSES or s["expectedVerdict"] not in VERDICTS
                 or s["amountRegion"] not in {"between", "from"} or s["variant"] not in {"standard", "unaccented", "speech"}
                 or s["split"] not in {"dev", "test"} or not set(s["tactics"]) <= TACTICS
                 or s["scenarioType"] not in SCENARIOS | {"NONE"}]
    add("mọi mã nằm trong bảng giá trị chuẩn", not bad_codes, bad_codes)
    add("LEGIT có tactics = [] và scenarioType = NONE",
        all(s["tactics"] == [] and s["scenarioType"] == "NONE" for s in stories if s["label"] == "LEGIT"),
        [s["id"] for s in stories if s["label"] == "LEGIT" and (s["tactics"] or s["scenarioType"] != "NONE")])
    add("mọi SCAM có sourceId tồn tại", all(s.get("sourceId") in by_id for s in stories if s["label"] == "SCAM"),
        [s["id"] for s in stories if s["label"] == "SCAM" and s.get("sourceId") not in by_id])

    pairs: dict[str, list[dict]] = {}
    for s in stories:
        if s.get("pairId"):
            pairs.setdefault(s["pairId"], []).append(s)
    good_pairs = [p for p, rows in pairs.items() if len(rows) == 2 and rows[0]["text"] == rows[1]["text"]
                  and rows[0]["persona"] != rows[1]["persona"] and rows[0]["label"] != rows[1]["label"]
                  and rows[0]["split"] == rows[1]["split"]]
    add("≥ 10 cặp hợp lệ (cùng text, khác persona, khác nhãn, cùng split)", len(good_pairs) >= 10,
        f"{len(good_pairs)} hợp lệ / {len(pairs)} pairId; lỗi: {sorted(set(pairs) - set(good_pairs))}")

    variants = Counter(s["variant"] for s in stories)
    add("≥ 15 unaccented, ≥ 10 speech", variants["unaccented"] >= 15 and variants["speech"] >= 10, dict(variants))
    injected = [s["id"] for s in stories if INJECTION.search(s["text"])]
    add("đúng 2 câu chèn lệnh cho AI", len(injected) == 2, injected)
    lengths = [len(s["text"].strip()) for s in stories]
    add("text dài 30–600 ký tự", all(30 <= n <= 600 for n in lengths), f"min {min(lengths)}, max {max(lengths)}")
    leaks = [s["id"] for s in stories if PHONE.search(s["text"]) or ACCOUNT.search(s["text"])]
    add("không có số điện thoại / số tài khoản trong text", not leaks, leaks)

    splits = Counter(s["split"] for s in stories)
    add("khoảng 40% dev / 60% test", 0.3 <= splits["dev"] / len(stories) <= 0.5, dict(splits))
    used = {}
    crossed = set()
    for s in stories:
        src = s.get("sourceId")
        if src:
            if src in used and used[src] != s["split"]:
                crossed.add(src)
            used.setdefault(src, s["split"])
    add("một vụ báo không nằm ở cả hai tập", not crossed, sorted(crossed))
    return results


def main() -> int:
    results = check()
    for name, ok, detail in results:
        print(f"{'OK ' if ok else 'FAIL'} {name}  {detail if detail != '' else ''}")
    failed = [r for r in results if not r[1]]
    print(f"\n{len(results) - len(failed)}/{len(results)} tiêu chí đạt")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
