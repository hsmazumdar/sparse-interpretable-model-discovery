# Exp29 SRBench pilot results

Rates are % of runs (problem x seed). accuracy = R2_test > 0.999; symbolic = SRBench symbolic-solution rule.
R2 median clipped at -1 for display. runtime = wall-clock fit time per run (s), one core per run.

## all pilot problems (67 problems)

| method | noise | runs | accuracy % | symbolic % | median R2 | median size | median runtime s | sym-check timeouts |
|---|---|---|---|---|---|---|---|---|
| gplearn | 0.0 | 335 | 28.7 | 19.4 | 0.9846 | 13 | 27.7 | 31 |
| gplearn | 0.01 | 335 | 27.5 | 19.7 | 0.9830 | 13 | 27.9 | 36 |
| hsm | 0.0 | 335 | 81.5 | 0.0 | 1.0000 | 224 | 5.8 | 295 |
| hsm | 0.01 | 335 | 77.9 | 0.6 | 0.9998 | 134 | 5.7 | 264 |
| pysr | 0.0 | 335 | 91.0 | 59.1 | 1.0000 | 9 | 22.3 | 0 |
| pysr | 0.01 | 335 | 90.1 | 54.0 | 1.0000 | 8 | 23.0 | 2 |
| sindy | 0.0 | 335 | 46.0 | 23.9 | 0.9981 | 10 | 0.0 | 0 |
| sindy | 0.01 | 335 | 46.0 | 15.8 | 0.9981 | 10 | 0.0 | 0 |

## Feynman (<=3 inputs) (53 problems)

| method | noise | runs | accuracy % | symbolic % | median R2 | median size | median runtime s | sym-check timeouts |
|---|---|---|---|---|---|---|---|---|
| gplearn | 0.0 | 265 | 33.2 | 21.5 | 0.9924 | 12 | 28.2 | 25 |
| gplearn | 0.01 | 265 | 31.3 | 21.9 | 0.9911 | 12 | 28.2 | 25 |
| hsm | 0.0 | 265 | 90.2 | 0.0 | 1.0000 | 228 | 6.1 | 254 |
| hsm | 0.01 | 265 | 89.1 | 0.0 | 0.9998 | 135 | 6.0 | 228 |
| pysr | 0.0 | 265 | 92.5 | 60.0 | 1.0000 | 7 | 21.9 | 0 |
| pysr | 0.01 | 265 | 91.3 | 58.1 | 1.0000 | 7 | 22.8 | 2 |
| sindy | 0.0 | 265 | 45.3 | 22.6 | 0.9981 | 12 | 0.0 | 0 |
| sindy | 0.01 | 265 | 45.3 | 18.9 | 0.9981 | 12 | 0.0 | 0 |

## Strogatz (14 problems)

| method | noise | runs | accuracy % | symbolic % | median R2 | median size | median runtime s | sym-check timeouts |
|---|---|---|---|---|---|---|---|---|
| gplearn | 0.0 | 70 | 11.4 | 11.4 | 0.8615 | 14 | 26.8 | 6 |
| gplearn | 0.01 | 70 | 12.9 | 11.4 | 0.8813 | 14 | 27.3 | 11 |
| hsm | 0.0 | 70 | 48.6 | 0.0 | 0.9994 | 107 | 0.9 | 41 |
| hsm | 0.01 | 70 | 35.7 | 2.9 | 0.9989 | 111 | 0.9 | 36 |
| pysr | 0.0 | 70 | 85.7 | 55.7 | 1.0000 | 12 | 27.7 | 0 |
| pysr | 0.01 | 70 | 85.7 | 38.6 | 1.0000 | 11 | 27.5 | 0 |
| sindy | 0.0 | 70 | 48.6 | 28.6 | 0.9987 | 10 | 0.0 | 0 |
| sindy | 0.01 | 70 | 48.6 | 4.3 | 0.9986 | 10 | 0.0 | 0 |

## HSM-expressible (polynomial truth) (17 problems)

| method | noise | runs | accuracy % | symbolic % | median R2 | median size | median runtime s | sym-check timeouts |
|---|---|---|---|---|---|---|---|---|
| gplearn | 0.0 | 85 | 60.0 | 49.4 | 0.9997 | 9 | 27.0 | 7 |
| gplearn | 0.01 | 85 | 58.8 | 50.6 | 0.9997 | 9 | 26.8 | 7 |
| hsm | 0.0 | 85 | 89.4 | 0.0 | 1.0000 | 239 | 3.0 | 78 |
| hsm | 0.01 | 85 | 84.7 | 2.4 | 0.9999 | 88 | 2.8 | 52 |
| pysr | 0.0 | 85 | 98.8 | 95.3 | 1.0000 | 7 | 21.2 | 0 |
| pysr | 0.01 | 85 | 100.0 | 91.8 | 1.0000 | 5 | 22.6 | 0 |
| sindy | 0.0 | 85 | 100.0 | 94.1 | 1.0000 | 1 | 0.0 | 0 |
| sindy | 0.01 | 85 | 100.0 | 62.4 | 1.0000 | 1 | 0.0 | 0 |

## polynomial truth, degree <= 2 (8 problems)

| method | noise | runs | accuracy % | symbolic % | median R2 | median size | median runtime s | sym-check timeouts |
|---|---|---|---|---|---|---|---|---|
| gplearn | 0.0 | 40 | 42.5 | 42.5 | 0.9979 | 11 | 27.4 | 2 |
| gplearn | 0.01 | 40 | 42.5 | 42.5 | 0.9982 | 11 | 26.5 | 3 |
| hsm | 0.0 | 40 | 80.0 | 0.0 | 1.0000 | 240 | 2.8 | 33 |
| hsm | 0.01 | 40 | 77.5 | 5.0 | 1.0000 | 5 | 2.5 | 8 |
| pysr | 0.0 | 40 | 97.5 | 97.5 | 1.0000 | 5 | 21.3 | 0 |
| pysr | 0.01 | 40 | 100.0 | 97.5 | 1.0000 | 5 | 22.3 | 0 |
| sindy | 0.0 | 40 | 100.0 | 100.0 | 1.0000 | 1 | 0.0 | 0 |
| sindy | 0.01 | 40 | 100.0 | 57.5 | 1.0000 | 1 | 0.0 | 0 |

## not polynomial (needs div/sin/exp/log/sqrt) (50 problems)

| method | noise | runs | accuracy % | symbolic % | median R2 | median size | median runtime s | sym-check timeouts |
|---|---|---|---|---|---|---|---|---|
| gplearn | 0.0 | 250 | 18.0 | 9.2 | 0.9747 | 14 | 28.3 | 24 |
| gplearn | 0.01 | 250 | 16.8 | 9.2 | 0.9721 | 14 | 28.3 | 29 |
| hsm | 0.0 | 250 | 78.8 | 0.0 | 1.0000 | 220 | 6.0 | 217 |
| hsm | 0.01 | 250 | 75.6 | 0.0 | 0.9998 | 146 | 6.0 | 212 |
| pysr | 0.0 | 250 | 88.4 | 46.8 | 1.0000 | 12 | 23.2 | 0 |
| pysr | 0.01 | 250 | 86.8 | 41.2 | 1.0000 | 9 | 23.2 | 2 |
| sindy | 0.0 | 250 | 27.6 | 0.0 | 0.9940 | 12 | 0.0 | 0 |
| sindy | 0.01 | 250 | 27.6 | 0.0 | 0.9938 | 12 | 0.0 | 0 |

## Per-problem accuracy (runs with R2>0.999 out of 10 = 5 seeds x 2 noise)

| dataset             |   expressible |   gplearn |   hsm |   pysr |   sindy |
|:--------------------|--------------:|----------:|------:|-------:|--------:|
| feynman_III_12_43   |             1 |         0 |    10 |     10 |      10 |
| feynman_III_15_12   |             0 |         0 |     0 |     10 |       0 |
| feynman_III_15_14   |             0 |         0 |     0 |     10 |       0 |
| feynman_III_15_27   |             0 |         1 |     9 |     10 |       0 |
| feynman_III_17_37   |             0 |         0 |    10 |     10 |       0 |
| feynman_III_7_38    |             0 |         5 |    10 |     10 |       0 |
| feynman_III_8_54    |             0 |         0 |     0 |      1 |       0 |
| feynman_II_10_9     |             0 |         1 |    10 |     10 |       0 |
| feynman_II_11_28    |             0 |         2 |    10 |     10 |      10 |
| feynman_II_13_23    |             0 |         2 |    10 |     10 |      10 |
| feynman_II_13_34    |             0 |         4 |    10 |     10 |      10 |
| feynman_II_15_4     |             0 |         3 |    10 |     10 |       0 |
| feynman_II_15_5     |             0 |         4 |    10 |     10 |       0 |
| feynman_II_24_17    |             0 |         0 |    10 |     10 |      10 |
| feynman_II_27_16    |             1 |        10 |    10 |     10 |      10 |
| feynman_II_27_18    |             1 |        10 |    10 |     10 |      10 |
| feynman_II_34_2     |             1 |         0 |    10 |     10 |      10 |
| feynman_II_34_29a   |             0 |         0 |    10 |     10 |       0 |
| feynman_II_34_2a    |             0 |         1 |     9 |     10 |       0 |
| feynman_II_37_1     |             1 |        10 |    10 |     10 |      10 |
| feynman_II_38_14    |             0 |         0 |    10 |     10 |      10 |
| feynman_II_3_24     |             0 |         2 |    10 |     10 |       0 |
| feynman_II_4_23     |             0 |         0 |    10 |     10 |       0 |
| feynman_II_8_31     |             1 |         9 |    10 |     10 |      10 |
| feynman_II_8_7      |             0 |         0 |     7 |     10 |       0 |
| feynman_I_10_7      |             0 |         2 |    10 |     10 |      10 |
| feynman_I_12_1      |             1 |        10 |    10 |     10 |      10 |
| feynman_I_12_4      |             0 |         0 |     4 |     10 |       0 |
| feynman_I_12_5      |             1 |        10 |    10 |     10 |      10 |
| feynman_I_14_3      |             1 |        10 |    10 |     10 |      10 |
| feynman_I_14_4      |             1 |         8 |    10 |     10 |      10 |
| feynman_I_15_10     |             0 |         3 |    10 |     10 |      10 |
| feynman_I_16_6      |             0 |         0 |    10 |      7 |       0 |
| feynman_I_18_12     |             0 |         9 |    10 |     10 |       0 |
| feynman_I_25_13     |             0 |        10 |    10 |     10 |       0 |
| feynman_I_26_2      |             0 |         2 |    10 |     10 |       0 |
| feynman_I_27_6      |             0 |         0 |    10 |     10 |       0 |
| feynman_I_29_4      |             0 |        10 |    10 |     10 |       0 |
| feynman_I_30_3      |             0 |         0 |     0 |      3 |       0 |
| feynman_I_30_5      |             0 |         0 |    10 |      9 |       0 |
| feynman_I_34_1      |             0 |         2 |    10 |     10 |       0 |
| feynman_I_34_14     |             0 |         4 |    10 |     10 |       0 |
| feynman_I_34_27     |             1 |         0 |    10 |     10 |      10 |
| feynman_I_37_4      |             0 |         0 |    10 |      2 |       0 |
| feynman_I_39_1      |             1 |         4 |    10 |     10 |      10 |
| feynman_I_39_11     |             0 |         1 |    10 |     10 |       0 |
| feynman_I_43_31     |             1 |        10 |    10 |     10 |      10 |
| feynman_I_47_23     |             0 |         2 |    10 |     10 |      10 |
| feynman_I_48_2      |             0 |        10 |    10 |     10 |      10 |
| feynman_I_6_2       |             0 |         0 |    10 |      4 |       0 |
| feynman_I_6_2a      |             0 |         0 |    10 |     10 |      10 |
| feynman_I_6_2b      |             0 |         0 |     6 |      2 |       0 |
| feynman_test_10     |             0 |         0 |    10 |      9 |      10 |
| strogatz_bacres1    |             0 |         0 |     9 |      7 |      10 |
| strogatz_bacres2    |             0 |         0 |    10 |     10 |      10 |
| strogatz_barmag1    |             0 |         0 |    10 |      9 |       8 |
| strogatz_barmag2    |             0 |         0 |     3 |     10 |       0 |
| strogatz_glider1    |             0 |         5 |     0 |     10 |       0 |
| strogatz_glider2    |             0 |         0 |     0 |     10 |       0 |
| strogatz_lv1        |             1 |         0 |     0 |      9 |      10 |
| strogatz_lv2        |             1 |         2 |     3 |     10 |      10 |
| strogatz_predprey1  |             0 |         0 |     6 |      5 |       0 |
| strogatz_predprey2  |             0 |         0 |     3 |      6 |       0 |
| strogatz_shearflow1 |             0 |         2 |     0 |      5 |       0 |
| strogatz_shearflow2 |             0 |         0 |     0 |      9 |       0 |
| strogatz_vdp1       |             1 |         0 |     5 |     10 |      10 |
| strogatz_vdp2       |             1 |         8 |    10 |     10 |      10 |

## Per-problem symbolic solutions (out of 10)

| dataset             |   gplearn |   hsm |   pysr |   sindy |
|:--------------------|----------:|------:|-------:|--------:|
| feynman_III_12_43   |         0 |     0 |     10 |       8 |
| feynman_III_15_12   |         0 |     0 |      0 |       0 |
| feynman_III_15_14   |         0 |     0 |     10 |       0 |
| feynman_III_15_27   |         0 |     0 |     10 |       0 |
| feynman_III_17_37   |         0 |     0 |      0 |       0 |
| feynman_III_7_38    |         0 |     0 |     10 |       0 |
| feynman_III_8_54    |         0 |     0 |      0 |       0 |
| feynman_II_10_9     |         0 |     0 |     10 |       0 |
| feynman_II_11_28    |         0 |     0 |      0 |       0 |
| feynman_II_13_23    |         0 |     0 |      0 |       0 |
| feynman_II_13_34    |         0 |     0 |      0 |       0 |
| feynman_II_15_4     |         3 |     0 |      0 |       0 |
| feynman_II_15_5     |         3 |     0 |      0 |       0 |
| feynman_II_24_17    |         0 |     0 |      0 |       0 |
| feynman_II_27_16    |         8 |     0 |     10 |       0 |
| feynman_II_27_18    |        10 |     0 |     10 |       9 |
| feynman_II_34_2     |         0 |     0 |     10 |      10 |
| feynman_II_34_29a   |         0 |     0 |     10 |       0 |
| feynman_II_34_2a    |         1 |     0 |     10 |       0 |
| feynman_II_37_1     |        10 |     0 |      9 |       7 |
| feynman_II_38_14    |         0 |     0 |      9 |       0 |
| feynman_II_3_24     |         2 |     0 |     10 |       0 |
| feynman_II_4_23     |         2 |     0 |     10 |       0 |
| feynman_II_8_31     |         1 |     0 |     10 |      10 |
| feynman_II_8_7      |         0 |     0 |     10 |       0 |
| feynman_I_10_7      |         0 |     0 |      0 |       0 |
| feynman_I_12_1      |        10 |     0 |     10 |      10 |
| feynman_I_12_4      |         0 |     0 |     10 |       0 |
| feynman_I_12_5      |        10 |     0 |     10 |      10 |
| feynman_I_14_3      |        10 |     0 |     10 |      10 |
| feynman_I_14_4      |         2 |     0 |     10 |      10 |
| feynman_I_15_10     |         0 |     0 |      0 |       0 |
| feynman_I_16_6      |         0 |     0 |      1 |       0 |
| feynman_I_18_12     |         9 |     0 |     10 |       0 |
| feynman_I_25_13     |        10 |     0 |     10 |       0 |
| feynman_I_26_2      |         0 |     0 |      0 |       0 |
| feynman_I_27_6      |         0 |     0 |     10 |       0 |
| feynman_I_29_4      |        10 |     0 |     10 |       0 |
| feynman_I_30_3      |         0 |     0 |      0 |       0 |
| feynman_I_30_5      |         0 |     0 |      0 |       0 |
| feynman_I_34_1      |         0 |     0 |     10 |       0 |
| feynman_I_34_14     |         0 |     0 |      0 |       0 |
| feynman_I_34_27     |         0 |     0 |     10 |       9 |
| feynman_I_37_4      |         0 |     0 |      0 |       0 |
| feynman_I_39_1      |         2 |     0 |     10 |       8 |
| feynman_I_39_11     |         0 |     0 |      9 |       0 |
| feynman_I_43_31     |        10 |     0 |     10 |       9 |
| feynman_I_47_23     |         2 |     0 |     10 |       0 |
| feynman_I_48_2      |         0 |     0 |      0 |       0 |
| feynman_I_6_2       |         0 |     0 |      1 |       0 |
| feynman_I_6_2a      |         0 |     0 |      4 |       0 |
| feynman_I_6_2b      |         0 |     0 |      0 |       0 |
| feynman_test_10     |         0 |     0 |      0 |       0 |
| strogatz_bacres1    |         0 |     0 |      1 |       0 |
| strogatz_bacres2    |         0 |     0 |      5 |       0 |
| strogatz_barmag1    |         0 |     0 |      7 |       0 |
| strogatz_barmag2    |         0 |     0 |      5 |       0 |
| strogatz_glider1    |         2 |     0 |     10 |       0 |
| strogatz_glider2    |         0 |     0 |      0 |       0 |
| strogatz_lv1        |         0 |     0 |      8 |       5 |
| strogatz_lv2        |         2 |     0 |     10 |       5 |
| strogatz_predprey1  |         0 |     0 |      0 |       0 |
| strogatz_predprey2  |         0 |     0 |      2 |       0 |
| strogatz_shearflow1 |         2 |     0 |      0 |       0 |
| strogatz_shearflow2 |         0 |     0 |      6 |       0 |
| strogatz_vdp1       |         0 |     0 |      2 |       5 |
| strogatz_vdp2       |        10 |     2 |     10 |       8 |

## Full-run estimate (133 problems x 4 noise x 10 seeds = 5320 runs per method), from pilot timings

| method | pilot mean s/run (1/2/3 inputs) | extrapolated mean s/run (all 133) | core-hours | wall-clock h on 8 vCPU (7 busy workers) |
|---|---|---|---|---|
| gplearn | 24.8/29.3/34.1 | 37.2 | 55 | 7.9 |
| hsm | 1.3/2.1/6.8 | 7.9 | 12 | 1.7 |
| pysr | 25.7/26.2/23.9 | 23.8 | 35 | 5.0 |
| sindy | 0.0/0.0/0.1 | 0.1 | 0 | 0.0 |
