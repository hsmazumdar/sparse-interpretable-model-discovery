"""Exp29: pilot tables + full-run time estimate from scored.csv. Usage: exp29_tables.py SCORED_CSV PROBLEMS_CSV OUT_MD"""
import sys, pandas as pd, numpy as np
sc, pr, out = sys.argv[1], sys.argv[2], sys.argv[3]
d = pd.read_csv(sc); p = pd.read_csv(pr)
deg = dict(zip(p.dataset, p.poly_total_degree))
d["deg_le2"] = d.dataset.map(lambda s: int(pd.notna(deg.get(s)) and deg.get(s) <= 2))
d["r2c"] = d.r2_test.clip(lower=-1)
subsets = [("all pilot problems", d.index == d.index), ("Feynman (<=3 inputs)", d.group == "feynman"), ("Strogatz", d.group == "strogatz"),
           ("HSM-expressible (polynomial truth)", d.expressible == 1), ("polynomial truth, degree <= 2", d.deg_le2 == 1),
           ("not polynomial (needs div/sin/exp/log/sqrt)", d.expressible == 0)]
L = ["# Exp29 SRBench pilot results\n", "Rates are % of runs (problem x seed). accuracy = R2_test > 0.999; symbolic = SRBench symbolic-solution rule.",
     "R2 median clipped at -1 for display. runtime = wall-clock fit time per run (s), one core per run.\n"]
for name, m in subsets:
    s = d[m]
    L.append("## %s (%d problems)\n" % (name, s.dataset.nunique()))
    L.append("| method | noise | runs | accuracy % | symbolic % | median R2 | median size | median runtime s | sym-check timeouts |")
    L.append("|---|---|---|---|---|---|---|---|---|")
    for (meth, nz), g in s.groupby(["method", "noise"]):
        L.append("| %s | %s | %d | %.1f | %.1f | %.4f | %s | %.1f | %d |" % (meth, nz, len(g), 100 * g.accuracy_solution.mean(), 100 * g.symbolic_solution.mean(),
                 g.r2c.median(), "%.0f" % g["size"].median() if g["size"].notna().any() else "-", g.runtime_s.median(), g.sym_timeout.sum()))
    L.append("")
L.append("## Per-problem accuracy (runs with R2>0.999 out of 10 = 5 seeds x 2 noise)\n")
pv = d.pivot_table(index="dataset", columns="method", values="accuracy_solution", aggfunc="sum")
pv.insert(0, "expressible", d.groupby("dataset").expressible.first())
L.append(pv.to_markdown()); L.append("")
pv = d.pivot_table(index="dataset", columns="method", values="symbolic_solution", aggfunc="sum")
L.append("## Per-problem symbolic solutions (out of 10)\n"); L.append(pv.to_markdown()); L.append("")
# full-run estimate
L.append("## Full-run estimate (133 problems x 4 noise x 10 seeds = 5320 runs per method), from pilot timings\n")
nf = pd.read_csv("/workspace/pruning_merge/srbench_data/all_summary_stats.tsv", sep="\t")
nf = nf[nf.dataset.str.startswith(("feynman_", "strogatz_"))]
L.append("| method | pilot mean s/run (1/2/3 inputs) | extrapolated mean s/run (all 133) | core-hours | wall-clock h on 8 vCPU (7 busy workers) |")
L.append("|---|---|---|---|---|")
for meth, g in d.groupby("method"):
    byk = g.groupby("n_features").runtime_s.mean()
    slope = np.polyfit(byk.index, byk.values, 1) if len(byk) > 1 else (0, byk.mean())
    est = [max(byk.get(k, np.polyval(slope, k)), 0) for k in nf.n_features]
    if meth == "pysr": est = [min(e, 300.0 + 10) for e in est]  # PySR timeout cap 300 s
    tot = np.sum(est) * 40 / 3600.0
    L.append("| %s | %s | %.1f | %.0f | %.1f |" % (meth, "/".join("%.1f" % byk.get(k, np.nan) for k in (1, 2, 3)), np.mean(est), tot, tot / 7))
open(out, "w").write("\n".join(L) + "\n"); print("\n".join(L))
