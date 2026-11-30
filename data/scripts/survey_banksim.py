"""BankSim survey: facts read from the real file, nothing assumed (DEC-34).

Usage (from the repo root):
  python -I data/scripts/survey_banksim.py data/raw/bs140513_032310.csv data/raw/banksim_customers.json

Prints dataset-level facts as JSON and writes per-customer metrics (non-fraud customers only) to
the second path. Both stay out of git: data/raw/ is ignored because BankSim may not be redistributed
as-is (CC BY-NC-SA 4.0, see data/README.md).
"""
import csv
import json
import statistics as st
import sys
from collections import Counter, defaultdict

path = sys.argv[1]
with open(path, encoding="utf-8", newline="") as f:
    reader = csv.reader(f, quotechar="'")
    header = next(reader)
    rows = list(reader)

out = {"columns": header, "rows": len(rows)}
idx = {c: i for i, c in enumerate(header)}
sample = rows[:3]
out["sample"] = sample

steps = [int(r[idx["step"]]) for r in rows]
amounts = [float(r[idx["amount"]]) for r in rows]
out["step_min_max"] = [min(steps), max(steps)]
out["distinct_steps"] = len(set(steps))
q = lambda a, p: sorted(a)[int(p * (len(a) - 1))]
out["amount"] = {
    "min": min(amounts), "p10": q(amounts, .1), "p50": q(amounts, .5), "p90": q(amounts, .9),
    "p95": q(amounts, .95), "p99": q(amounts, .99), "max": max(amounts),
    "zero": sum(a == 0 for a in amounts), "decimals_max": max(len(str(a).split(".")[1]) if "." in str(a) else 0 for a in amounts[:50000]),
}
out["fraud_rows"] = sum(r[idx["fraud"]] == "1" for r in rows)
out["zip_values"] = {"zipcodeOri": sorted(Counter(r[idx["zipcodeOri"]] for r in rows).items()),
                     "zipMerchant": sorted(Counter(r[idx["zipMerchant"]] for r in rows).items())}
out["gender_rows"] = sorted(Counter(r[idx["gender"]] for r in rows).items())
out["category_rows"] = Counter(r[idx["category"]] for r in rows).most_common()
out["merchants"] = len({r[idx["merchant"]] for r in rows})

# Per customer
cust = defaultdict(list)
for r in rows:
    cust[r[idx["customer"]]].append(r)
out["customers"] = len(cust)
age_per_customer = Counter()
multi_age = 0
for c, rs in cust.items():
    ages = {r[idx["age"]] for r in rs}
    if len(ages) > 1:
        multi_age += 1
    age_per_customer[sorted(ages)[0]] += 1
out["age_customers"] = sorted(age_per_customer.items())
out["customers_with_more_than_one_age"] = multi_age
out["customers_with_fraud"] = sum(any(r[idx["fraud"]] == "1" for r in rs) for rs in cust.values())

# Per-customer metrics, legit-only customers
metrics = []
for c, rs in cust.items():
    if any(r[idx["fraud"]] == "1" for r in rs):
        continue
    rs.sort(key=lambda r: int(r[idx["step"]]))
    s = [int(r[idx["step"]]) for r in rs]
    a = [float(r[idx["amount"]]) for r in rs]
    merch = [r[idx["merchant"]] for r in rs]
    first_seen = {}
    for st_, m in zip(s, merch):
        first_seen.setdefault(m, st_)
    cats = Counter(r[idx["category"]] for r in rs)
    gaps = [b - a_ for a_, b in zip(s, s[1:])]
    med = st.median(a)
    metrics.append({
        "customer": c, "age": rs[0][idx["age"]], "gender": rs[0][idx["gender"]], "n": len(rs),
        "active_days": len(set(s)), "first_step": s[0], "last_step": s[-1],
        "merchants": len(first_seen), "new_merchants_after_day30": sum(v >= 30 for v in first_seen.values()),
        "top_merchant_share": round(Counter(merch).most_common(1)[0][1] / len(rs), 2),
        "repeat_share": round(1 - len(first_seen) / len(rs), 3),
        "median": round(med, 2), "p90_over_median": round(q(a, .9) / med, 2) if med else None,
        "max_over_median": round(max(a) / med, 1) if med else None,
        "gap_mean": round(st.mean(gaps), 2) if gaps else None, "gap_sd": round(st.pstdev(gaps), 2) if gaps else None,
        "non_transport_share": round(1 - cats.get("es_transportation", 0) / len(rs), 2),
        "categories": dict(cats.most_common(4)),
    })
ns = [m["n"] for m in metrics]
out["legit_customers"] = len(metrics)
out["txn_per_customer"] = {"min": min(ns), "p10": q(ns, .1), "p50": q(ns, .5), "p90": q(ns, .9), "max": max(ns)}
out["merchants_per_customer"] = {k: q([m["merchants"] for m in metrics], p) for k, p in (("p10", .1), ("p50", .5), ("p90", .9))}
out["median_amount_per_customer"] = {k: q([m["median"] for m in metrics], p) for k, p in (("p10", .1), ("p50", .5), ("p90", .9))}
out["non_transport_share"] = {k: q([m["non_transport_share"] for m in metrics], p) for k, p in (("p10", .1), ("p50", .5), ("p90", .9))}
json.dump(out, sys.stdout, ensure_ascii=False, indent=1, default=str)
with open(sys.argv[2], "w", encoding="utf-8") as f:
    json.dump(metrics, f)
