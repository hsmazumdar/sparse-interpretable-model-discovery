"""Exp30: short export of a pruned HSM network (post-processor).
1. Parse exported_equation.txt + net_io.txt. If any sigmoid unit survived pruning the net is not a polynomial:
   return the full network expression unchanged (flag nonpoly).
2. Otherwise expand unit by unit as exact polynomials in the scaled inputs (sympy Poly), dropping |coef|<1e-12
   and total degree > DEGCAP (validated below like any other simplification), then map to raw x.
3. Term selection on the expanded monomials: sequential thresholding (STLSQ) restricted to HSM's own support,
   refit by least squares. Selection uses ONLY the training CSV: a seeded 80/20 fit/validation split; the sparsest
   candidate whose validation MSE <= reference + TOL*var(y) wins (reference = un-simplified HSM export), then it is
   refit on the full training CSV.
4. Coefficient rounding to 6, 4, 3 significant figures, keeping the coarsest that passes the same validation guard.
The test CSV is never read here."""
import re, numpy as np, pandas as pd, sympy
from sympy import Symbol, Poly, Float
from sympy.parsing.sympy_parser import parse_expr
DEGCAP, TOL = 6, 1e-4

def parse_io(io):
    kv = dict(l.split("=", 1) for l in io.splitlines() if "=" in l and not l.startswith(("hidden", "dense")))
    return kv["inputs"].split(","), kv["output"].strip(), [float(v) for v in kv["mu"].split(",")], [float(v) for v in kv["sd"].split(",")]

def trunc(p, gens):
    d = {m: c for m, c in p.terms() if sum(m) <= DEGCAP and abs(c) > 1e-12}
    return Poly.from_dict(d, *gens, domain="RR") if d else Poly(0, *gens, domain="RR")

def expand_net(eq, io):
    ins, out, mu, sd = parse_io(io); k = len(ins)
    if "sigmoid" in eq: return None
    s = [Symbol("s%d" % i) for i in range(k)]
    env = {n: Poly(s[i], *s, domain="RR") for i, n in enumerate(ins)}
    for line in eq.splitlines():
        if "=" not in line: continue
        lhs, rhs = [t.strip() for t in line.split("=", 1)]
        rhs = rhs.replace("^", "**")
        loc = {n: Symbol(n) for n in re.findall(r"\bn\d+\b", rhs)}
        e = parse_expr(rhs, local_dict=loc, evaluate=False)
        e = sympy.expand(e)  # polynomial in unit symbols, degree <= 2
        acc = Poly(0, *s, domain="RR")
        for term in sympy.Add.make_args(e):
            c, rest = term.as_coeff_Mul(); p = Poly(float(c), *s, domain="RR")
            for f in sympy.Mul.make_args(rest):
                if f == 1: continue
                b, ex = f.as_base_exp(); q = env.get(str(b), Poly(0, *s, domain="RR"))
                p = trunc(p * q ** int(ex), s)
            acc = trunc(acc + p, s)
        env[lhs] = acc
    x = [Symbol("x%d" % i) for i in range(k)]
    raw = env[out].as_expr().subs({s[i]: (x[i] - mu[i]) / sd[i] for i in range(k)}, simultaneous=True) * sd[k] + mu[k]
    P = Poly(sympy.expand(raw), *x)
    return [(m, float(c)) for m, c in P.terms() if abs(c) > 0], k

def net_predict(eq, io, X):
    """Numeric forward pass of the exported network (raw units)."""
    ins, out, mu, sd = parse_io(io); k = len(ins)
    env = {n: (X[:, i] - mu[i]) / sd[i] for i, n in enumerate(ins)}
    env["sigmoid"] = lambda z: 1 / (1 + np.exp(-z))
    for line in eq.splitlines():
        if "=" not in line: continue
        lhs, rhs = [t.strip() for t in line.split("=", 1)]
        for n in re.findall(r"\bn\d+\b", rhs): env.setdefault(n, 0.0)
        env[lhs] = eval(rhs.replace("^", "**"), {"__builtins__": {}, "np": np}, env) * np.ones(len(X))
    return env[out] * sd[k] + mu[k]

def feats(X, monos): return np.column_stack([np.prod(X ** np.array(m), axis=1) for m in monos])

def to_expr(monos, coef, sig=None):
    x = [Symbol("x%d" % i) for i in range(len(monos[0]))] if monos else []
    tot = 0
    for m, c in zip(monos, coef):
        if c == 0: continue
        cc = float("%.*g" % (sig, c)) if sig else float(c)
        tot += Float(cc, 17) * sympy.Mul(*[xi ** e for xi, e in zip(x, m)])
    return tot

def stlsq(A, y, thr, w):
    c = np.linalg.lstsq(A, y, rcond=None)[0]
    for _ in range(10):
        small = np.abs(c) * w < thr
        c[small] = 0
        big = ~small
        if not big.any(): break
        c[big] = np.linalg.lstsq(A[:, big], y, rcond=None)[0]
    return c

def export(eq, io, train_csv, seed):
    r = expand_net(eq, io)
    if r is None: return dict(poly=0)
    terms, k = r
    tr = pd.read_csv(train_csv).values; X, y = tr[:, :-1], tr[:, -1]
    rng = np.random.RandomState(seed + 30); idx = rng.permutation(len(y)); nv = max(1, len(y) // 5)
    va, ft = idx[:nv], idx[nv:]
    monos = [m for m, _ in terms]; c0 = np.array([c for _, c in terms])
    A = feats(X, monos); vy = float(np.var(y)) or 1.0
    mse = lambda c, ii: float(np.mean((A[ii] @ c - y[ii]) ** 2))
    yn = net_predict(eq, io, X[va])
    ref = float(np.mean((yn - y[va]) ** 2)) if np.all(np.isfinite(yn)) else mse(c0, va)  # guard vs the actual network
    lim = ref + TOL * vy
    w = A[ft].std(axis=0); w[w == 0] = 1.0; sy = float(np.std(y[ft])) or 1.0
    cands = [(int(np.sum(c0 != 0)), "hsm-expanded", c0, None)] if mse(c0, va) <= lim else []
    for frac in (1e-6, 1e-4, 1e-3, 1e-2, 0.03, 0.1, 0.3):
        c = stlsq(A[ft], y[ft], frac * sy, w)
        if mse(c, va) <= lim: cands.append((int(np.sum(c != 0)), frac, c, frac))
    if not cands: return dict(poly=0, why="no polynomial candidate within tolerance of the network")
    nnz, how, c, frac = min(cands, key=lambda t: (t[0], 0 if t[3] is not None else 1))
    if frac is not None:  # refit chosen support on the full training split
        sup = c != 0; c = np.zeros_like(c0); c[sup] = np.linalg.lstsq(A[:, sup], y, rcond=None)[0]
    chosen_sig = None
    for sig in (6, 4, 3):
        cr = np.array([float("%.*g" % (sig, v)) if v else 0.0 for v in c])
        if mse(cr, va) <= lim: chosen_sig = sig
        else: break
    e = to_expr(monos, c, chosen_sig)
    return dict(poly=1, expr=str(e), n_terms_expanded=len(monos), n_terms=int(np.sum(c != 0)), selection=str(how),
                sigfigs=chosen_sig or 17, val_mse_ref=ref, val_lim=lim,
                size=sum(1 for _ in sympy.preorder_traversal(e)))
