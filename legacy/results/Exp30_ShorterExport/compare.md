# Exp30 short export: comparison

accuracy = R2_test > 0.999; symbolic = SRBench symbolic-solution rule (same scorer, 60 s sympy limit).
size: HSM old = active connections; HSM new = sympy node count of the exported formula (network connections if no polynomial export); PySR = complexity; SINDy = nonzero terms; gplearn = program length. simplified complexity = sympy node count after the scorer's expansion/rounding, same for every method.

## All pilot runs (67 problems)

| method | runs | accuracy % | symbolic % | median size | median simplified complexity | sym-check timeouts | diverged |
|---|---|---|---|---|---|---|---|
| HSM new (Exp30) | 670 | 84.5 | 19.1 | 121 | 121 | 128 | 45 |
| HSM old (Exp29) | 670 | 79.7 | 0.3 | 192 | 12 | 559 | 47 |
| pysr | 670 | 90.6 | 56.6 | 8 | 10 | 2 | 0 |
| sindy | 670 | 46.0 | 19.9 | 10 | 44 | 0 | 0 |
| gplearn | 670 | 28.1 | 19.6 | 13 | 12 | 67 | 0 |

## HSM-expressible (polynomial truth) (17 problems)

| method | runs | accuracy % | symbolic % | median size | median simplified complexity | sym-check timeouts | diverged |
|---|---|---|---|---|---|---|---|
| HSM new (Exp30) | 170 | 97.1 | 75.3 | 6 | 6 | 6 | 3 |
| HSM old (Exp29) | 170 | 87.1 | 1.2 | 177 | 12 | 130 | 5 |
| pysr | 170 | 99.4 | 93.5 | 7 | 5 | 0 | 0 |
| sindy | 170 | 100.0 | 78.2 | 1 | 6 | 0 | 0 |
| gplearn | 170 | 59.4 | 50.0 | 9 | 6 | 14 | 0 |

## Not polynomial (50 problems)

| method | runs | accuracy % | symbolic % | median size | median simplified complexity | sym-check timeouts | diverged |
|---|---|---|---|---|---|---|---|
| HSM new (Exp30) | 500 | 80.2 | 0.0 | 158 | 162 | 122 | 42 |
| HSM old (Exp29) | 500 | 77.2 | 0.0 | 192 | 74 | 429 | 42 |
| pysr | 500 | 87.6 | 44.0 | 10 | 11 | 2 | 0 |
| sindy | 500 | 27.6 | 0.0 | 12 | 50 | 0 | 0 |
| gplearn | 500 | 17.4 | 9.2 | 14 | 15 | 53 | 0 |

## By noise (all problems)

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

## By group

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
