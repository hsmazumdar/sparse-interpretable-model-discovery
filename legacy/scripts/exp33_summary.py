"""Exp33 subset table: evolve vs bigbank (Exp32), hsm (Exp30 export), pysr/sindy/gplearn (Exp29), seed 23654 subset."""
import pandas as pd, sys
S = 23654
d = [pd.read_csv("results/Exp33_Evolve/scored.csv"), pd.read_csv("results/Exp32_BigBank/scored_subset.csv"),
     pd.read_csv("results/Exp30_ShorterExport/scored.csv").query("method=='hsm'"),
     pd.read_csv("results/Exp29_SRBench_Pilot/scored.csv").query("method in ['pysr','sindy','gplearn']")]
df = pd.concat(d); df = df[df.seed == S]
f = lambda g: "%.1f/%.1f (n=%d)" % (100 * g.accuracy_solution.mean(), 100 * g.symbolic_solution.mean(), len(g)) if len(g) else "-"
print("| method | overall acc/sym % | polynomial | non-polynomial | median s | sympy timeouts |\n|---|---|---|---|---|---|")
for m, g in df.groupby("method"):
    print("| %s | %s | %s | %s | %.1f | %d |" % (m, f(g), f(g[g.expressible == 1]), f(g[g.expressible == 0]), g.runtime_s.median(), g.sym_timeout.sum()))
e = df[(df.method == "evolve") & (df.symbolic_solution == 1) & (df.expressible == 0)]
print("\nNon-polynomial laws recovered by evolve:", ", ".join("%s(%s)" % (r.dataset, r.noise) for r in e.itertuples()))
p = df[(df.method == "pysr") & (df.symbolic_solution == 1) & (df.expressible == 0)]
print("Non-polynomial laws recovered by PySR:", len(p))
