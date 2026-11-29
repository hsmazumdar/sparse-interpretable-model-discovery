# Exp30: shorter HSM equation export (SRBench pilot rerun)

Same 670 pilot tasks as Exp29 (67 problems with up to 3 inputs, 5 seeds, noise 0 and 0.01). Same scorer: accuracy means test R2 > 0.999, symbolic recovery uses the SRBench rule, and each sympy check has a 60 s limit (a timeout counts as a miss). The PySR, SINDy and gplearn rows are the Exp29 results.

## Why the old exports were large
- The Exp29 export was the raw network: about 24 unit lines (around 7,000 characters) of dense affine combinations in scaled inputs, with sigmoid units kept. A typical size was 190–250 connections.
- Tiny weights survived because the prune tolerance was relative. Sigmoids working in their near-linear region were never removed, and nothing was ever expanded back to raw x.
- As a result, 559 of the 670 sympy checks timed out, so symbolic recovery was effectively unmeasurable (0.3%).

## What changed (commits d2f8fed, fd7e36a)
1. An absolute prune tolerance (`--tol 1e-4`).
2. A sigmoid-removal pass (`--nosig 1`) that replaces near-linear sigmoid units.
3. A post-processor, `scripts/exp30_export.py`. If the network is sigmoid-free, it expands it to an exact polynomial in raw x, selects terms with STLSQ on HSM's own support, refits, and rounds coefficients to 6, 4 or 3 significant figures. Each step is guarded against the network on an 80/20 validation split of the training data only; the test data is never read. If no polynomial passes the guard, it falls back to the network expression.
4. Outcome: 485 of 670 runs exported a polynomial, and 185 fell back to the network.


### All pilot runs (67 problems)

| method | runs | accuracy % | symbolic % | median size | median simplified complexity | sym-check timeouts | diverged |
|---|---|---|---|---|---|---|---|
| HSM new (Exp30) | 670 | 84.5 | 19.1 | 121 | 121 | 128 | 45 |
| HSM old (Exp29) | 670 | 79.7 | 0.3 | 192 | 12 | 559 | 47 |
| pysr | 670 | 90.6 | 56.6 | 8 | 10 | 2 | 0 |
| sindy | 670 | 46.0 | 19.9 | 10 | 44 | 0 | 0 |
| gplearn | 670 | 28.1 | 19.6 | 13 | 12 | 67 | 0 |

### HSM-expressible (polynomial truth) (17 problems)

| method | runs | accuracy % | symbolic % | median size | median simplified complexity | sym-check timeouts | diverged |
|---|---|---|---|---|---|---|---|
| HSM new (Exp30) | 170 | 97.1 | 75.3 | 6 | 6 | 6 | 3 |
| HSM old (Exp29) | 170 | 87.1 | 1.2 | 177 | 12 | 130 | 5 |
| pysr | 170 | 99.4 | 93.5 | 7 | 5 | 0 | 0 |
| sindy | 170 | 100.0 | 78.2 | 1 | 6 | 0 | 0 |
| gplearn | 170 | 59.4 | 50.0 | 9 | 6 | 14 | 0 |

### Not polynomial (50 problems)

| method | runs | accuracy % | symbolic % | median size | median simplified complexity | sym-check timeouts | diverged |
|---|---|---|---|---|---|---|---|
| HSM new (Exp30) | 500 | 80.2 | 0.0 | 158 | 162 | 122 | 42 |
| HSM old (Exp29) | 500 | 77.2 | 0.0 | 192 | 74 | 429 | 42 |
| pysr | 500 | 87.6 | 44.0 | 10 | 11 | 2 | 0 |
| sindy | 500 | 27.6 | 0.0 | 12 | 50 | 0 | 0 |
| gplearn | 500 | 17.4 | 9.2 | 14 | 15 | 53 | 0 |

### By noise (all problems)

| method | noise | accuracy % | symbolic % |
|---|---|---|---|
| HSM new (Exp30) | 0.0 | 85.1 | 23.3 |
| HSM new (Exp30) | 0.01 | 83.9 | 14.9 |
| HSM old (Exp29) | 0.0 | 81.5 | 0.0 |
| HSM old (Exp29) | 0.01 | 77.9 | 0.6 |
| pysr | 0.0 | 91.0 | 59.1 |
| pysr | 0.01 | 90.1 | 54.0 |
| sindy | 0.0 | 46.0 | 23.9 |
| sindy | 0.01 | 46.0 | 15.8 |
| gplearn | 0.0 | 28.7 | 19.4 |
| gplearn | 0.01 | 27.5 | 19.7 |

### By group

| method | group | accuracy % | symbolic % |
|---|---|---|---|
| HSM new (Exp30) | feynman | 91.7 | 19.6 |
| HSM new (Exp30) | strogatz | 57.1 | 17.1 |
| HSM old (Exp29) | feynman | 89.6 | 0.0 |
| HSM old (Exp29) | strogatz | 42.1 | 1.4 |
| pysr | feynman | 91.9 | 59.1 |
| pysr | strogatz | 85.7 | 47.1 |
| sindy | feynman | 45.3 | 20.8 |
| sindy | strogatz | 48.6 | 16.4 |
| gplearn | feynman | 32.3 | 21.7 |
| gplearn | strogatz | 12.1 | 11.4 |

## Accuracy cost (paired by task)
- Accuracy was gained on 40 runs and lost on 8.
- The losses:
  - strogatz_predprey1 (3 runs): R2 fell from 0.999 to 0.83–0.90. The true equation is rational, and the sigmoid-removal plus polynomial export cannot represent it; a degree-6 polynomial with 19 terms was the best that passed the guard.
  - strogatz_predprey2 (1 run): R2 fell from 0.9993 to 0.986.
  - feynman_II_8_7 (3 runs) and feynman_III_15_27 (1 run): R2 slipped just under 0.999 (0.998–0.9989), and all of these are at the margin.
- Net effect: overall accuracy rose from 79.7% to 84.5%.

## Example equations (noise 0, seed 15795)
| problem | old export | new export | R2 old -> new |
|---|---|---|---|
| feynman_I_12_1 (F = mu*Nn) | 24 unit lines, size 250 | `1.0*x0*x1` | 1.000000 -> 1.000000 |
| feynman_I_14_4 (U = k*x^2/2) | 24 lines, size 245 | `0.5*x0*x1**2` | 0.999998 -> 1.000000 |
| feynman_II_34_2 (mu = q*v*r/2) | 24 lines, size 232 | `0.5*x0*x1*x2` | 0.999986 -> 1.000000 |
| feynman_II_27_16 (flux = eps*c*Ef^2) | 24 lines, size 259 | `1.0*x0*x1*x2**2` | 0.999931 -> 1.000000 |
| strogatz_predprey1 (failure) | 23 lines, size 129 | degree-6 polynomial, 19 terms, size 116 | 0.999052 -> 0.902678 |

## Caveats
- Sizes are not identical measures across methods: HSM new uses the sympy node count, HSM old uses connections, and PySR uses its own complexity measure. The simplified-complexity column uses the same measure for every method.
- 128 HSM sympy checks still timed out, nearly all on non-polynomial problems (122) where the export falls back to the network. There were 45 diverged runs, all with 3 inputs.
- Symbolic recovery on non-polynomial problems is still 0%, because HSM has no division or transcendental units.
