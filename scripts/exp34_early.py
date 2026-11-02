"""Exp34: Exp33 GA + experience-weighted early exit with seed retrials (design: results/Exp32_34_Design.md, Stage 3;
user refinement: before a kill, retry K seeds, K by error-curve class).
Inner loop: probe training in chunks, record train MSE curve; after PROBE_CHUNKS chunks classify the curve as
fast | slow | plateau | noisy | divergent. fast/slow -> continue. Others -> if the curve is not competitive (loss > KILL_X x
best probe loss seen in this task) retry with K fresh seeds (K_BASE[class] weighted by experience P(success|class,mix));
a retrial that turns fast/slow or competitive is continued; otherwise the candidate is killed (no pruning, F=-1).
Experience table (JSON, file-locked, shared across tasks/workers): key class|mix -> [n, successes]; success = final
val NMSE < 1e-3. Also mix -> [n, successes] used to seed later populations with good mixes.
Population 24, 3 immigrants/gen, mutation-rate adaptation (1..3 mutations when stalled), HSM-like individual
(id, sq, prod, sigmoid = HSM's unit types) in every generation-0 population. E34_EE=0 disables early exit (ablation)."""
import os, json, time, math, fcntl, random, numpy as np, torch
import exp33_evolve as E
B = E.B
EE = os.environ.get("E34_EE", "1") != "0"
EXP = os.environ.get("E34_EXP", "/workspace/pruning_merge/repo/results/Exp34_EarlyExit/experience.json")
K_BASE = {"divergent": 1, "plateau": 2, "noisy": 3}
PROBE_CHUNKS, NCHUNK, KILL_X = 4, 10, 10.0
STATS = None

def mixkey(g): return "+".join(sorted(set(t for t, _ in g["units"])))

class Exp:
    def __init__(s, path): s.path = path; s.d = {"cls": {}, "mix": {}}; s.load()
    def load(s):
        try:
            with open(s.path) as f: fcntl.flock(f, fcntl.LOCK_SH); s.d = json.load(f)
        except Exception: pass
    def p(s, tab, k):
        n, w = s.d[tab].get(k, [0, 0]); return (w + 1.0) / (n + 2.0), n
    def add(s, tab, k, ok, buf): buf.append((tab, k, int(ok)))
    def flush(s, buf):
        if not buf: return
        fd = os.open(s.path, os.O_RDWR | os.O_CREAT)
        with os.fdopen(fd, "r+") as f:
            fcntl.flock(f, fcntl.LOCK_EX)
            try: d = json.load(f)
            except Exception: d = {"cls": {}, "mix": {}}
            for tab, k, ok in buf:
                v = d.setdefault(tab, {}).setdefault(k, [0, 0]); v[0] += 1; v[1] += ok
            f.seek(0); f.truncate(); json.dump(d, f); f.flush()
        s.d = d; buf.clear()

def classify(c):
    if not all(math.isfinite(x) for x in c) or c[-1] > 1.5 * c[0]: return "divergent"
    lc = np.log10(np.maximum(np.array(c), 1e-14)); dl = np.diff(lc); drop = lc[0] - lc[-1]
    if len(dl) >= 2 and np.sum(dl > 0.02) >= 1 and np.std(dl) > 0.15: return "noisy"
    if drop > 0.7: return "fast"
    if drop > 0.05: return "slow"
    return "plateau"

def probe(net, X, y, lr, steps, chunks):
    """Adam training in chunks with persistent optimiser; returns (opt, curve of train MSE after each chunk)."""
    opt = torch.optim.Adam(net.params(), lr=lr); cur = []; per = max(1, steps // NCHUNK)
    return opt, run_chunks(net, opt, X, y, lr, per, chunks, 0, steps, cur)

def run_chunks(net, opt, X, y, lr, per, chunks, t0, steps, cur, l1=1e-3):
    t = t0
    for _ in range(chunks):
        for _ in range(per):
            opt.zero_grad(); pred = net.forward(X)
            loss = torch.mean((pred - y)**2) + l1 * min(1.0, 2 * t / steps) * net.a.abs().sum(); t += 1
            if not torch.isfinite(loss):
                for g in opt.param_groups: g["lr"] *= 0.5
                continue
            loss.backward()
            for p in net.params():
                if p.grad is not None: p.grad.nan_to_num_(0.0)
            torch.nn.utils.clip_grad_norm_(net.params(), 1.0)
            for p in net.params():
                if p.grad is not None: p.grad.clamp_(-0.1 / lr, 0.1 / lr)
            opt.step()
        with torch.no_grad(): m = float(torch.mean((net.forward(X) - y)**2))
        cur.append(m if math.isfinite(m) else float("inf"))
    return cur

def finish(net, opt, g, Xt, yt, Xv, yv, steps, cur):
    per = max(1, steps // NCHUNK)
    run_chunks(net, opt, Xt, yt, g["lr"], per, NCHUNK - len(cur), len(cur) * per, steps, cur)
    ytn = yt.numpy().astype(float)
    l = B.prune_units(net, Xt, ytn, Xv, yv)
    B.train(net, Xt, yt, steps // 4, lr=g["lr"], l1=0.0)
    l = B.prune_units(net, Xt, ytn, Xv, yv)
    l = E.prune_types(net, Xt, ytn, Xv, yv, l)
    l = B.prune_weights(net, Xt, ytn, Xv, yv, l)
    units = int(net.active.sum())
    conns = int(sum(float(net.wmask[u, :B.BANK[net.types[u]][0]].sum()) for u in np.where(net.active)[0]))
    l = l if math.isfinite(l) else 1e300
    F = min(12.0, -math.log10(max(l, 1e-12))) / 12 - E.ALPHA * units - E.BETA * conns
    g2 = dict(units=[(net.types[u], net.wmask[u].numpy().copy()) for u in np.where(net.active)[0]], lr=g["lr"])
    if not g2["units"]: g2 = g
    return F, l, net, g2

def inner_ee(g, d, Xt, yt, Xv, yv, seed, steps, ctx):
    S = ctx["stats"]; xp = ctx["exp"]; mk = mixkey(g)
    net = E.build(g, d, seed); opt, cur = probe(net, Xt, yt, g["lr"], steps, PROBE_CHUNKS)
    cls = classify(cur); S["class"][cls] = S["class"].get(cls, 0) + 1
    best = ctx["best_probe"]; competitive = cur[-1] <= KILL_X * best
    ctx["best_probe"] = min(best, cur[-1]) if math.isfinite(cur[-1]) else best
    if EE and cls in K_BASE and not competitive:
        P, n = xp.p("cls", cls + "|" + mk)
        K = K_BASE[cls] if n < 3 else int(np.clip(round(K_BASE[cls] * (0.5 + 1.5 * P / 0.5) / 2), 1, 5))
        if cls == "noisy" and n < 3: K = 3 + (ctx["rng"].rand() < 0.5)
        alive = None
        for k in range(K):
            S["retrials"] += 1
            n2 = E.build(g, d, seed + 7919 * (k + 1)); o2, c2 = probe(n2, Xt, yt, g["lr"], steps, PROBE_CHUNKS)
            cl2 = classify(c2)
            if cl2 in ("fast", "slow") or c2[-1] <= KILL_X * ctx["best_probe"]:
                alive = (n2, o2, c2); S["rescued"] += 1; break
        if alive is None:
            S["kills"][cls] = S["kills"].get(cls, 0) + 1
            xp.add("cls", cls + "|" + mk, 0, ctx["buf"])
            return -1.0, 1e300, net, g
        net, opt, cur = alive
    F, l, net, g2 = finish(net, opt, g, Xt, yt, Xv, yv, steps, cur)
    ok = l < 1e-3
    xp.add("cls", cls + "|" + mk, ok, ctx["buf"]); xp.add("mix", mixkey(g2), ok, ctx["buf"])
    return F, l, net, g2

HSM_TYPES = ["id", "sq", "prod", "sigmoid"]

def fit(Xtr, ytr, seed, budget=150.0, pop=24, nsub=400, steps=250, final_steps=1200, topk=3, immig=3):
    t0 = time.time(); rng = np.random.RandomState(seed); d = Xtr.shape[1]
    idx = rng.permutation(len(ytr)); nv = max(1, len(ytr) // 5); va, tr = idx[:nv], idx[nv:]
    mu = Xtr[tr].mean(0); sd = Xtr[tr].std(0); sd[sd == 0] = 1; ym = float(ytr[tr].mean()); ys = float(ytr[tr].std()) or 1.0
    Sx = lambda X: torch.tensor((X - mu) / sd, dtype=torch.float32)
    sub = tr[:nsub]; vsub = va[:max(100, nsub // 4)]
    Xs, ysb = Sx(Xtr[sub]), torch.tensor((ytr[sub] - ym) / ys, dtype=torch.float32); Xvs, yvs = Sx(Xtr[vsub]), (ytr[vsub] - ym) / ys
    xp = Exp(EXP)
    ctx = dict(stats=dict(**{"class": {}, "kills": {}}, retrials=0, rescued=0), exp=xp, buf=[], best_probe=float("inf"), rng=rng)
    # gen 0: HSM-like individual (x2 copies of each HSM type), type-pair sweep, experience-seeded mixes, random
    P = [dict(units=[E.rand_unit(rng, d, t) for t in HSM_TYPES for _ in range(2)], lr=10 ** -2.2)]
    good = sorted(((xp.p("mix", k)[0], k) for k, v in xp.d.get("mix", {}).items() if v[0] >= 2), reverse=True)[:4]
    for _, k in good:
        ts = [t for t in k.split("+") if t in B.BANK]
        if ts: P.append(dict(units=[E.rand_unit(rng, d, t) for t in ts], lr=float(10 ** rng.uniform(-2.5, -1.8))))
    perm = list(rng.permutation(E.SMALL_TYPES))
    for i in range(0, len(perm), 2):
        P.append(dict(units=[E.rand_unit(rng, d, t) for t in perm[i:i + 2]], lr=float(10 ** rng.uniform(-2.5, -1.8))))
    P += [E.rand_genome(rng, d) for _ in range(max(0, pop - len(P)))]
    hist = []; gen = 0; evals = 0; stall = 0; nmut = 1; bestF = -9
    def ev(g):
        nonlocal evals; evals += 1
        F, l, net, g2 = inner_ee(g, d, Xs, ysb, Xvs, yvs, int(rng.randint(1 << 30)), steps, ctx); return (F, l, g2)
    phase_end = t0 + 0.75 * budget; cur = []
    for g in P:
        if time.time() > phase_end and len(cur) >= 4: break
        cur.append(ev(g))
    while time.time() < phase_end or gen == 0:
        gen += 1; cur.sort(key=lambda r: -r[0]); hist.append(dict(gen=gen, bestF=cur[0][0], best_nmse=cur[0][1], evals=evals, nmut=nmut))
        xp.flush(ctx["buf"])
        if cur[0][1] < 1e-10 and len(cur[0][2]["units"]) <= 2: break
        if cur[0][0] > bestF + 1e-4: bestF = cur[0][0]; stall = 0; nmut = 1
        else: stall += 1; nmut = min(3, 1 + stall // 2)
        live = [r for r in cur if r[0] > -1] or cur
        nxt = cur[:2]
        for _ in range(immig):
            if time.time() < phase_end: nxt.append(ev(E.rand_genome(rng, d)))
        while len(nxt) < pop and time.time() < phase_end:
            tour = lambda: max(random.Random(int(rng.randint(1 << 30))).sample(live, min(4, len(live))), key=lambda r: r[0])[2]
            child = E.crossover(tour(), tour(), rng) if rng.rand() < 0.4 else tour()
            for _ in range(nmut): child = E.mutate(child, rng, d)
            nxt.append(ev(child))
        cur = nxt
    xp.flush(ctx["buf"]); cur.sort(key=lambda r: -r[0])
    Xt, yt = Sx(Xtr[tr]), torch.tensor((ytr[tr] - ym) / ys, dtype=torch.float32); Xv, yvn = Sx(Xtr[va]), (ytr[va] - ym) / ys
    seen = set(); fin = []
    import sympy as sp
    for F, l, g in cur:
        if F <= -1: continue
        sig = tuple(sorted((t, m.tobytes()) for t, m in g["units"]))
        if sig in seen: continue
        seen.add(sig)
        if len(fin) >= topk or (fin and time.time() - t0 > 1.6 * budget): break
        try:
            Fx, lx, net, _ = E.inner(g, d, Xt, yt, Xv, yvn, seed, final_steps if len(tr) < 3000 else final_steps // 2)
            expr, xs, vn = E.export_best(net, mu, sd, ym, ys, Xtr[tr], ytr[tr], Xtr[va], ytr[va])
            cx = sum(1 for _ in sp.preorder_traversal(expr))
            fin.append(((min(12, -math.log10(max(vn, 1e-12))) / 12 - E.BETA * cx), expr, xs, vn, [net.types[u] for u in np.where(net.active)[0]], cx))
        except Exception:
            continue
    fin.sort(key=lambda r: -r[0]); b = fin[0]
    return dict(expr=str(b[1]), sympy=b[1], xs=b[2], size=b[5], val_nmse=b[3], units=b[4], gens=gen, evals=evals,
                hist=hist[-5:], fit_s=time.time() - t0, ee=ctx["stats"], early_exit=EE)
