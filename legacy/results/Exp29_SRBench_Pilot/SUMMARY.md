# Exp29 SRBench pilot: summary

Pilot: 67 problems (53 Feynman with 3 or fewer inputs, 14 Strogatz), noise 0 and 0.01, 5 seeds, giving 670 runs per method for HSM, PySR 2.7.2, gplearn and SINDy. Every method has all 670 runs. Accuracy means test R2 > 0.999. The symbolic check follows the SRBench rule using sympy, with a 60 s limit; a timeout counts as not solved. Scored 2026-11-02 06:47 IST.

## Overall (all 67 problems, both noise levels averaged)

| method | accuracy % | symbolic % | median size | median runtime s |
|---|---|---|---|---|
| PySR | 90.6 | 56.6 | 8-9 | 22.7 |
| HSM | 79.7 | 0.3 | 134-224 | 5.8 |
| SINDy | 46.0 | 19.9 | 10 | 0.0 |
| gplearn | 28.1 | 19.6 | 13 | 27.8 |

## Where HSM wins

- On accuracy, HSM is clearly second, ahead of SINDy and gplearn: 80% against 46% and 28%.
- On Feynman problems that are not polynomial, HSM reaches about 77% accuracy as an approximator, against 28% for SINDy and 17% for gplearn.
- HSM is about 4x faster than PySR or gplearn (median 5.8 s against about 23-28 s). It is the cheapest method for a full run apart from SINDy.

## Where HSM loses

- HSM is behind PySR on every subset: 80% against 91% overall, and 87% against 99-100% on polynomial problems.
- On polynomial problems, SINDy reaches 100% accuracy and PySR 99-100%; HSM gets only 85-89%.
- Symbolic recovery is almost zero (0-0.6%). HSM models are large (median size 134-224), and 559 of 670 sympy checks timed out after expanding the sigmoid and product graph. HSM therefore gives accurate approximations, not the exact equation, unless the model is pruned much harder. This links to the paper's next step of shorter exported equations.
- On Strogatz problems, HSM is weak: 36-49% accuracy.
- Divergence: 46 of 670 HSM runs diverged (NaN). These were all on 3-input Feynman problems, even with step clip 0.1, and they count as failures.
- Noise 0.01 lowers HSM accuracy by about 4 points. PySR is almost unaffected.

## Full SRBench estimate (133 Feynman+Strogatz, 4 noise levels, 10 seeds = 5320 runs/method)

| method | core-hours | wall h on 7 workers |
|---|---|---|
| gplearn | 55 | 7.9 |
| PySR (300 s cap) | 35 | 5.0 |
| HSM | 12 | 1.7 |
| SINDy | ~0 | ~0 |

These figures are extrapolated linearly from the timings for 1, 2 and 3 inputs. Problems with more inputs, which can have up to 9, may take longer.

## Caveats

- This is a pilot: only problems with 3 or fewer inputs, 5 seeds, and 2 of the 4 SRBench noise levels.
- gplearn used a reduced pilot budget, so its results understate a full SRBench gplearn run.
- The symbolic-rate figures depend on the 60 s sympy limit. Timeouts hit HSM hardest (559 runs), then gplearn (67) and PySR (2). This understates HSM's symbolic rate, though small HSM models would pass quickly.
- One PySR run returned a NaN test R2, and one HSM run returned R2 = -inf. Both are counted as failures.

Full tables, broken down by noise level, subset and problem, are in TABLES.md.
