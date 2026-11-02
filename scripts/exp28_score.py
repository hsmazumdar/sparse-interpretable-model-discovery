# -*- coding: utf-8 -*-
"""Score add-sine-unit reruns (Exp28). Same gates as exp27_score.py, with the Exp22 readout rule:
the readout library is poly-3 + sin(x1) when the export contains 'sin(' (as exp22_score.py does for SR
methods), otherwise poly-3. So a spurious exported sine that matters becomes a false-positive term.
Also counts spurious sine: export names sin(...) on a task whose true law has no sin.
Usage: python exp28_score.py <results dir> [bank label]"""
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

CUR = {"eq": ""}
_rf, _ss, _ef = sc.readout_fit, sc.support_score, sc.equation_from_coef
def _names(names):
    return sc.READOUT if "sin(" in CUR["eq"] else names
sc.readout_fit = lambda X, y, names=sc.READOUT: _rf(X, y, _names(names))
sc.support_score = lambda coef, names, truth: _ss(coef, _names(names), truth)
sc.equation_from_coef = lambda names, coef: _ef(_names(names), coef)

root = Path(sys.argv[1]) / "product"
bank = sys.argv[2] if len(sys.argv) > 2 else "product_clip0.1_sin2"
rows = []
for law in ["diag", "cross", "mixed", "L1", "L2", "L3", "L4"]:
    for nd in sorted((root / law).glob("noise_*")):
        noise = float(nd.name[6:].replace("p", "."))
        for sd in sorted(nd.glob("seed_*")):
            ep = sd / "exported_equation.txt"
            CUR["eq"] = ep.read_text(errors="replace") if ep.exists() else ""
            r = e25.score_law_seed(bank, law, noise, int(sd.name[5:]), sd)
            r["explicit_sin"] = int("sin(" in CUR["eq"])
            r["spurious_sin"] = int(r["explicit_sin"] and "sin(x1)" not in sc.law_truth(law))
            rows.append(r)
with open(Path(sys.argv[1]) / "seed_logs.csv", "w", newline="") as f:
    w = csv.DictWriter(f, list(rows[0].keys())); w.writeheader(); w.writerows(rows)
agg = defaultdict(lambda: [0] * 6)
for r in rows:
    a = agg[(r["law"], r["noise"])]
    for i, k in enumerate(["term_recovery", "diverged", "explicit_product", "explicit_sin", "spurious_sin"]):
        a[i] += r[k]
    a[5] += 1
print("law,noise,recovered,n,diverged,explicit_product,explicit_sin,spurious_sin")
for k, a in agg.items():
    print(f"{k[0]},{k[1]},{a[0]},{a[5]},{a[1]},{a[2]},{a[3]},{a[4]}")
