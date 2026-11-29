"""Exp29 SRBench pilot: run one method over a list of tasks (dataset/noise/seed), one JSON per run.
Usage: exp29_run.py METHOD TASKFILE WORKER_ID NWORKERS
Every method sees the same raw (unscaled) train.csv; models are returned in raw variables x0..x{k-1}.
"""
import sys, os, json, time, math, subprocess, itertools
import numpy as np, pandas as pd
from sklearn.metrics import r2_score
sys.path.insert(0, os.path.dirname(__file__))
DATA = os.environ.get("E29_DATA", "/workspace/pruning_merge/srbench_data/splits")
OUT = os.environ.get("E29_OUT", "/workspace/pruning_merge/repo/results/Exp29_SRBench_Pilot/runs")
HSM = os.environ.get("E29_HSM", "/workspace/pruning_merge/hsmbuild/bin/Release/net8.0/Hsm.dll")
SCRATCH = os.environ.get("E29_SCRATCH", "/workspace/pruning_merge/e29_scratch")

# PySR: Exp26 search budget, SRBench (methods/pysr/regressor.py) operator set + constraints
PYSR = dict(niterations=100, populations=31, population_size=27, maxsize=30, ncycles_per_iteration=380,
    binary_operators=["+", "-", "*", "/"], unary_operators=["sin", "exp", "log", "sqrt"],
    constraints={"sin": 9, "exp": 9, "log": 9, "sqrt": 9, "/": (-1, 9)},
    nested_constraints={"sin": {"sin": 0, "exp": 1, "log": 1, "sqrt": 1}, "exp": {"exp": 0, "log": 0},
                        "log": {"exp": 0, "log": 0}, "sqrt": {"sqrt": 0}},
    maxdepth=20, timeout_in_seconds=300, model_selection="best", parallelism="serial", deterministic=True,
    progress=False, verbosity=0, temp_equation_file=True, delete_tempfiles=True)
# gplearn: SRBench methods/gplearn/regressor.py defaults, except population/generations (pilot budget, see NOTES)
GPL = dict(tournament_size=20, init_depth=(2, 6), init_method="half and half", metric="mean absolute error",
    parsimony_coefficient=0.001, p_crossover=0.9, p_subtree_mutation=0.01, p_hoist_mutation=0.01,
    p_point_mutation=0.01, p_point_replace=0.05, max_samples=1.0,
    function_set=("add", "sub", "mul", "div", "log", "sqrt", "sin", "cos"),
    population_size=int(os.environ.get("E29_GP_POP", "1000")), generations=int(os.environ.get("E29_GP_GEN", "500")))

def load(d):
    tr = pd.read_csv(os.path.join(d, "train.csv")); te = pd.read_csv(os.path.join(d, "test.csv"))
    return tr.values[:, :-1], tr.values[:, -1], te.values[:, :-1], te.values[:, -1], list(tr.columns[:-1])

def gp_to_str(prog):
    import re
    s = str(prog)
    rep = {"add": "Add", "sub": "Sub", "mul": "Mul", "div": "Div", "log": "Log", "sqrt": "Sqrt", "sin": "sin", "cos": "cos"}
    for k, v in rep.items(): s = re.sub(r"\b%s\(" % k, v + "(", s)
    s = re.sub(r"\bX(\d+)\b", r"x\1", s)
    return s  # parsed by scorer with protected-op definitions

def poly3_terms(k):
    terms = [()]
    for deg in (1, 2, 3):
        terms += list(itertools.combinations_with_replacement(range(k), deg))
    return terms

def run_sindy(Xtr, ytr, Xte, seed):
    import sr_common as sc
    k = Xtr.shape[1]; terms = poly3_terms(k)
    th = lambda X: np.column_stack([np.prod(X[:, list(t)], axis=1) if t else np.ones(len(X)) for t in terms])
    rng = np.random.RandomState(seed); idx = rng.permutation(len(ytr)); nv = max(1, len(ytr) // 5)
    va, tr = idx[:nv], idx[nv:]
    scale = float(np.std(ytr)) or 1.0
    best = None
    for frac in (1e-8, 1e-4, 1e-3, 1e-2, 0.05, 0.1, 0.25):
        c = sc.stlsq(th(Xtr[tr]), ytr[tr], frac * scale)
        err = float(np.sqrt(np.mean((th(Xtr[va]) @ c - ytr[va]) ** 2))); nnz = int(np.sum(c != 0))
        key = (err if math.isfinite(err) else 1e300, nnz)
        if best is None or key < best[0]: best = (key, frac)
    c = sc.stlsq(th(Xtr), ytr, best[1] * scale)  # refit on the full training set at the chosen threshold
    expr = " + ".join("(%r)*%s" % (float(ci), "*".join("x%d" % j for j in t) if t else "1") for ci, t in zip(c, terms) if ci != 0) or "0"
    return th(Xte) @ c, expr, int(np.sum(c != 0)), dict(threshold_frac=best[1])

def run_hsm(Xtr, ytr, Xte, yte, seed, d, tag):
    wd = os.path.join(SCRATCH, tag); os.makedirs(wd, exist_ok=True)
    cmd = ["dotnet", HSM, "srcsv", "--train", os.path.join(d, "train.csv"), "--test", os.path.join(d, "test.csv"),
           "--out", wd, "--seed", str(seed), "--clip", "0.1"] + os.environ.get("E29_HSM_ARGS", "").split()
    subprocess.run(cmd, check=True, capture_output=True, timeout=3600)
    pred = pd.read_csv(os.path.join(wd, "pred_test.csv"))["yhat"].values
    eq = open(os.path.join(wd, "exported_equation.txt")).read(); io = open(os.path.join(wd, "net_io.txt")).read()
    size = int(io.split("active_conns=")[1].split()[0])
    extra = dict(net_io=io, diverged=os.path.exists(os.path.join(wd, "diverged.txt")))
    if os.environ.get("E30_EXPORT"):  # Exp30 short export (train CSV only); test predictions use the exported formula
        import exp30_export
        ex = exp30_export.export(eq, io, os.path.join(d, "train.csv"), seed)
        extra.update(net_model=eq, net_size=size, export_info={k: v for k, v in ex.items() if k != "expr"})
        if ex.get("poly"):
            f = sympy_lambdify(ex["expr"], Xte.shape[1])
            p2 = np.asarray(f(Xte), float) * np.ones(len(Xte))
            extra.update(export="plain", r2_net=float(r2_score(yte, pred)) if np.all(np.isfinite(pred)) else float("nan"))
            return p2, ex["expr"], ex["size"], extra
    return pred, eq, size, extra

def run_evolve34(Xtr, ytr, Xte, yte, seed, d, names, tag):
    """Exp34: evolve (exp34_early) with an HSM (Exp30 export) fallback chosen on validation only.
    HSM is run on the same 80% training part that evolve uses (val rows held out); its predictions on the val rows and test
    rows come from one HSM call (--test = val rows + test rows; HSM never trains on its --test file)."""
    import exp34_early as E34, multiprocessing as mp, sympy as _sp
    rng = np.random.RandomState(seed); idx = rng.permutation(len(ytr)); nv = max(1, len(ytr) // 5); va, tr = idx[:nv], idx[nv:]
    wd = os.path.join(SCRATCH, "e34_" + tag); os.makedirs(wd, exist_ok=True)
    cols = names + ["target"]
    pd.DataFrame(np.column_stack([Xtr[tr], ytr[tr]]), columns=cols).to_csv(os.path.join(wd, "train80.csv"), index=False)
    pd.DataFrame(np.column_stack([np.vstack([Xtr[va], Xte]), np.concatenate([ytr[va], yte])]), columns=cols).to_csv(os.path.join(wd, "valtest.csv"), index=False)
    th = time.perf_counter(); hsm = None
    try:
        subprocess.run(["dotnet", HSM, "srcsv", "--train", os.path.join(wd, "train80.csv"), "--test", os.path.join(wd, "valtest.csv"),
                        "--out", wd, "--seed", str(seed), "--clip", "0.1", "--tol", "1e-4", "--nosig", "1"], check=True, capture_output=True, timeout=1800)
        hp = pd.read_csv(os.path.join(wd, "pred_test.csv"))["yhat"].values
        eq = open(os.path.join(wd, "exported_equation.txt")).read(); io = open(os.path.join(wd, "net_io.txt")).read()
        hexpr, hsize, hinfo = eq, int(io.split("active_conns=")[1].split()[0]), {"poly": 0}
        import exp30_export
        ex = exp30_export.export(eq, io, os.path.join(wd, "train80.csv"), seed); hinfo = {k: v for k, v in ex.items() if k != "expr"}
        if ex.get("poly"):
            f = sympy_lambdify(ex["expr"], Xte.shape[1]); hp = np.concatenate([np.asarray(f(Xtr[va]), float) * np.ones(nv), np.asarray(f(Xte), float) * np.ones(len(Xte))])
            hexpr, hsize = ex["expr"], ex["size"]
        hv = hp[:nv]; hval = float(np.mean((hv - ytr[va])**2) / (np.var(ytr[va]) or 1)) if np.all(np.isfinite(hv)) else 1e300
        hsm = dict(pred=hp[nv:], expr=hexpr, size=hsize, val_nmse=hval, info=hinfo, io=io, net=not ex.get("poly"))
    except Exception as e:
        hsm = None
    hsm_s = time.perf_counter() - th
    q = mp.get_context("fork").Queue()
    def _job():
        r = E34.fit(Xtr, ytr, seed, budget=float(os.environ.get("E34_BUDGET", "150")))
        r.pop("sympy"); r.pop("xs"); q.put(r)
    pr = mp.get_context("fork").Process(target=_job); pr.start()
    try: r = q.get(timeout=float(os.environ.get("E34_HARD", "600")))
    except Exception: r = None
    pr.join(2)
    if pr.is_alive(): pr.kill(); pr.join()
    extra = dict(hsm_s=hsm_s, hsm_val_nmse=hsm["val_nmse"] if hsm else None)
    if r is not None:
        xs_ = _sp.symbols(["x%d" % i for i in range(Xtr.shape[1])])
        ep = E34.B.evaluate(_sp.sympify(r["expr"], locals={"x%d" % i: xs_[i] for i in range(len(xs_))}), xs_, Xte)
        extra.update(units=r["units"], val_nmse=r["val_nmse"], gens=r["gens"], evals=r["evals"], hist=r["hist"], ee=r["ee"],
                     evolve_model=r["expr"], r2_evolve=float(r2_score(yte, ep)) if np.all(np.isfinite(ep)) else float("nan"))
    if r is not None and (hsm is None or r["val_nmse"] <= max(1.5 * hsm["val_nmse"], hsm["val_nmse"] + 1e-7) or r["val_nmse"] < 1e-6):
        extra["chosen"] = "evolve"; return ep, r["expr"], r["size"], extra
    if hsm is None: raise RuntimeError("evolve and hsm both failed")
    extra.update(chosen="hsm", hsm_export=hsm["info"], hsm_net=hsm["net"], net_io=hsm["io"]); return hsm["pred"], hsm["expr"], hsm["size"], extra

def sympy_lambdify(expr, k):
    import sympy
    xs = sympy.symbols(["x%d" % i for i in range(k)])
    g = sympy.lambdify(xs, sympy.sympify(expr), "numpy")
    return lambda X: g(*[X[:, i] for i in range(k)])

def main():
    method, taskfile, wid, nw = sys.argv[1], sys.argv[2], int(sys.argv[3]), int(sys.argv[4])
    tasks = [l.split() for l in open(taskfile) if l.strip()][wid::nw]
    if os.environ.get("E29_REVERSE"): tasks = tasks[::-1]  # extra helper worker: same list from the end, skips finished runs
    if method == "pysr":
        from pysr import PySRRegressor
    for ds, noise, seed in tasks:
        seed = int(seed); d = os.path.join(DATA, ds, noise, "seed_%d" % seed)
        of = os.path.join(OUT, method, ds, noise, "seed_%d.json" % seed)
        if os.path.exists(of): continue
        os.makedirs(os.path.dirname(of), exist_ok=True)
        Xtr, ytr, Xte, yte, names = load(d)
        row = dict(method=method, dataset=ds, noise=noise, seed=seed, features=names, n_train=len(ytr), n_test=len(yte))
        t0 = time.perf_counter()
        try:
            if method == "hsm":
                pred, expr, size, extra = run_hsm(Xtr, ytr, Xte, yte, seed, d, "%s_%s_%d" % (ds, noise, seed))
            elif method == "bigbank":
                import exp32_bigbank as E32
                r = E32.fit(Xtr, ytr, seed, steps=int(os.environ.get("E32_STEPS", "1000")))
                pred = E32.evaluate(r["sympy"], r["xs"], Xte); expr = r["expr"]; size = r["size"]
                extra = dict(units=r["units"], val_nmse=r["val_nmse"], trials=r["trials"])
            elif method == "evolve":
                import exp33_evolve as E33, multiprocessing as mp, sympy as _sp
                q = mp.get_context("fork").Queue()
                def _job():
                    r = E33.fit(Xtr, ytr, seed, budget=float(os.environ.get("E33_BUDGET", "40")))
                    r.pop("sympy"); r.pop("xs"); q.put(r)
                pr = mp.get_context("fork").Process(target=_job); pr.start()
                try: r = q.get(timeout=float(os.environ.get("E33_HARD", "240")))
                except Exception: r = None
                pr.join(2)
                if pr.is_alive(): pr.kill(); pr.join()
                if r is None: raise RuntimeError("evolve hard timeout")
                xs_ = _sp.symbols(["x%d" % i for i in range(Xtr.shape[1])])
                pred = E33.B.evaluate(_sp.sympify(r["expr"], locals={"x%d" % i: xs_[i] for i in range(len(xs_))}), xs_, Xte); expr = r["expr"]; size = r["size"]
                extra = dict(units=r["units"], val_nmse=r["val_nmse"], gens=r["gens"], evals=r["evals"], hist=r["hist"])
            elif method in ("evolve34", "evolve34_noee"):
                pred, expr, size, extra = run_evolve34(Xtr, ytr, Xte, yte, seed, d, names, "%s_%s_%d" % (ds, noise, seed))
            elif method == "sindy":
                pred, expr, size, extra = run_sindy(Xtr, ytr, Xte, seed)
            elif method == "gplearn":
                from gplearn.genetic import SymbolicRegressor
                m = SymbolicRegressor(random_state=seed, n_jobs=1, **GPL); m.fit(Xtr, ytr)
                pred = m.predict(Xte); expr = gp_to_str(m._program); size = int(m._program.length_); extra = {}
            elif method == "pysr":
                m = PySRRegressor(random_state=seed, **PYSR)
                m.fit(Xtr, ytr, variable_names=["x%d" % i for i in range(Xtr.shape[1])])
                b = m.get_best(); pred = np.asarray(m.predict(Xte), float); expr = str(b["sympy_format"])
                size = int(b["complexity"]); extra = {}
            rt = time.perf_counter() - t0
            pred = np.asarray(pred, float)
            r2 = float(r2_score(yte, pred)) if np.all(np.isfinite(pred)) else float("nan")
            row.update(r2_test=r2, model=expr, size=size, runtime_s=rt, **extra)
        except Exception as e:
            row.update(r2_test=float("nan"), model=None, size=None, runtime_s=time.perf_counter() - t0, error=repr(e)[:500])
        json.dump(row, open(of + ".tmp", "w")); os.replace(of + ".tmp", of)
        print(method, ds, noise, seed, row.get("r2_test"), "%.1fs" % row["runtime_s"], flush=True)

if __name__ == "__main__":
    main()
