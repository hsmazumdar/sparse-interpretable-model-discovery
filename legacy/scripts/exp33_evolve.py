"""Exp33: evolutionary population of small typed nets (design: results/Exp32_34_Design.md, Stage 2).
Genome = list of units (type, input mask[3][d]) with 2-5 distinct unit types from the Exp32 bank, + lr gene.
Inner loop per genome: short Adam training (Exp32 safeguards) -> unit pruning -> unit-TYPE pruning (drop a type whose
total read-out contribution < TYPE_TH of std(y), refit) -> weight pruning. Fitness on validation (20% of train only):
F = min(12, -log10 nmse)/12 - ALPHA*units - BETA*connections. GA: tournament 4, elitism 2, mutation (add/drop/swap type,
toggle connection, lr), crossover = union of random unit subsets of two parents. Wall-clock budget per task.
Final: top-K genomes refit on full train-minus-val with more steps, exported (Exp32 export + term-refit/STLSQ on the
additive terms + guarded rounding), best by validation NMSE of the exported formula plus complexity. Test never read."""
import time, math, random, numpy as np, torch, sympy as sp
import exp32_bigbank as B
torch.set_num_threads(1)
ALPHA, BETA, TYPE_TH = 0.02, 0.004, 1e-3
# Exp33 extra 3-input composites (z1*z2*f(z3)): one-level forms like x*y*sin(z) that a linear read-out cannot build.
EXTRA = {
 "pxsin": (3, lambda a, b, c, n: a * b * torch.sin(c), lambda a, b, c, n, d: a * b * sp.sin(c)),
 "pxcos": (3, lambda a, b, c, n: a * b * torch.cos(c), lambda a, b, c, n, d: a * b * sp.cos(c)),
 "pxexp": (3, lambda a, b, c, n: a * b * B.sexp(c), lambda a, b, c, n, d: a * b * sp.exp(c)),
 "pxinv": (3, lambda a, b, c, n: a * b * B.sinv(c * c), lambda a, b, c, n, d: a * b / c**2),
 "xpow": (2, lambda a, b, c, n: a * torch.exp(n * B.slog(b)), lambda a, b, c, n, d: a * (b if d[1] > 0 else sp.Abs(b))**n),
}
B.BANK.update(EXTRA)          # in-process only; scripts/exp32_bigbank.py file is unchanged
SMALL_TYPES = list(B.BANK)

def rand_unit(rng, d, t=None):
    t = t or rng.choice(SMALL_TYPES); ar = B.BANK[t][0]
    m = np.zeros((3, d)); 
    for k in range(ar):
        m[k] = (rng.rand(d) < 0.6); m[k, rng.randint(d)] = 1
    return (t, m)

def rand_genome(rng, d):
    nt = rng.randint(2, 6); types = list(rng.choice(SMALL_TYPES, nt, replace=False))
    units = [rand_unit(rng, d, t) for t in types]
    for _ in range(rng.randint(0, 3)): units.append(rand_unit(rng, d, types[rng.randint(nt)]))
    return dict(units=units, lr=float(10 ** rng.uniform(-2.7, -1.7)))

def ntypes(g): return len(set(u[0] for u in g["units"]))

def mutate(g, rng, d):
    u = [(t, m.copy()) for t, m in g["units"]]; lr = g["lr"]; op = rng.randint(6)
    types = sorted(set(t for t, _ in u))
    if op == 0 and len(types) < 5: u.append(rand_unit(rng, d, rng.choice([t for t in SMALL_TYPES if t not in types])))
    elif op == 1 and len(u) > 1: u.pop(rng.randint(len(u)))
    elif op == 2:
        i = rng.randint(len(u)); t2 = rng.choice(SMALL_TYPES); u[i] = rand_unit(rng, d, t2)
    elif op == 3:
        i = rng.randint(len(u)); t, m = u[i]; k = rng.randint(B.BANK[t][0]); j = rng.randint(d); m[k, j] = 1 - m[k, j]
        if m[k].sum() == 0: m[k, j] = 1
    elif op == 4 and len(u) < 8: u.append(rand_unit(rng, d, rng.choice(types)))
    else: lr = float(np.clip(lr * 10 ** rng.uniform(-0.3, 0.3), 2e-4, 3e-2))
    g2 = dict(units=u, lr=lr)
    while ntypes(g2) > 5: g2["units"].pop(rng.randint(len(g2["units"])))
    return g2

def crossover(a, b, rng):
    pa = [x for x in a["units"] if rng.rand() < 0.5] or [a["units"][0]]
    pb = [x for x in b["units"] if rng.rand() < 0.5] or [b["units"][0]]
    u = [(t, m.copy()) for t, m in pa + pb][:8]
    g = dict(units=u, lr=a["lr"] if rng.rand() < 0.5 else b["lr"])
    while ntypes(g) > 5: g["units"].pop(rng.randint(len(g["units"])))
    return g

def build(g, d, seed):
    rng = np.random.RandomState(seed)
    net = B.Net(d, [t for t, _ in g["units"]], 1, rng)
    # Net groups identical types; types list order preserved because copies=1
    net.wmask = torch.tensor(np.stack([m for _, m in g["units"]]), dtype=torch.float32)
    return net

def prune_types(net, Xt, yt, Xv, yv, base):
    """drop whole unit types whose summed |a_k|*std(u_k) < TYPE_TH*std(y) (std y = 1 internally), refit; guarded."""
    vy = float(np.var(yv)) or 1.0
    while True:
        Ht, Hv = B.readout(net, Xt, yt, Xv, yv); a = net.a.detach().numpy()
        contrib = {}
        for u in np.where(net.active)[0]: contrib[net.types[u]] = contrib.get(net.types[u], 0) + abs(a[u]) * float(np.std(Ht[:, u]))
        if len(contrib) <= 1: return base
        t, c = min(contrib.items(), key=lambda kv: kv[1])
        act = net.active.copy()
        for u in np.where(act)[0]:
            if net.types[u] == t: act[u] = False
        s, _ = B.lsq(Ht, yt, act)
        if s is None: return base
        r = np.column_stack([Hv[:, act], np.ones(len(yv))]) @ s - yv; l = float(np.mean(r * r)) / vy
        if c < TYPE_TH or l <= max(1.05 * base, base + 1e-6) or l < 1e-10:
            net.active = act
            with torch.no_grad():
                net.a.zero_(); net.a[torch.tensor(np.where(act)[0], dtype=torch.long)] = torch.tensor(s[:-1], dtype=torch.float32); net.c.fill_(float(s[-1]))
            base = min(base, l) if l < 1e300 else base
        else: return base

def inner(g, d, Xt, yt, Xv, yv, seed, steps):
    net = build(g, d, seed)
    B.train(net, Xt, yt, steps, lr=g["lr"], l1=1e-3)
    ytn = yt.numpy().astype(float)
    l = B.prune_units(net, Xt, ytn, Xv, yv)
    B.train(net, Xt, yt, steps // 4, lr=g["lr"], l1=0.0)
    l = B.prune_units(net, Xt, ytn, Xv, yv)
    l = prune_types(net, Xt, ytn, Xv, yv, l)
    l = B.prune_weights(net, Xt, ytn, Xv, yv, l)
    units = int(net.active.sum())
    conns = int(sum(float(net.wmask[u, :B.BANK[net.types[u]][0]].sum()) for u in np.where(net.active)[0]))
    l = l if math.isfinite(l) else 1e300
    F = min(12.0, -math.log10(max(l, 1e-12))) / 12 - ALPHA * units - BETA * conns
    # surviving genome (pruned) is written back (Lamarckian): keeps search on small structures
    g2 = dict(units=[(net.types[u], net.wmask[u].numpy().copy()) for u in np.where(net.active)[0]], lr=g["lr"])
    if not g2["units"]: g2 = g
    return F, l, net, g2

def term_refit(expr, xs, Xtr, ytr, Xv, yv):
    """Exp30-style: split expanded formula into additive terms, refit their linear coefficients (+const) on train,
    STLSQ-drop small terms; guarded on validation."""
    try:
        e = B.with_timeout(lambda: sp.expand(expr), 10, None)
        if e is None: return None
        terms = []
        for t in sp.Add.make_args(e):
            c, r = t.as_coeff_Mul()
            if r.free_symbols: terms.append(r)
        terms = list(dict.fromkeys(terms))
        if not terms or len(terms) > 40: return None
        f = [sp.lambdify(xs, t, "numpy") for t in terms]
        th = lambda X: np.column_stack([np.asarray(fi(*[X[:, i] for i in range(X.shape[1])]), float) * np.ones(len(X)) for fi in f] + [np.ones(len(X))])
        A, Av = th(Xtr), th(Xv)
        if not (np.all(np.isfinite(A)) and np.all(np.isfinite(Av))): return None
        best = None
        for frac in (0, 1e-6, 1e-4, 1e-3, 1e-2):
            act = np.ones(A.shape[1], bool)
            for _ in range(10):
                c = np.zeros(A.shape[1]); c[act] = np.linalg.lstsq(A[:, act], ytr, rcond=None)[0]
                sc = np.abs(c) * (np.std(A, 0) + (np.arange(A.shape[1]) == A.shape[1] - 1))
                new = act & (sc >= frac * (np.std(ytr) or 1))
                new[-1] = True
                if (new == act).all(): break
                act = new
            v = B.nmse(Av @ c, yv); key = (v, int(act.sum()))
            if best is None or v <= max(1.05 * best[0][0], best[0][0] + 1e-10): best = (key, c.copy()) if best is None or act.sum() <= np.sum(best[1] != 0) or v < best[0][0] else best
        c = best[1]
        return sum(sp.Float(float(ci), 15) * t for ci, t in zip(c[:-1], terms) if ci != 0) + sp.Float(float(c[-1]), 15)
    except Exception:
        return None

def snap_pi(e, tol=2e-3):
    rep = {}
    for f in e.atoms(sp.Float):
        v = float(f); k = round(v / (math.pi / 2))
        if k != 0 and abs(v - k * math.pi / 2) < tol: rep[f] = k * sp.pi / 2
        elif abs(v) < 1e-4: rep[f] = sp.Integer(0)
    return e.xreplace(rep)

def export_best(net, mu, sd, ym, ys, Xfit, yfit, Xv, yv):
    e0, xs, base = B.export(net, mu, sd, ym, ys, Xfit, Xv, yv)
    cands = [e0]
    tr = term_refit(e0, xs, Xfit, yfit, Xv, yv) if sp.count_ops(e0) <= 300 else None
    if tr is not None:
        cands.append(tr)
        for sig in (6, 4, 3):
            cands += [B.snap(B.round_sig(tr, sig)), B.round_sig(tr, sig)]
    cands = [c for c in cands if sp.count_ops(c) <= 150] or [e0]
    cands = sorted(cands, key=sp.count_ops)[:4]
    more = []
    for c in cands:
        c2 = B.snap(snap_pi(c))
        c3 = B.with_timeout(lambda: sp.simplify(c2), 10, c2)
        more += [c2, c3]
    cands += more
    vs = [B.nmse(B.evaluate(c, xs, Xv), yv) for c in cands]
    ref = min(vs); tol = max(1.5 * ref, ref + 1e-7)
    ok = [(B.complexity(c) if hasattr(B, "complexity") else sum(1 for _ in sp.preorder_traversal(c)), i) for i, c in enumerate(cands) if vs[i] <= tol]
    _, i = min(ok)
    return cands[i], xs, vs[i]

def fit(Xtr, ytr, seed, budget=40.0, pop=16, nsub=400, steps=250, final_steps=1200, topk=3, log=None):
    t0 = time.time(); rng = np.random.RandomState(seed); d = Xtr.shape[1]
    idx = rng.permutation(len(ytr)); nv = max(1, len(ytr) // 5); va, tr = idx[:nv], idx[nv:]
    mu = Xtr[tr].mean(0); sd = Xtr[tr].std(0); sd[sd == 0] = 1; ym = float(ytr[tr].mean()); ys = float(ytr[tr].std()) or 1.0
    S = lambda X: torch.tensor((X - mu) / sd, dtype=torch.float32)
    sub = tr[:nsub]; vsub = va[:max(100, nsub // 4)]
    Xs, ysb = S(Xtr[sub]), torch.tensor((ytr[sub] - ym) / ys, dtype=torch.float32); Xvs, yvs = S(Xtr[vsub]), (ytr[vsub] - ym) / ys
    # gen 0: a sweep that covers every bank type once (pairs of types), then random genomes
    perm = list(rng.permutation(SMALL_TYPES)); P = []
    for i in range(0, len(perm), 2):
        P.append(dict(units=[rand_unit(rng, d, t) for t in perm[i:i + 2]], lr=float(10 ** rng.uniform(-2.5, -1.8))))
    P += [rand_genome(rng, d) for _ in range(max(0, pop - len(P)))]
    scored = []; hist = []; gen = 0; evals = 0
    def ev(g):
        nonlocal evals; evals += 1
        F, l, net, g2 = inner(g, d, Xs, ysb, Xvs, yvs, int(rng.randint(1 << 30)), steps); return (F, l, g2)
    phase_end = t0 + 0.75 * budget
    cur = []
    for g in P:
        if time.time() > phase_end and len(cur) >= 4: break
        cur.append(ev(g))
    while time.time() < phase_end or gen == 0:
        gen += 1; cur.sort(key=lambda r: -r[0]); hist.append(dict(gen=gen, bestF=cur[0][0], best_nmse=cur[0][1], evals=evals))
        if cur[0][1] < 1e-10 and len(cur[0][2]["units"]) <= 2: break
        nxt = cur[:2]
        while len(nxt) < pop and time.time() < phase_end:
            tour = lambda: max(random.Random(int(rng.randint(1 << 30))).sample(cur, min(4, len(cur))), key=lambda r: r[0])[2]
            child = crossover(tour(), tour(), rng) if rng.rand() < 0.4 else tour()
            child = mutate(child, rng, d)
            nxt.append(ev(child))
        cur = nxt
    cur.sort(key=lambda r: -r[0])
    # final: distinct top-K genomes refit on full training part, exported, judged on validation
    Xt, yt = S(Xtr[tr]), torch.tensor((ytr[tr] - ym) / ys, dtype=torch.float32); Xv, yvn = S(Xtr[va]), (ytr[va] - ym) / ys
    seen = set(); fin = []
    for F, l, g in cur:
        sig = tuple(sorted((t, m.tobytes()) for t, m in g["units"]))
        if sig in seen: continue
        seen.add(sig)
        if len(fin) >= topk or (fin and time.time() - t0 > 1.6 * budget): break
        try:
            Fx, lx, net, _ = inner(g, d, Xt, yt, Xv, yvn, seed, final_steps if len(tr) < 3000 else final_steps // 2)
            expr, xs, vn = export_best(net, mu, sd, ym, ys, Xtr[tr], ytr[tr], Xtr[va], ytr[va])
            cx = sum(1 for _ in sp.preorder_traversal(expr))
            fin.append(((min(12, -math.log10(max(vn, 1e-12))) / 12 - BETA * cx), expr, xs, vn, [net.types[u] for u in np.where(net.active)[0]], cx))
        except Exception as ex:
            continue
    fin.sort(key=lambda r: -r[0]); b = fin[0]
    return dict(expr=str(b[1]), sympy=b[1], xs=b[2], size=b[5], val_nmse=b[3], units=b[4], gens=gen, evals=evals,
                hist=hist[-5:], fit_s=time.time() - t0)
