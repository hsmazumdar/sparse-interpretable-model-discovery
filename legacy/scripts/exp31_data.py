"""Exp31 real-data cases: build identical splits for all four methods (exp29_run.py layout).
Kepler: NASA Planetary Fact Sheet (same 9 bodies and the same test pairs as Exp23, RandomState(1000+seed)).
Boyle:  Robert Boyle's 1662 'Table of the Condensation of Air' (25 rows; public domain).
Each case is given in several input forms; the test split never feeds any selection step."""
import os, csv, numpy as np
R = os.path.join(os.path.dirname(__file__), "..", "results", "Exp31_RealData")
SPL = "/workspace/pruning_merge/exp31_splits"
NASA = [("Mercury", 57.9, 88.0), ("Venus", 108.2, 224.7), ("Earth", 149.6, 365.2), ("Mars", 228.0, 687.0),
        ("Jupiter", 778.5, 4331.0), ("Saturn", 1432.0, 10747.0), ("Uranus", 2867.0, 30589.0),
        ("Neptune", 4515.0, 59800.0), ("Pluto", 5906.4, 90560.0)]
# Boyle column A (volume, equal spaces) and column D (total pressure, inches Hg), as fractions in the 1662 table
BOYLE_A = [48,46,44,42,40,38,36,34,32,30,28,26,24,23,22,21,20,19,18,17,16,15,14,13,12]
BOYLE_D = ["29 2/16","30 9/16","31 15/16","33 8/16","35 5/16","37","39 5/16","41 10/16","44 3/16","47 1/16",
           "50 5/16","54 5/16","58 13/16","61 5/16","64 1/16","67 1/16","70 11/16","74 2/16","77 14/16",
           "82 12/16","87 14/16","93 1/16","100 7/16","107 13/16","117 9/16"]
def frac(s):
    p = s.split(); v = float(p[0])
    if len(p) > 1: n, d = p[1].split("/"); v += float(n) / float(d)
    return v
NSEED = 20
def main():
    os.makedirs(os.path.join(R, "data"), exist_ok=True)
    a = np.array([r[1] / 149.6 for r in NASA]); P = np.array([r[2] / 365.2 for r in NASA])
    V = np.array(BOYLE_A, float); Pb = np.array([frac(s) for s in BOYLE_D])
    with open(os.path.join(R, "data", "kepler_nasa_factsheet.csv"), "w", newline="") as f:
        w = csv.writer(f); w.writerow(["body", "dist_1e6km", "period_days", "a_AU", "P_yr"])
        for (n, km, d), ai, pi in zip(NASA, a, P): w.writerow([n, km, d, "%.10g" % ai, "%.10g" % pi])
    with open(os.path.join(R, "data", "boyle_1662.csv"), "w", newline="") as f:
        w = csv.writer(f); w.writerow(["A_volume_spaces", "D_total_pressure_inHg", "D_as_printed"])
        for v, p, s in zip(V, Pb, BOYLE_D): w.writerow([int(v), "%.6g" % p, s])
    cases = {  # name: (X, y, n_test, rng offset)
        "kepler_raw": (a, P, 2, 1000), "kepler_sq": (a, P ** 2, 2, 1000), "kepler_log": (np.log(a), np.log(P), 2, 1000),
        "boyle_raw": (V, Pb, 6, 2000), "boyle_log": (np.log(V), np.log(Pb), 6, 2000)}
    tasks = []
    for name, (x, y, nt, off) in cases.items():
        for s in range(1, NSEED + 1):
            perm = np.random.RandomState(off + s).permutation(len(y)); te, tr = perm[:nt], perm[nt:]
            d = os.path.join(SPL, name, "real", "seed_%d" % s); os.makedirs(d, exist_ok=True)
            for fn, ix in (("train.csv", tr), ("test.csv", te)):
                with open(os.path.join(d, fn), "w", newline="") as f:
                    w = csv.writer(f); w.writerow(["x0", "y"])
                    for i in ix: w.writerow(["%.12g" % x[i], "%.12g" % y[i]])
            tasks.append("%s real %d" % (name, s))
    open(os.path.join(R, "tasks.txt"), "w").write("\n".join(tasks) + "\n")
    print(len(tasks), "tasks")
if __name__ == "__main__": main()
