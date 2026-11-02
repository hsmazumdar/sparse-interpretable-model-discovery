# Exp34 early exit — subset results (134 runs, seed 23654, 67 problems x 2 noise)

Accuracy = test R2>0.999; symbolic = sympy (60 s). evolve34 = GA + curve-typed early exit with seed retrials + experience table, 150 s budget, Exp30 HSM seeded + validation-chosen fallback. evolve = Exp33, bigbank = Exp32, hsm = Exp30 export.

| method | overall acc/sym % | polynomial | non-polynomial | median s | sympy timeouts |
|---|---|---|---|---|---|
| bigbank | 88.1/7.5 (n=134) | 97.1/29.4 (n=34) | 85.0/0.0 (n=100) | 65.3 | 84 |
| evolve | 40.3/17.9 (n=134) | 94.1/55.9 (n=34) | 22.0/5.0 (n=100) | 39.1 | 2 |
| evolve34 | 86.6/23.1 (n=134) | 100.0/76.5 (n=34) | 82.0/5.0 (n=100) | 129.2 | 22 |
| evolve34_noee (ablation: early exit off, same 150 s) | 86.6/26.9 (n=134) | 100.0/85.3 (n=34) | 82.0/7.0 (n=100) | 126.0 | 18 |
| gplearn | 28.4/20.1 (n=134) | 52.9/47.1 (n=34) | 20.0/11.0 (n=100) | 28.2 | 16 |
| hsm | 85.8/20.1 (n=134) | 97.1/79.4 (n=34) | 82.0/0.0 (n=100) | 16.5 | 33 |
| pysr | 93.3/58.2 (n=134) | 100.0/94.1 (n=34) | 91.0/46.0 (n=100) | 22.8 | 1 |
| sindy | 46.3/18.7 (n=134) | 100.0/73.5 (n=34) | 28.0/0.0 (n=100) | 0.0 | 0 |

Non-polynomial laws recovered by evolve34 (5): feynman_III_17_37(0.0), feynman_II_15_4(0.01), feynman_II_15_4(0.0), feynman_I_18_12(0.0), feynman_I_25_13(0.0)

Non-polynomial laws recovered by evolve (5): feynman_II_15_4(0.01), feynman_II_15_4(0.0), feynman_I_18_12(0.01), feynman_I_18_12(0.0), feynman_I_39_11(0.0)

Non-polynomial laws recovered by pysr (46): feynman_III_15_14(0.01), feynman_III_15_14(0.0), feynman_III_15_27(0.01), feynman_III_15_27(0.0), feynman_III_7_38(0.01), feynman_III_7_38(0.0), feynman_II_10_9(0.01), feynman_II_10_9(0.0), feynman_II_34_29a(0.01), feynman_II_34_29a(0.0), feynman_II_34_2a(0.01), feynman_II_34_2a(0.0), feynman_II_38_14(0.01), feynman_II_38_14(0.0), feynman_II_3_24(0.01), feynman_II_3_24(0.0), feynman_II_4_23(0.01), feynman_II_4_23(0.0), feynman_II_8_7(0.01), feynman_II_8_7(0.0), feynman_I_12_4(0.01), feynman_I_12_4(0.0), feynman_I_18_12(0.01), feynman_I_18_12(0.0), feynman_I_25_13(0.01), feynman_I_25_13(0.0), feynman_I_27_6(0.01), feynman_I_27_6(0.0), feynman_I_29_4(0.01), feynman_I_29_4(0.0), feynman_I_34_1(0.01), feynman_I_34_1(0.0), feynman_I_39_11(0.01), feynman_I_39_11(0.0), feynman_I_47_23(0.01), feynman_I_47_23(0.0), feynman_I_6_2a(0.0), strogatz_bacres1(0.0), strogatz_bacres2(0.0), strogatz_barmag1(0.01), strogatz_barmag1(0.0), strogatz_barmag2(0.0), strogatz_glider1(0.01), strogatz_glider1(0.0), strogatz_shearflow2(0.01), strogatz_shearflow2(0.0)

## Early-exit stats (evolve34, 134 runs)
- Curve classes seen: {'plateau': 2545, 'slow': 12985, 'fast': 18792, 'noisy': 144, 'divergent': 13}
- Kills by class: {'plateau': 538, 'noisy': 2, 'divergent': 3} (total 543)
- Seed retrials: 1175; rescued by retrial: 441
- Generations: median 13, min 1, max 19 (Exp33 ~5)
- Final model chosen: {'evolve': 57, 'hsm': 77}

## Notes
- New non-polynomial recoveries vs Exp33: feynman_III_17_37(0.0), feynman_I_25_13(0.0). Lost vs Exp33: I_18_12(0.01), I_39_11(0.0).
- Exp34 vs Exp30 hsm: +0.8 acc, +3.0 sym overall; polynomial sym 76.5 vs 79.4 (slightly lower); non-poly sym 5.0 vs 0.0. Median runtime 129 s vs 16.5 s (budget-bound).
- Still far below PySR (58.2 sym overall, 46.0 non-poly). HSM fallback chosen in 77/134 runs.
- Effect of early exit itself (ablation evolve34_noee, 0 kills, median 17 generations, fallback chosen 67/134): symbolic 26.9% vs 23.1% with early exit; accuracy equal (86.6%). Early exit did NOT help on this subset; the retrials consumed budget that the plain GA used for more generations. Non-poly laws recovered by noee: II_15_4, II_15_5, I_18_12 (both noise), III_17_37.
