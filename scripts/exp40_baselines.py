"""Exp40 baselines on exactly the same train/val/test splits that NnPruneHsm saved (Results/Exp40_MixedTypes/<run>/data).

Baselines
  polylog : sparse polynomial logistic regression (SINDy-style library 1, x, y, x^2, xy, y^2; L1, C chosen on val)
  gpsr    : genetic symbolic regression (gplearn SymbolicClassifier, + - *)
  mlp     : 2-10-10-1 tanh/sigmoid MLP with iterative magnitude pruning + retraining (numpy, masks)

For every model: test accuracy, size, and the conic fitted to its own 0.5 decision boundary on a 101x101 grid
(the same check NnPruneHsm Exp40 applies), plus the "equivalent form" rule for circle/ellipse/line.
"""
import csv, glob, os, sys, time, warnings
import numpy as np
from sklearn.linear_model import LogisticRegression

warnings.filterwarnings("ignore")
TRUE_RATIO = {"circle": 1.0, "ellipse": 3.06}


def load(p):
    a = np.loadtxt(p, delimiter=",", skiprows=1)
    return a[:, :2], a[:, 2]


def true_label(t, x, y):
    dx, dy = x - .5, y - .5
    if t == "circle": return (dx * dx + dy * dy <= .09).astype(float)
    if t == "ellipse": return ((dx / .4) ** 2 + (dy / .2286) ** 2 <= 1).astype(float)
    if t == "line": return (y > .25 + .5 * x).astype(float)
    if t == "xor": return (dx * dy > 0).astype(float)
    q = dx * dx + dy * dy
    return ((q >= .18 ** 2) & (q <= .38 ** 2)).astype(float)


G = 101
gx, gy = np.meshgrid(np.linspace(0, 1, G), np.linspace(0, 1, G), indexing="ij")
GRID = np.c_[gx.ravel(), gy.ravel()]


def conic_fit(prob, t):
    o = prob.reshape(G, G)
    agree = float(np.mean((o >= .5) == (true_label(t, gx, gy) >= .5)))
    pts = []
    for i in range(G - 1):
        for j in range(G - 1):
            a = o[i, j] >= .5
            if a != (o[i + 1, j] >= .5):
                tt = (.5 - o[i, j]) / (o[i + 1, j] - o[i, j]); pts.append(((i + tt) / (G - 1), j / (G - 1)))
            elif a != (o[i, j + 1] >= .5):
                tt = (.5 - o[i, j]) / (o[i, j + 1] - o[i, j]); pts.append((i / (G - 1), (j + tt) / (G - 1)))
    nan = float("nan")
    if len(pts) < 12: return nan, nan, nan, nan, agree
    P = np.array(pts); x, y = P[:, 0], P[:, 1]
    F = np.c_[x * x, x * y, y * y, x, y]
    c, *_ = np.linalg.lstsq(F, np.ones(len(P)), rcond=None)
    A, B, C, D, E = c
    det = 4 * A * C - B * B
    if abs(det) < 1e-12 or abs(A) < 1e-12: return nan, nan, nan, nan, agree
    cx = (B * E - 2 * C * D) / det; cy = (B * D - 2 * A * E) / det
    return cx, cy, C / A, abs(B) / np.sqrt(abs(A * C) + 1e-300), agree


def shape_ok(t, cx, cy, ratio, cross, agree):
    if not np.isfinite(agree) or agree < .97: return False
    if t in TRUE_RATIO:
        return (np.isfinite(ratio) and abs(cx - .5) <= .03 and abs(cy - .5) <= .03 and
                abs(ratio / TRUE_RATIO[t] - 1) <= .15 and cross <= .15)
    return t == "line"


# ---------------------------------------------------------------- polylog
def lib(X):
    x, y = X[:, 0], X[:, 1]
    return np.c_[x, y, x * x, x * y, y * y]


NAMES = ["x", "y", "x2", "xy", "y2"]


def run_polylog(t, tr, va, te):
    best = None
    for C in [0.01, 0.03, 0.1, 0.3, 1, 3, 10, 30, 100, 300]:
        m = LogisticRegression(penalty="l1", C=C, solver="liblinear", max_iter=5000)
        m.fit(lib(tr[0]), tr[1])
        acc = m.score(lib(va[0]), va[1])
        nz = int(np.sum(np.abs(m.coef_) > 1e-6))
        key = (round(acc, 3), -nz)        # best val accuracy, then fewest terms
        if best is None or key > best[0]: best = (key, m)
    m = best[1]
    w = m.coef_[0]
    terms = [n for n, v in zip(NAMES, w) if abs(v) > 1e-6]
    acc = m.score(lib(te[0]), te[1])
    prob = m.predict_proba(lib(GRID))[:, 1]
    fit = conic_fit(prob, t)
    if t in TRUE_RATIO:
        form = ("x2" in terms and "y2" in terms and "xy" not in terms)
    elif t == "line":
        form = not any(q in terms for q in ("x2", "xy", "y2"))
    else:
        form = False
    eq = form and shape_ok(t, *fit) and acc >= .95
    return dict(acc=acc, size=len(terms) + 1, terms=" ".join(terms), equiv=int(eq), fit=fit)


# ---------------------------------------------------------------- gpsr
def run_gpsr(t, tr, va, te, seed):
    import sympy as sp
    from gplearn.genetic import SymbolicClassifier
    m = SymbolicClassifier(population_size=1000, generations=20, function_set=("add", "sub", "mul"),
                           parsimony_coefficient=0.001, random_state=seed, n_jobs=1)
    m.fit(tr[0], tr[1])
    acc = m.score(te[0], te[1])
    prob = m.predict_proba(GRID)[:, 1]
    fit = conic_fit(prob, t)
    X0, X1 = sp.symbols("X0 X1")
    loc = {"add": lambda a, b: a + b, "sub": lambda a, b: a - b, "mul": lambda a, b: a * b, "X0": X0, "X1": X1}
    try:
        expr = sp.expand(eval(str(m._program), {}, loc))
        poly = sp.Poly(expr, X0, X1)
        deg = poly.total_degree()
        mons = {mon: float(c) for mon, c in zip(poly.monoms(), poly.coeffs())}
        n_terms = len(mons)
        if t in TRUE_RATIO:
            form = deg == 2 and (2, 0) in mons and (0, 2) in mons and abs(mons.get((1, 1), 0)) < 1e-9
        elif t == "line":
            form = deg <= 1
        else:
            form = False
        text = str(expr)
    except Exception as ex:
        form, n_terms, text = False, -1, "parse error: %s" % ex
    eq = form and shape_ok(t, *fit) and acc >= .95
    return dict(acc=acc, size=m._program.length_, terms=text.replace(",", ";")[:200], equiv=int(eq), fit=fit,
                nterms=n_terms)


# ---------------------------------------------------------------- pruned MLP
def sig(z): return 1 / (1 + np.exp(-np.clip(z, -40, 40)))


def run_mlp(t, tr, va, te, seed, hidden=(10, 10)):
    rng = np.random.default_rng(seed)
    sizes = [2, *hidden, 1]
    W = [rng.normal(0, 1 / np.sqrt(a), (a, b)) for a, b in zip(sizes[:-1], sizes[1:])]
    b = [np.zeros(s) for s in sizes[1:]]
    M = [np.ones_like(w) for w in W]

    def fwd(X):
        h = [X]
        for k in range(len(W)):
            z = h[-1] @ (W[k] * M[k]) + b[k]
            h.append(np.tanh(z) if k < len(W) - 1 else sig(z))
        return h

    def train(epochs):
        mW = [np.zeros_like(w) for w in W]; vW = [np.zeros_like(w) for w in W]
        mb = [np.zeros_like(x) for x in b]; vb = [np.zeros_like(x) for x in b]
        X, y = tr[0], tr[1][:, None]; lr, b1, b2, step = 0.01, .9, .999, 0
        for e in range(epochs):
            idx = rng.permutation(len(X))
            for s0 in range(0, len(X), 64):
                bi = idx[s0:s0 + 64]; h = fwd(X[bi]); d = (h[-1] - y[bi]) / len(bi)
                step += 1
                for k in range(len(W) - 1, -1, -1):
                    gW = h[k].T @ d * M[k]; gb = d.sum(0)
                    if k > 0: d = (d @ (W[k] * M[k]).T) * (1 - h[k] ** 2)
                    for P, g, m_, v_, j in ((W, gW, mW, vW, k), (b, gb, mb, vb, k)):
                        m_[j] = b1 * m_[j] + (1 - b1) * g; v_[j] = b2 * v_[j] + (1 - b2) * g * g
                        P[j] -= lr * (m_[j] / (1 - b1 ** step)) / (np.sqrt(v_[j] / (1 - b2 ** step)) + 1e-8)
            for k in range(len(W)): W[k] *= M[k]

    def acc(X, y): return float(np.mean((fwd(X)[-1][:, 0] >= .5) == (y >= .5)))

    train(150)
    base = acc(va[0], va[1])
    while True:   # prune 20% of the remaining weights by magnitude, retrain, stop when val acc drops > 1%
        alive = np.concatenate([np.abs(W[k][M[k] > 0]) for k in range(len(W))])
        if len(alive) <= 3: break
        thr = np.quantile(alive, .2)
        saved = ([w.copy() for w in W], [m.copy() for m in M], [x.copy() for x in b])
        for k in range(len(W)): M[k][np.abs(W[k]) <= thr] = 0
        train(30)
        if acc(va[0], va[1]) < base - .01:
            W, M, b = saved; break
    n = int(sum(m.sum() for m in M))
    prob = fwd(GRID)[-1][:, 0]
    fit = conic_fit(prob, t)
    return dict(acc=acc(te[0], te[1]), size=n, terms="", equiv=0, fit=fit)   # no explicit form to read


def main():
    run = sys.argv[1]
    seeds = int(sys.argv[2]) if len(sys.argv) > 2 else 30
    which = sys.argv[3].split(",") if len(sys.argv) > 3 else ["polylog", "gpsr", "mlp"]
    out = os.path.join(run, "baselines.csv")
    with open(out, "w", newline="") as f:
        wr = csv.writer(f)
        wr.writerow(["target", "method", "seed", "test_acc", "size", "equiv", "fit_cx", "fit_cy", "fit_ratio",
                     "fit_cross", "grid_agree", "model", "seconds"])
        for t in ["circle", "ellipse", "line", "xor", "ring"]:
            for s in range(1, seeds + 1):
                stem = os.path.join(run, "data", "%s_s%02d_" % (t, s))
                if not os.path.exists(stem + "test.csv"): continue
                tr, va, te = load(stem + "train.csv"), load(stem + "val.csv"), load(stem + "test.csv")
                for meth in which:
                    t0 = time.time()
                    r = run_polylog(t, tr, va, te) if meth == "polylog" else \
                        run_gpsr(t, tr, va, te, s) if meth == "gpsr" else run_mlp(t, tr, va, te, s)
                    wr.writerow([t, meth, s, "%.4f" % r["acc"], r["size"], r["equiv"], *["%.4g" % v for v in r["fit"]],
                                 r["terms"], "%.1f" % (time.time() - t0)])
                    f.flush()
                print(t, s, flush=True)
    print("wrote", out)


if __name__ == "__main__":
    main()
