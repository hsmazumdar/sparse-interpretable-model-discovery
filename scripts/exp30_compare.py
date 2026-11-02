"""Exp30: compare old HSM (Exp29), new HSM (Exp30 short export) and PySR/SINDy/gplearn (Exp29 scored rows).
Usage: exp30_compare.py EXP29_SCORED EXP30_SCORED OUT_MD"""
import sys, pandas as pd
a, b, out = sys.argv[1:4]
d29 = pd.read_csv(a); d30 = pd.read_csv(b)
d29.loc[d29.method == "hsm", "method"] = "HSM old (Exp29)"
d30["method"] = "HSM new (Exp30)"
d = pd.concat([d29, d30], ignore_index=True)
order = ["HSM new (Exp30)", "HSM old (Exp29)", "pysr", "sindy", "gplearn"]
L = ["# Exp30 short export: comparison\n", "accuracy = R2_test > 0.999; symbolic = SRBench symbolic-solution rule (same scorer, 60 s sympy limit).",
     "size: HSM old = active connections; HSM new = sympy node count of the exported formula (network connections if no polynomial export); PySR = complexity; SINDy = nonzero terms; gplearn = program length. simplified complexity = sympy node count after the scorer's expansion/rounding, same for every method.\n"]
for name, m in [("All pilot runs", d.index == d.index), ("HSM-expressible (polynomial truth)", d.expressible == 1), ("Not polynomial", d.expressible == 0)]:
    s = d[m]
    L += ["## %s (%d problems)\n" % (name, s.dataset.nunique()),
          "| method | runs | accuracy % | symbolic % | median size | median simplified complexity | sym-check timeouts | diverged |", "|---|---|---|---|---|---|---|---|"]
    for meth in order:
        g = s[s.method == meth]
        if not len(g): continue
        L.append("| %s | %d | %.1f | %.1f | %.0f | %s | %d | %d |" % (meth, len(g), 100 * g.accuracy_solution.mean(), 100 * g.symbolic_solution.mean(),
                 g["size"].median(), "%.0f" % g.simplified_complexity.median() if g.simplified_complexity.notna().any() else "-", g.sym_timeout.sum(), g.diverged.sum()))
    L.append("")
L.append("## By noise (all problems)\n"); L.append("| method | noise | accuracy % | symbolic % |"); L.append("|---|---|---|---|")
for meth in order:
    for nz, g in d[d.method == meth].groupby("noise"):
        L.append("| %s | %s | %.1f | %.1f |" % (meth, nz, 100 * g.accuracy_solution.mean(), 100 * g.symbolic_solution.mean()))
L.append(""); L.append("## By group\n"); L.append("| method | group | accuracy % | symbolic % |"); L.append("|---|---|---|---|")
for meth in order:
    for gr, g in d[d.method == meth].groupby("group"):
        L.append("| %s | %s | %.1f | %.1f |" % (meth, gr, 100 * g.accuracy_solution.mean(), 100 * g.symbolic_solution.mean()))
open(out, "w").write("\n".join(L) + "\n"); print("\n".join(L))
