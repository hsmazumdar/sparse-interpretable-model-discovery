"""Exp34 subset table + early-exit stats. usage: exp34_summary.py [method=evolve34]"""
import pandas as pd, json, glob, sys, collections
S = 23654; M = sys.argv[1] if len(sys.argv) > 1 else "evolve34"
d = [pd.read_csv("results/Exp34_EarlyExit/scored.csv"), pd.read_csv("results/Exp33_Evolve/scored.csv"),
     pd.read_csv("results/Exp32_BigBank/scored_subset.csv"),
     pd.read_csv("results/Exp30_ShorterExport/scored.csv").query("method=='hsm'"),
     pd.read_csv("results/Exp29_SRBench_Pilot/scored.csv").query("method in ['pysr','sindy','gplearn']")]
df = pd.concat(d); df = df[df.seed.astype(int) == S]
f = lambda g: "%.1f/%.1f (n=%d)" % (100 * g.accuracy_solution.mean(), 100 * g.symbolic_solution.mean(), len(g)) if len(g) else "-"
print("| method | overall acc/sym % | polynomial | non-polynomial | median s | sympy timeouts |\n|---|---|---|---|---|---|")
for m, g in df.groupby("method"):
    print("| %s | %s | %s | %s | %.1f | %d |" % (m, f(g), f(g[g.expressible == 1]), f(g[g.expressible == 0]), g.runtime_s.median(), g.sym_timeout.sum()))
for m in [M, "evolve", "pysr"]:
    e = df[(df.method == m) & (df.symbolic_solution == 1) & (df.expressible == 0)]
    print("\nNon-polynomial laws recovered by %s (%d): %s" % (m, len(e), ", ".join("%s(%s)" % (r.dataset, r.noise) for r in e.itertuples())))
J = [json.load(open(p)) for p in glob.glob("results/Exp34_EarlyExit/runs/%s/*/*/*.json" % M)]
cls, kills = collections.Counter(), collections.Counter(); ret = res = 0; gens = []; ch = collections.Counter()
for j in J:
    ee = eval(j["ee"]) if isinstance(j.get("ee"), str) else (j.get("ee") or {})
    cls.update(ee.get("class", {})); kills.update(ee.get("kills", {})); ret += ee.get("retrials", 0); res += ee.get("rescued", 0)
    gens.append(int(j["gens"])); ch[j.get("chosen")] += 1
g = pd.Series(gens)
print("\n## Early-exit stats (%s, %d runs)" % (M, len(J)))
print("- Curve classes seen: %s" % dict(cls)); print("- Kills by class: %s (total %d)" % (dict(kills), sum(kills.values())))
print("- Seed retrials: %d; rescued by retrial: %d" % (ret, res))
print("- Generations: median %.0f, min %d, max %d (Exp33 ~5)" % (g.median(), g.min(), g.max()))
print("- Final model chosen: %s" % dict(ch))
