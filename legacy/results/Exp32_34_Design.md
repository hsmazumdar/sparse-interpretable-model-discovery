# Exp32–34 design: big activation bank, evolutionary population, experience-weighted early exit

Author of the idea: H.S. Mazumdar (Nov 2026). Branch `big-bank` (from `real-data`). Never pushed.
Benchmark for all stages: the Exp29/Exp30 SRBench pilot (67 problems with up to 3 inputs, 5 seeds, noise 0 and 0.01 = 670 runs),
same splits, same scorer (`scripts/exp29_score.py`: accuracy = test R2 > 0.999; symbolic = SRBench rule, sympy check with a
60 s limit, timeout = miss). Baselines are the frozen Exp29/Exp30 rows: HSM-Exp30 84.5/19.1, PySR 90.6/56.6, SINDy 46.0/19.9,
gplearn 28.1/19.6 (accuracy % / symbolic %). The test split is never read during training, pruning, export or selection.

## Motivation (gap analysis)
PySR beats HSM 56.6% vs 19.1% exact recovery for three reasons: (1) missing operators (HSM has only affine, square, sigmoid, 2 products;
about 50/67 pilot laws need sin/exp/log/sqrt/div); (2) no structure search (one topology, committed early); (3) approximate coefficients.
Exp32 attacks (1), Exp33 attacks (2), Exp34 makes (2) affordable. Coefficient rounding (3) reuses the Exp30 guarded rounding.

## Stage 1 — Exp32: one overpopulated network with a large unit bank
### Architecture
Inputs x (raw) -> standardised internally (folded back exactly at export). One hidden layer of typed units; each unit has one or
two affine pre-activations z = w·x + b (two for binary/composite units). Output y = c + Σ a_k u_k (linear read-out).
Every type is present in several copies (default 3) so pruning, not the designer, chooses the survivors.

### Unit bank (28 types, all smooth and differentiable on their protected domain)
| # | type | u(z) | sympy export |
|---|---|---|---|
| 1 | id | z | z |
| 2 | sq | z² | z**2 |
| 3 | cube | z³ | z**3 |
| 4 | pow | (|z|+ε)^n, n learned in [−3,3] | z**n (n snapped to nearest 1/2 if guard passes) |
| 5 | inv | z/(z²+ε) (safe 1/z) | 1/z |
| 6 | sqrt | sqrt(|z|+ε) | sqrt(z) |
| 7 | log | log(|z|+ε) | log(z) |
| 8 | exp | exp(clamp(z,−10,10)) | exp(z) |
| 9 | sin | sin z | sin(z) |
| 10 | cos | cos z | cos(z) |
| 11 | tanh | tanh z | tanh(z) |
| 12 | sigmoid | σ(z) | 1/(1+exp(−z)) |
| 13 | gauss | exp(−z²) | exp(−z**2) |
| 14 | softplus | log(1+e^z) | log(1+exp(z)) |
| 15 | sabs | sqrt(z²+ε) | Abs(z) |
| 16 | prod | z1·z2 | z1*z2 |
| 17 | div | z1·z2/(z2²+ε) | z1/z2 |
| 18–23 | z1·f(z2) for f ∈ {sin, cos, exp, log, sqrt, inv} | composite | z1*f(z2) |
| 24 | prod3 | z1·z2·z3 | product |
| 25 | sq·z | z1²·z2 | product |
| 26 | exp(−z1²)·z2 | gauss-mod | product |
| 27 | sin² | sin(z)² | sin(z)**2 |
| 28 | atan | atan z | atan(z) |
Rationale for composites: one hidden layer plus linear read-out cannot form x0·sin(x1) or x0/x1; composites give one-level nesting
without a deep net (Feynman laws are mostly of this shape).

### Gradient safeguards
- pre-activation clamp |z| ≤ 20 (exp argument ≤ 10); unit output clamp |u| ≤ 1e4;
- protected domains: ε = 1e-6 inside log/sqrt/inv/div/pow; exported without ε/Abs only when every training point lies strictly
  inside the natural domain (checked at export), otherwise the protected form is exported;
- per-parameter step clip 0.1 (as Exp27) via gradient-norm clip + Adam lr 3e-3; NaN/Inf batch -> skip step and halve lr;
- output layer is re-solved by least squares (ridge 1e-8) after training and after each prune step, so read-out weights never drift.

### Training and pruning to the smallest stable size
1. Adam with L1 on read-out weights (λ ramped 0 -> 1e-3) on 80% of train; 20% of train = validation (same 80/20 rule as Exp30).
2. Greedy backward elimination: repeatedly remove the unit whose removal (with least-squares refit of the read-out) raises the
   validation NMSE least; accept while val NMSE ≤ max(1.05·best, best+1e-6) (and always when NMSE < 1e-10). Short fine-tune (100 steps)
   after each accepted removal block. Stop when no removal is acceptable = smallest stable size.
3. Weight pruning inside surviving units: zero input weights with |w·σx| < 1e-3 relative, accept under the same guard.
4. Restarts: R random restarts (default 3); pick lowest (val NMSE, size).

### Export mapping (extends Exp30)
Each surviving unit -> sympy function per the table, pre-activations unfolded to raw x. Then guarded constant rounding to
6/4/3 significant figures (accept the most rounded version whose val NMSE ≤ 1.5× unrounded), integer/half snapping for exponents
and for coefficients within 1e-3 relative of an integer or simple fraction, then `sympy.simplify` with a 20 s limit (fallback: unsimplified).
If the bank network is purely polynomial, the Exp30 polynomial path (STLSQ + refit) is also tried and the better guarded one kept.

### Metrics and gate (pre-registered)
Report accuracy %, symbolic %, overall and split polynomial (17 problems) / non-polynomial (50), median size, sympy timeouts,
median runtime. **Exp32 gate:** symbolic recovery on non-polynomial problems > 10% AND polynomial symbolic not worse than Exp30 by
> 10 points. Pass -> Exp33 builds on the bank; fail -> diagnose (operator not present vs present but not found) before Exp33.

## Stage 2 — Exp33: evolutionary population of small typed nets
- Genome: list of hidden units, each = (type, input mask over x, copies); plus hyper-genes (L1 λ, lr). Typical size 2–8 units.
- Inner loop: each genome is trained, pruned and exported exactly as in Exp32 (shared code), but small, so it is fast (~1–3 s).
- Fitness: F = val NMSE-based accuracy term − α·(post-pruning size) − β·(export complexity), α, β fixed before the run
  (α = 0.002 per unit, β = 0.001 per sympy node); exact ties broken by runtime.
- Operators: mutation = add unit type / drop unit / swap type / toggle an input connection / perturb hyper-genes;
  crossover = union of a random subset of units from parent A and from parent B ("tying subnets together"), then prune.
- Selection: tournament (size 4), elitism 2, population 24, generations ≤ 15, stop early when val NMSE < 1e-10 and export is stable.
- Seeding: 50% random, 25% from Exp32 survivors on this dataset, 25% from a cross-problem library of unit mixes that succeeded
  on *other* problems (leave-problem-out, to avoid leakage).
- Gate: symbolic overall ≥ 40% at pilot scale, runtime median ≤ 120 s.

## Stage 3 — Exp34: experience-weighted early exit with seed retrials
- After T0 = 150 training steps, the val-loss curve log10 L(t) is summarised (slope over last third, curvature, relative noise
  = std of residual about a linear fit, final/initial ratio, NaN events) and classified:
  fast decline / slow decline / plateau / noisy-oscillating / divergent.
- K-retrial rule (user's refinement, pt162u): a candidate is not killed on one trial; it first gets K extra trials with fresh random
  seeds, K depending on curve class: fast decline 0 (keep, no exit), slow decline 1, plateau 2, noisy/oscillating 3, divergent 1
  (0 after two divergences of the same mix). The candidate survives if any trial reaches the class's continue-threshold;
  the best trial is kept.
- Experience weighting: every (curve features, unit-mix signature, class, outcome after full training) is logged to
  `experience.jsonl`. A running table keyed on (class, unit-type set) holds Beta(a,b) success counts; once ≥ 200 records exist,
  a small logistic model on curve features + mix one-hot replaces/blends with the table. Exit probability p_fail weights K:
  K_eff = round(K_class · (1 − p_fail)) + 1 if p_fail < 0.9 else 0; exit only if p_fail > 0.7 after the retrials.
- Report accuracy and symbolic % vs total compute (CPU-seconds) for: Exp33 without exit, Exp33 + exit with fixed K, Exp33 +
  experience-weighted exit; plus false-exit rate (exited candidates that full training would have made successful, estimated on
  a 10% audit sample run to completion).
- Gates: same symbolic % as no-exit within 2 points at ≤ 40% of the compute; stretch target 80–85% exact recovery — reported honestly.

## Engineering rules
Commit after each step; long runs under nohup with per-worker logs and resumable per-run JSON; PROGRESS.md in each results folder.
