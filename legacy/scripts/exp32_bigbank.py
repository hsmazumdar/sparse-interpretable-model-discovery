"""Exp32: HSM-bigbank. One overpopulated single-hidden-layer net with a 28-type smooth unit bank, gradient safeguards,
greedy pruning to the smallest stable size (validation = 20% of train only), and sympy export with guarded rounding.
Python/torch prototype of the design in results/Exp32_34_Design.md (the C# HSM is unchanged).
fit(Xtr, ytr, seed, types=None, copies=3, restarts=2, steps=1500) -> dict(expr, size, val_nmse, info)"""
import math, time, signal, numpy as np, torch, sympy as sp
torch.set_num_threads(1)
EPS = 1e-6; ZC = 20.0; UC = 1e4

def _cl(z): return torch.clamp(z, -ZC, ZC)
def sinv(z): return z / (z * z + EPS)
def slog(z): return torch.log(torch.sqrt(z * z + EPS))
def ssqrt(z): return torch.sqrt(torch.sqrt(z * z + EPS))
def sexp(z): return torch.exp(torch.clamp(z, -10, 10))
# name: (arity, torch fn(z1,z2,z3,n), sympy fn(z1,z2,z3,n,dom) ) ; dom[i]=sign of z_i on train (+1/-1/0 mixed)
def _slog(z, s): return sp.log(z) if s > 0 else (sp.log(-z) if s < 0 else sp.log(sp.Abs(z)))
def _ssqrt(z, s): return sp.sqrt(z) if s > 0 else (sp.sqrt(-z) if s < 0 else sp.sqrt(sp.Abs(z)))
BANK = {
 "id": (1, lambda a, b, c, n: a, lambda a, b, c, n, d: a),
 "sq": (1, lambda a, b, c, n: a * a, lambda a, b, c, n, d: a**2),
 "cube": (1, lambda a, b, c, n: a**3, lambda a, b, c, n, d: a**3),
 "pow": (1, lambda a, b, c, n: torch.exp(n * slog(a)), lambda a, b, c, n, d: (a if d[0] > 0 else sp.Abs(a))**n),
 "inv": (1, lambda a, b, c, n: sinv(a), lambda a, b, c, n, d: 1 / a),
 "sqrt": (1, lambda a, b, c, n: ssqrt(a), lambda a, b, c, n, d: _ssqrt(a, d[0])),
 "log": (1, lambda a, b, c, n: slog(a), lambda a, b, c, n, d: _slog(a, d[0])),
 "exp": (1, lambda a, b, c, n: sexp(a), lambda a, b, c, n, d: sp.exp(a)),
 "sin": (1, lambda a, b, c, n: torch.sin(a), lambda a, b, c, n, d: sp.sin(a)),
 "cos": (1, lambda a, b, c, n: torch.cos(a), lambda a, b, c, n, d: sp.cos(a)),
 "tanh": (1, lambda a, b, c, n: torch.tanh(a), lambda a, b, c, n, d: sp.tanh(a)),
 "sigmoid": (1, lambda a, b, c, n: torch.sigmoid(a), lambda a, b, c, n, d: 1 / (1 + sp.exp(-a))),
 "gauss": (1, lambda a, b, c, n: torch.exp(-a * a), lambda a, b, c, n, d: sp.exp(-a**2)),
 "softplus": (1, lambda a, b, c, n: torch.nn.functional.softplus(a), lambda a, b, c, n, d: sp.log(1 + sp.exp(a))),
 "sabs": (1, lambda a, b, c, n: torch.sqrt(a * a + EPS), lambda a, b, c, n, d: sp.Abs(a)),
 "atan": (1, lambda a, b, c, n: torch.atan(a), lambda a, b, c, n, d: sp.atan(a)),
 "sin2": (1, lambda a, b, c, n: torch.sin(a)**2, lambda a, b, c, n, d: sp.sin(a)**2),
 "prod": (2, lambda a, b, c, n: a * b, lambda a, b, c, n, d: a * b),
 "div": (2, lambda a, b, c, n: a * sinv(b), lambda a, b, c, n, d: a / b),
 "xsin": (2, lambda a, b, c, n: a * torch.sin(b), lambda a, b, c, n, d: a * sp.sin(b)),
 "xcos": (2, lambda a, b, c, n: a * torch.cos(b), lambda a, b, c, n, d: a * sp.cos(b)),
 "xexp": (2, lambda a, b, c, n: a * sexp(b), lambda a, b, c, n, d: a * sp.exp(b)),
 "xlog": (2, lambda a, b, c, n: a * slog(b), lambda a, b, c, n, d: a * _slog(b, d[1])),
 "xsqrt": (2, lambda a, b, c, n: a * ssqrt(b), lambda a, b, c, n, d: a * _ssqrt(b, d[1])),
 "xgauss": (2, lambda a, b, c, n: a * torch.exp(-b * b), lambda a, b, c, n, d: a * sp.exp(-b**2)),
 "sqz": (2, lambda a, b, c, n: a * a * b, lambda a, b, c, n, d: a**2 * b),
 "prod3": (3, lambda a, b, c, n: a * b * c, lambda a, b, c, n, d: a * b * c),
 "divpp": (3, lambda a, b, c, n: a * sinv(b * c), lambda a, b, c, n, d: a / (b * c)),
 "divp": (3, lambda a, b, c, n: a * b * sinv(c), lambda a, b, c, n, d: a * b / c),
}
TYPES = list(BANK)

class Net:
    def __init__(self, d, types, copies, rng):
        self.types = [t for t in types for _ in range(copies)]; U = len(self.types); self.d = d
        g = torch.Generator().manual_seed(int(rng.randint(1 << 30)))
        self.W = (torch.randn(U, 3, d, generator=g) * 0.7).requires_grad_()
        self.B = (torch.randn(U, 3, generator=g) * 0.3 + torch.tensor([0.0, 0.0, 0.0])).requires_grad_()
        self.n = (torch.rand(U, generator=g) * 2 + 0.5).requires_grad_()
        self.a = torch.zeros(U).requires_grad_(); self.c = torch.zeros(1).requires_grad_()
        self.active = np.ones(U, bool); self.wmask = torch.ones(U, 3, d)
        self.idx = {t: [i for i, s in enumerate(self.types) if s == t] for t in set(self.types)}
    def params(self): return [self.W, self.B, self.n, self.a, self.c]
    def hidden(self, X, W=None):
        W = (self.W if W is None else W) * self.wmask
        Z = _cl(torch.einsum("ukd,nd->nuk", W, X) + self.B)
        H = torch.zeros(X.shape[0], len(self.types))
        cols = []
        for t, ix in self.idx.items():
            ix_t = torch.tensor(ix); z = Z[:, ix_t, :]
            u = BANK[t][1](z[..., 0], z[..., 1], z[..., 2], torch.clamp(self.n[ix_t], -3, 3))
            cols.append((ix_t, u))
        for ix_t, u in cols: H = H.index_copy(1, ix_t, u)
        H = torch.clamp(torch.nan_to_num(H, nan=0.0, posinf=UC, neginf=-UC), -UC, UC)
        return H * torch.tensor(self.active, dtype=H.dtype)
    def forward(self, X): return self.hidden(X) @ self.a + self.c

def lsq(H, y, act):
    A = np.column_stack([H[:, act], np.ones(len(y))])
    try: s = np.linalg.lstsq(A.T @ A + 1e-8 * np.eye(A.shape[1]), A.T @ y, rcond=None)[0]
    except Exception: return None, 1e300
    r = A @ s - y; return s, float(np.mean(r * r))

def train(net, X, y, steps, lr=3e-3, l1=1e-3):
    opt = torch.optim.Adam(net.params(), lr=lr)
    for t in range(steps):
        opt.zero_grad()
        pred = net.forward(X); loss = torch.mean((pred - y)**2) + l1 * min(1.0, 2 * t / steps) * net.a.abs().sum()
        if not torch.isfinite(loss): 
            for g in opt.param_groups: g["lr"] *= 0.5
            continue
        loss.backward()
        for p in net.params():
            if p.grad is not None: p.grad.nan_to_num_(0.0)
        torch.nn.utils.clip_grad_norm_(net.params(), 1.0)
        for p in net.params():  # per-parameter step clip 0.1 (Exp27)
            if p.grad is not None: p.grad.clamp_(-0.1 / lr, 0.1 / lr)
        opt.step()

def readout(net, Xt, yt, Xv, yv):
    with torch.no_grad(): Ht = net.hidden(Xt).numpy().astype(float); Hv = net.hidden(Xv).numpy().astype(float)
    return Ht, Hv

def prune_units(net, Xt, yt, Xv, yv):
    Ht, Hv = readout(net, Xt, yt, Xv, yv); vy = float(np.var(yv)) or 1.0
    def vloss(act):
        s, _ = lsq(Ht, yt, act)
        if s is None: return 1e300
        r = np.column_stack([Hv[:, act], np.ones(len(yv))]) @ s - yv; m = float(np.mean(r * r)) / vy
        return m if math.isfinite(m) else 1e300
    act = net.active.copy(); best = vloss(act)
    while act.sum() > 0:
        cands = []
        for i in np.where(act)[0]:
            a2 = act.copy(); a2[i] = False; cands.append((vloss(a2), i))
        l, i = min(cands)
        if l <= max(1.05 * best, best + 1e-6) or l < 1e-10:
            act[i] = False; best = min(best, l)
        else: break
    net.active = act
    s, _ = lsq(Ht, yt, act)
    with torch.no_grad():
        net.a.zero_(); net.a[torch.tensor(np.where(act)[0], dtype=torch.long)] = torch.tensor(s[:-1], dtype=torch.float32); net.c.fill_(float(s[-1]))
    return vloss(act)

def prune_weights(net, Xt, yt, Xv, yv, base):
    vy = float(np.var(yv)) or 1.0
    def vl():
        Ht, Hv = readout(net, Xt, yt, Xv, yv); s, _ = lsq(Ht, yt, net.active)
        if s is None: return 1e300, None
        r = np.column_stack([Hv[:, net.active], np.ones(len(yv))]) @ s - yv; return float(np.mean(r * r)) / vy, s
    W = net.W.detach() * net.wmask
    order = sorted(((abs(float(W[u, k, j])), u, k, j) for u in np.where(net.active)[0] for k in range(BANK[net.types[u]][0])
                    for j in range(net.d) if net.wmask[u, k, j] > 0))
    for _, u, k, j in order:
        net.wmask[u, k, j] = 0; l, _ = vl()
        if l <= max(1.05 * base, base + 1e-6) or l < 1e-10: base = min(base, l)
        else: net.wmask[u, k, j] = 1
    l, s = vl()
    with torch.no_grad():
        net.a.zero_(); net.a[torch.tensor(np.where(net.active)[0], dtype=torch.long)] = torch.tensor(s[:-1], dtype=torch.float32); net.c.fill_(float(s[-1]))
    return l

class TO(Exception): pass
def _alarm(*a): raise TO()
def with_timeout(f, sec, default):
    old = signal.signal(signal.SIGALRM, _alarm); signal.alarm(sec)
    try: return f()
    except TO: return default
    except Exception: return default
    finally: signal.alarm(0); signal.signal(signal.SIGALRM, old)

def round_sig(e, sig):
    return e.xreplace({f: sp.Float(float(f"{float(f):.{sig}g}"), 15) for f in e.atoms(sp.Float)})

def snap(e, rel=1e-3):
    rep = {}
    for f in e.atoms(sp.Float):
        v = float(f)
        for den in (1, 2, 3, 4):
            r = round(v * den) / den
            if r != 0 and abs(v - r) <= rel * max(1, abs(r)): rep[f] = sp.Rational(int(round(v * den)), den); break
            if r == 0 and abs(v) < 1e-9: rep[f] = sp.Integer(0); break
    return e.xreplace(rep)

def to_sympy(net, mu, sd, ym, ys, Xtr_raw):
    xs = sp.symbols(["x%d" % i for i in range(net.d)])
    W = (net.W.detach() * net.wmask).double().numpy(); B = net.B.detach().double().numpy(); a = net.a.detach().double().numpy()
    expr = sp.Float(float(net.c.detach()) * ys + ym, 15)
    for u in np.where(net.active)[0]:
        t = net.types[u]; ar = BANK[t][0]; zs = []; dom = []
        for k in range(3):
            w = W[u, k] / sd; b = B[u, k] - float(np.sum(W[u, k] * mu / sd))
            zs.append(sum(sp.Float(float(w[j]), 15) * xs[j] for j in range(net.d) if w[j] != 0) + sp.Float(b, 15))
            zv = Xtr_raw @ w + b; dom.append(1 if np.all(zv > 0) else (-1 if np.all(zv < 0) else 0))
        n = float(np.clip(net.n.detach()[u], -3, 3)); n_s = sp.Rational(round(n * 2), 2) if abs(n * 2 - round(n * 2)) < 0.05 else sp.Float(n, 15)
        expr += sp.Float(float(a[u]) * ys, 15) * BANK[t][2](zs[0], zs[1], zs[2], n_s, dom)
    return expr, xs

def evaluate(expr, xs, X):
    try:
        f = sp.lambdify(xs, expr, "numpy")
        with np.errstate(all="ignore"): v = np.asarray(f(*[X[:, i] for i in range(X.shape[1])]), float) * np.ones(len(X))
        return v
    except Exception: return np.full(len(X), np.nan)

def nmse(p, y):
    if not np.all(np.isfinite(p)): return 1e300
    return float(np.mean((p - y)**2) / (np.var(y) or 1.0))

def export(net, mu, sd, ym, ys, Xtr, Xv, yv):
    e0, xs = to_sympy(net, mu, sd, ym, ys, Xtr); base = nmse(evaluate(e0, xs, Xv), yv)
    best = e0; tol = max(1.5 * base, base + 1e-9)
    for sig in (6, 4, 3):
        for cand in (snap(round_sig(e0, sig)), round_sig(e0, sig)):
            if nmse(evaluate(cand, xs, Xv), yv) <= tol: best = cand; break
    simp = with_timeout(lambda: sp.simplify(best), 20, best)
    if nmse(evaluate(simp, xs, Xv), yv) <= tol: best = simp
    return best, xs, base

def fit(Xtr, ytr, seed, types=None, copies=3, restarts=2, steps=1500, log=None):
    t0 = time.time(); types = types or TYPES; rng = np.random.RandomState(seed)
    idx = rng.permutation(len(ytr)); nv = max(1, len(ytr) // 5); va, tr = idx[:nv], idx[nv:]
    mu = Xtr[tr].mean(0); sd = Xtr[tr].std(0); sd[sd == 0] = 1; ym = float(ytr[tr].mean()); ys = float(ytr[tr].std()) or 1.0
    S = lambda X: torch.tensor((X - mu) / sd, dtype=torch.float32)
    Xt, Xv = S(Xtr[tr]), S(Xtr[va]); yt = torch.tensor((ytr[tr] - ym) / ys, dtype=torch.float32); yvs = (ytr[va] - ym) / ys
    best = None; trials = []
    for r in range(restarts):
        torch.manual_seed(seed * 7 + r)
        net = Net(Xtr.shape[1], types, copies, rng)
        train(net, Xt, yt, steps)
        l1 = prune_units(net, Xt, yt.numpy().astype(float), Xv, yvs)
        train(net, Xt, yt, steps // 5, l1=0.0)   # fine-tune survivors
        l2 = prune_units(net, Xt, yt.numpy().astype(float), Xv, yvs)
        l3 = prune_weights(net, Xt, yt.numpy().astype(float), Xv, yvs, l2)
        size = int(net.active.sum()); trials.append(dict(restart=r, val_nmse=l3, units=size))
        key = (0 if l3 < 1e-6 else 1, l3 if l3 >= 1e-6 else 0, size, l3)
        if best is None or key < best[0]: best = (key, net, l3)
        if l3 < 1e-10 and size <= 3: break
    net = best[1]
    expr, xs, vbase = export(net, mu, sd, ym, ys, Xtr, Xtr[va], ytr[va])
    surv = [net.types[u] for u in np.where(net.active)[0]]
    nconn = int(sum(float(net.wmask[u, :BANK[net.types[u]][0]].sum()) for u in np.where(net.active)[0]))
    return dict(expr=str(expr), sympy=expr, xs=xs, size=nconn + len(surv), val_nmse=best[2], units=surv, trials=trials, fit_s=time.time() - t0)
