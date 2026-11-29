# -*- coding: utf-8 -*-
"""Score fix-cross-terms reruns (product bank + step clip 0.1) with the Exp25/Exp22 gates.
Usage: python exp27_score.py <Exp27_Fix dir>"""
import csv, sys
from collections import defaultdict
from pathlib import Path
import sr_common as sc
import exp25_score as e25

FORM12 = {"diag": "y=0.2+1.3x1^2+0.8x2^2", "cross": "y=0.5+2x1x2", "mixed": "y=0.1+x1^2+0.7x2^2+1.5x1x2"}
_lt, _ct = sc.law_truth, sc.clean_target
sc.law_truth = lambda l: dict(sc.EXP12_TRUTH[l]) if l in sc.EXP12_TRUTH else _lt(l)
sc.clean_target = lambda l, a, b: sc.clean_target_exp12(l, a, b) if l in sc.EXP12_TRUTH else _ct(l, a, b)
sc.LAWS.update(FORM12)

root = Path(sys.argv[1]) / "product"
rows = []
for law in ["diag", "cross", "mixed", "L1", "L2", "L3", "L4"]:
    for nd in sorted((root / law).glob("noise_*")):
        noise = float(nd.name[6:].replace("p", "."))
        for sd in sorted(nd.glob("seed_*")):
            rows.append(e25.score_law_seed("product_clip0.1", law, noise, int(sd.name[5:]), sd))
keys = list(rows[0].keys())
with open(Path(sys.argv[1]) / "seed_logs.csv", "w", newline="") as f:
    w = csv.DictWriter(f, keys); w.writeheader(); w.writerows(rows)
agg = defaultdict(lambda: [0, 0, 0, 0])
for r in rows:
    a = agg[(r["law"], r["noise"])]; a[0] += r["term_recovery"]; a[1] += 1; a[2] += r["diverged"]; a[3] += r["explicit_product"]
print("law,noise,recovered,n,diverged,explicit_product")
for k, a in agg.items():
    print(f"{k[0]},{k[1]},{a[0]},{a[1]},{a[2]},{a[3]}")
