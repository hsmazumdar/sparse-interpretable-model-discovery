# Exp32 big-bank — subset results (134 runs, seed 23654, 67 problems x 2 noise)

Accuracy = test R2>0.999; symbolic = sympy check (60 s). Same tasks for all methods; hsm = Exp30 export.

| method | overall acc/sym % | polynomial | non-polynomial | median s | sympy timeouts |
|---|---|---|---|---|---|
| bigbank | 88.1/7.5 (n=134) | 97.1/29.4 (n=34) | 85.0/0.0 (n=100) | 65.3 | 84 |
| gplearn | 28.4/20.1 (n=134) | 52.9/47.1 (n=34) | 20.0/11.0 (n=100) | 28.2 | 16 |
| hsm | 85.8/20.1 (n=134) | 97.1/79.4 (n=34) | 82.0/0.0 (n=100) | 16.5 | 33 |
| pysr | 93.3/58.2 (n=134) | 100.0/94.1 (n=34) | 91.0/46.0 (n=100) | 22.8 | 1 |
| sindy | 46.3/18.7 (n=134) | 100.0/73.5 (n=34) | 28.0/0.0 (n=100) | 0.0 | 0 |
## Verdict
- Big bank raises non-polynomial accuracy slightly (85% vs 82%) but recovers 0 non-polynomial laws exactly.
- Symbolic recovery on polynomial laws falls 79.4% -> 29.4%: extra units leave residual terms; sympy timeouts 84 vs 33; runtime 4x slower.
- Single-network big bank alone does not close the gap; supports moving to Exp33 (evolutionary mix selection) and stronger pruning of unused unit types.
