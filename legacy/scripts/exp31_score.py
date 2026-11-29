"""Exp31 scoring: test R2/RMSE per seed, law recovery on a fixed grid (never the test points), exported form,
size, runtime. Writes scored.csv, SUMMARY tables (tables.md) and figures."""
import os, sys, json, glob, math, numpy as np, pandas as pd, sympy
sys.path.insert(0, os.path.dirname(__file__))
from exp29_score import model_expr
R = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "results", "Exp31_RealData")
SPL = "/workspace/pruning_merge/exp31_splits"
x0 = sympy.Symbol("x0")
bo = pd.read_csv(os.path.join(R, "data", "boyle_1662.csv"))
K_BOYLE = float(np.exp(np.mean(np.log(bo.A_volume_spaces * bo.D_total_pressure_inHg))))  # empirical P*V
# case: (grid in physical units, map grid->model input, map model output->physical y, target exponent, target const)
GA = np.logspace(np.log10(0.3), np.log10(45.0), 40); GV = np.linspace(12, 48, 40)
CASES = {"kepler_raw": (GA, lambda g: g, lambda y: y, 1.5, 1.0),
         "kepler_sq": (GA, lambda g: g, lambda y: np.sqrt(np.where(y > 0, y, np.nan)), 1.5, 1.0),
         "kepler_log": (GA, np.log, np.exp, 1.5, 1.0),
         "boyle_raw": (GV, lambda g: g, lambda y: y, -1.0, K_BOYLE),
         "boyle_log": (GV, np.log, np.exp, -1.0, K_BOYLE)}
FORM = {"kepler_raw": ("pow", 1.5), "kepler_sq": ("pow", 3.0), "kepler_log": ("lin", 1.5),
        "boyle_raw": ("pow", -1.0), "boyle_log": ("lin", -1.0)}
TOL = 0.05

def form_ok(e, case):
    kind, t = FORM[case]
    try:
        e = sympy.expand(e)
        if kind == "lin":
            if not e.is_polynomial(x0): return 0
            p = sympy.Poly(e, x0)
            return int(p.degree() <= 1 and abs(float(p.coeff_monomial(x0)) - t) <= TOL * abs(t))
        terms = sympy.Add.make_args(e)
        if len(terms) != 1: return 0
        c, rest = terms[0].as_coeff_Mul(); b, ex = rest.as_base_exp()
        return int(b == x0 and ex.is_number and abs(float(ex) - t) <= TOL * abs(t))
    except Exception: return 0

def main():
    rows = []
    for f in sorted(glob.glob(os.path.join(R, "runs", "*", "*", "real", "seed_*.json"))):
        r = json.load(open(f)); case = r["dataset"]; s = r["seed"]
        te = pd.read_csv(os.path.join(SPL, case, "real", "seed_%d" % s, "test.csv")); yte = te.y.values
        r2 = r.get("r2_test", float("nan")); r2 = float("nan") if r2 is None else r2
        rmse = math.sqrt(max(0.0, (1 - r2)) * np.var(yte)) if math.isfinite(r2) else float("nan")
        out = dict(method=r["method"], case=case, seed=s, r2_test=r2, rmse_test=rmse, size=r.get("size"),
                   runtime_s=r["runtime_s"], model="", exponent=np.nan, const=np.nan, law=0, form=0)
        try:
            e = model_expr(r); out["model"] = str(sympy.N(e, 4))[:300]
            g, gin, gout, te_, tc = CASES[case]
            yy = np.asarray(sympy.lambdify(x0, e, "numpy")(gin(g)), float) * np.ones(len(g)); P = gout(yy)
            if np.all(np.isfinite(P)) and np.all(P > 0):
                b, lc = np.polyfit(np.log(g), np.log(P), 1); out.update(exponent=b, const=float(np.exp(lc)))
                out["law"] = int(abs(b - te_) <= TOL * abs(te_) and abs(np.exp(lc) - tc) <= TOL * tc)
            out["form"] = form_ok(e, case)
        except Exception as ex: out["model"] = "ERR " + repr(ex)[:100]
        rows.append(out)
    df = pd.DataFrame(rows); df.to_csv(os.path.join(R, "scored.csv"), index=False)
    L = ["Boyle constant used for the law check: P*V = %.1f (geometric mean over all 25 rows)." % K_BOYLE, ""]
    L += ["| Case | Method | n | Median test R2 | Median test RMSE | Mean test RMSE | Law recovered (grid) | Exact form | Median exponent | Median size | Median time (s) |",
          "|---|---|---|---|---|---|---|---|---|---|---|"]
    for case in CASES:
        for m in ("hsm", "pysr", "sindy", "gplearn"):
            d = df[(df.case == case) & (df.method == m)]
            if not len(d): continue
            L.append("| %s | %s | %d | %.4f | %.4g | %.4g | %d/%d | %d/%d | %.3f | %s | %.2f |" % (
                case, m, len(d), d.r2_test.median(), d.rmse_test.median(), d.rmse_test.mean(), d.law.sum(), len(d), d.form.sum(), len(d),
                d.exponent.median(), d["size"].median(), d.runtime_s.median()))
    open(os.path.join(R, "tables.md"), "w").write("\n".join(L) + "\n"); print("\n".join(L))
    figs(df)

def figs(df):
    import matplotlib; matplotlib.use("Agg"); import matplotlib.pyplot as plt
    ms = ["hsm", "pysr", "sindy", "gplearn"]; cs = list(CASES)
    fig, ax = plt.subplots(1, 2, figsize=(12, 4.2))
    w = 0.2
    for i, m in enumerate(ms):
        law = [df[(df.case == c) & (df.method == m)].law.mean() * 100 for c in cs]
        med = [max(-0.5, df[(df.case == c) & (df.method == m)].r2_test.median()) for c in cs]
        ax[0].bar(np.arange(len(cs)) + (i - 1.5) * w, law, w, label=m)
        ax[1].bar(np.arange(len(cs)) + (i - 1.5) * w, med, w, label=m)
    for a, t in zip(ax, ("Law recovered on grid (% of 20 seeds)", "Median test R2 (clipped at -0.5)")):
        a.set_xticks(range(len(cs))); a.set_xticklabels(cs, rotation=20); a.set_title(t)
    ax[1].set_ylim(-0.5, 1.05); ax[0].legend(); fig.tight_layout(); fig.savefig(os.path.join(R, "fig_law_and_r2.png"), dpi=150)
    fig, ax = plt.subplots(figsize=(6.5, 4.2))
    for m in ms:
        d = df[df.method == m]; ax.scatter(d["size"].astype(float), d.runtime_s, s=14, label=m, alpha=.7)
    ax.set_xscale("log"); ax.set_yscale("log"); ax.set_xlabel("model size"); ax.set_ylabel("runtime (s)")
    ax.set_title("Exp31: size vs runtime, all runs"); ax.legend(); fig.tight_layout(); fig.savefig(os.path.join(R, "fig_size_runtime.png"), dpi=150)

if __name__ == "__main__": main()
