"""Exp29: SRBench-style scoring of pilot runs.
accuracy solution: R2_test > 0.999 (SRBench). symbolic solution (srbench postprocessing/collate_groundtruth_results.py):
  model accurate enough to check (R2_test > 0.5, as assess_symbolic_model.py) AND
  (round_floats(true - model) == 0  OR  is_constant  OR  round_floats(model/true).is_constant()), model not 0.
round_floats / simplify(ratio=1) / pi->3.1415926535 / true model = metadata description line containing '=' as in srbench.
Each check runs in a subprocess with a time limit; a timeout counts as NOT a symbolic solution (flagged).
Expressible (HSM) = true model is a polynomial in the inputs (HSM operators: affine, sigmoid, squares, pairwise products;
no div/sin/cos/exp/log/sqrt), checked with sympy is_polynomial.
Usage: exp29_score.py RUNS_DIR OUT_CSV [timeout_s] [nproc]"""
import sys, os, re, json, glob, csv, math, multiprocessing as mp
import yaml, sympy
from sympy import Symbol, Float, Integer, preorder_traversal, simplify
from sympy.parsing.sympy_parser import parse_expr
PMLB = os.environ.get("E29_PMLB", "/workspace/pruning_merge/srbench_data/pmlb")

def round_floats(ex1):  # verbatim logic of srbench symbolic_utils.round_floats
    ex2 = ex1
    for a in preorder_traversal(ex1):
        if isinstance(a, Float):
            if abs(a) < 0.0001: ex2 = ex2.subs(a, Integer(0))
            else: ex2 = ex2.subs(a, Float(round(a, 3), 3))
    return ex2

def complexity(e): return sum(1 for _ in preorder_traversal(e))

def true_model(ds, feats):
    meta = yaml.safe_load(open(os.path.join(PMLB, ds, "metadata.yaml")))
    s = [l for l in meta["description"].split("\n") if "=" in l][0].split("=")[-1].replace("pi", "3.1415926535")
    loc = {f: Symbol("x%d" % i) for i, f in enumerate(feats)}
    return s, round_floats(parse_expr(s, local_dict=loc))

def is_expressible(ds, feats):
    s, e = true_model(ds, feats)
    xs = [Symbol("x%d" % i) for i in range(len(feats))]
    return bool(e.is_polynomial(*xs))

GPLOC = {"Add": lambda a, b: a + b, "Sub": lambda a, b: a - b, "Mul": lambda a, b: a * b,
         "Div": lambda a, b: sympy.Mul(a, 1 / b),
         "Log": lambda x: sympy.log(sympy.Abs(x)) if isinstance(x, Float) and x < 0 else sympy.log(x),
         "Sqrt": lambda x: sympy.sqrt(sympy.Abs(x)) if isinstance(x, Float) and x < 0 else sympy.sqrt(x),
         "sin": sympy.sin, "cos": sympy.cos}

def hsm_model(eq, io):
    kv = dict(l.split("=", 1) for l in io.splitlines() if "=" in l and not l.startswith("hidden") and not l.startswith("dense"))
    ins = kv["inputs"].split(","); out = kv["output"].strip()
    mu = [float(v) for v in kv["mu"].split(",")]; sd = [float(v) for v in kv["sd"].split(",")]
    k = len(ins); env = {}
    for i, n in enumerate(ins): env[n] = (Symbol("x%d" % i) - mu[i]) / sd[i]
    sig = lambda z: 1 / (1 + sympy.exp(-z))
    for line in eq.splitlines():
        if "=" not in line: continue
        lhs, rhs = [t.strip() for t in line.split("=", 1)]
        rhs = rhs.replace("^", "**").replace("sigmoid", "SIG")
        loc = dict(env); loc["SIG"] = sig
        for n in re.findall(r"\bn\d+\b", rhs): loc.setdefault(n, Integer(0))
        env[lhs] = parse_expr(rhs, local_dict=loc, evaluate=True)
    return env[out] * sd[k] + mu[k]

def model_expr(row):
    m = row["method"]
    if row.get("hsm_net"): return hsm_model(row["model"], row["net_io"])
    if m == "hsm" and row.get("export") != "plain": return hsm_model(row["model"], row["net_io"])
    if m == "gplearn": return parse_expr(row["model"], local_dict=dict(GPLOC, **{"x%d" % i: Symbol("x%d" % i) for i in range(len(row["features"]))}))
    return parse_expr(row["model"].replace("^", "**"), local_dict={"x%d" % i: Symbol("x%d" % i) for i in range(len(row["features"]))})

def _check(row, q):
    try:
        _, t = true_model(row["dataset"], row["features"])
        e = model_expr(row)
        if row["method"] == "hsm" or row.get("hsm_net"): e = sympy.expand(e)
        e = round_floats(e)
        res = dict(simplified_complexity=complexity(e))
        if e == 0 or e.has(sympy.nan, sympy.zoo): q.put(dict(res, sym=0, why="zero/nan")); return
        d = round_floats(t - e); f = round_floats(e / t)
        if not d.is_constant() or f.is_constant():
            d = round_floats(simplify(d, ratio=1))
        sym = int(str(d) == "0" or bool(d.is_constant()) or bool(f.is_constant()))
        q.put(dict(res, sym=sym, why="err=%s" % str(d)[:120]))
    except Exception as ex:
        q.put(dict(sym=0, why="exception " + repr(ex)[:150]))

def check(args):
    row, tlim = args
    if not (row.get("r2_test") is not None and math.isfinite(row["r2_test"]) and row["r2_test"] > 0.5 and row.get("model")):
        return dict(sym=0, why="r2<=0.5 or no model (not checked, as srbench)")
    q = mp.get_context("fork").Queue(); p = mp.get_context("fork").Process(target=_check, args=(row, q)); p.start()
    try:
        out = q.get(timeout=tlim)
    except Exception:
        out = None
    p.join(1)
    if p.is_alive():
        p.kill(); p.join()
    if out is None: return dict(sym=0, why="timeout %ds" % tlim, timeout=1)
    return out

def main():
    runs, outcsv = sys.argv[1], sys.argv[2]
    tlim = int(sys.argv[3]) if len(sys.argv) > 3 else 60; nproc = int(sys.argv[4]) if len(sys.argv) > 4 else 4
    rows = [json.load(open(f)) for f in sorted(glob.glob(os.path.join(runs, "*", "*", "*", "seed_*.json")))]
    exprs = {}
    for r in rows:
        if r["dataset"] not in exprs: exprs[r["dataset"]] = is_expressible(r["dataset"], r["features"])
    from multiprocessing.pool import ThreadPool
    with ThreadPool(nproc) as pool:
        res = pool.map(check, [(r, tlim) for r in rows], chunksize=1)
    keys = ["method", "dataset", "group", "noise", "seed", "n_features", "expressible", "r2_test", "accuracy_solution",
            "symbolic_solution", "sym_timeout", "size", "simplified_complexity", "runtime_s", "diverged", "error", "sym_note"]
    with open(outcsv, "w", newline="") as fh:
        w = csv.DictWriter(fh, keys); w.writeheader()
        for r, c in zip(rows, res):
            r2 = r.get("r2_test")
            w.writerow(dict(method=r["method"], dataset=r["dataset"], group=r["dataset"].split("_")[0], noise=r["noise"].replace("noise_", ""),
                seed=r["seed"], n_features=len(r["features"]), expressible=int(exprs[r["dataset"]]), r2_test=r2,
                accuracy_solution=int(r2 is not None and math.isfinite(r2) and r2 > 0.999), symbolic_solution=c.get("sym", 0),
                sym_timeout=c.get("timeout", 0), size=r.get("size"), simplified_complexity=c.get("simplified_complexity"),
                runtime_s=r.get("runtime_s"), diverged=int(bool(r.get("diverged"))), error=r.get("error", ""), sym_note=c.get("why", "")))
    print("wrote", outcsv, len(rows))

if __name__ == "__main__":
    main()
