# Exp28: sine unit (add-sine-unit branch)

## L4 law
Exp22Runner.cs line 256 gives `Math.Sin(x1) + x2 * x2`, so the target is y = sin(x1) + x2^2 with unit frequency, zero phase, and x in [-1, 1] (the scoring grid is linspace(-1, 1, 21)^2).

## Design
- **Unit:** a new funno 10, y = sin(z) with z = b + sum_i w_i*y_i. This is an ordinary weighted-sum unit with a sine activation, so the frequency is the weights and the phase is the bias.
- **Gradient:** dy/dz = cos(z), with z read from nuIn. The usual backprop, pruning and retraining code, and the 0.1 per-weight step clip all apply unchanged.
- **Bank:** 2 extra hidden units, added on top of the 22-unit Exp27 bank (whose type counts stay the same). They are initialised as sin(x1) and sin(x2) (weight 1 on one input, bias 0, other incoming weights 0). Enable with `--sin 2`.
- **Export:** `n = sin(<weighted sum>)`.
- **Scorer:** `scripts/exp28_score.py`. When the export contains `sin(`, the readout library is poly-3 + sin(x1), following the Exp22 rule for SR methods; otherwise it is poly-3. The other gates are the same as Exp27. "Spurious sin" means the export names sin(...) on a task whose true law has no sin.
- **Tuning:** nothing was tuned. The run used a 5-seed probe (L4 and L1, seeds 1-5, before the full run) only to check that training was finite and the export was correct. Every run with the 0.1 clip stayed finite: 0 of 270 diverged.

## Results
(Exp27 is the product bank with the 0.1 clip.)

| task | noise | Exp27 | Exp28 | spurious sin (Exp28) | Exp28 scored with the poly-3-only readout |
|---|---|---|---|---|---|
| diag | 0 | 10/10 | 10/10 | 0 | 10/10 |
| cross | 0 | 10/10 | 7/10 | 4 | 10/10 |
| mixed | 0 | 10/10 | 6/10 | 4 | 10/10 |
| L1 | 0/.02/.05 | 20/20/20 | 20/20/20 | 0/0/0 | 20/20/20 |
| L2 | 0/.02/.05 | 20/20/20 | 0/7/11 | 20/13/8 | 20/18/17 |
| L3 | 0/.02/.05 | 20/20/20 | 10/15/20 | 12/5/0 | 20/20/20 |
| L4 | 0/.02/.05 | 0/0/0 | 0/3/0 | n/a (sin exported on 20/19/13) | 0/0/0 |

## Why it does not work
On [-1, 1], sin(x1) and 0.9977*x1 - 0.1569*x1^3 differ by at most 5.9e-4, which is 0.07% of std(sin(x1)) on the grid. The condition number of [x1, x1^3, sin x1] is 3.5e3. So the function values cannot separate a sine from its cubic Taylor form.
- **What the trained nets do:** they reproduce L4 accurately (median clean test RMSE 0.0063), but split the x1 part between the sine units and linear/sigmoid/cubic paths. The readout then assigns most of the sine to x1 and x1^3 terms, which counts as false positives.
- **Spurious sines on other laws:** pruning at factor 1.1 is MSE-based and gives no reason to prefer one sine over a polynomial mix. Sine units therefore survive on laws that have none, especially L2, where a sine absorbs the linear x1 term. Under the sine-aware readout those become false positives.
- **Conclusion:** the sine unit is not adopted. The Exp27 bank (product units plus the 0.1 clip) remains the recommended setting.

## Possible next steps (not done)
- Add complexity or sparsity pressure that prefers a single sine (for example, a per-unit description-length penalty in pruning).
- Use a wider input domain so that sine is identifiable.
- Score L4 on the structure of the exported net rather than a polynomial readout.
