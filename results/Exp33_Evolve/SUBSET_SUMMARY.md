# Exp33 evolve — subset results (134 runs, seed 23654, 67 problems x 2 noise)

Accuracy = test R2>0.999; symbolic = sympy check (60 s). Same tasks for all methods; hsm = Exp30 export; bigbank = Exp32. GA budget 40 s.

| method | overall acc/sym % | polynomial | non-polynomial | median s | sympy timeouts |
|---|---|---|---|---|---|
| bigbank | 88.1/7.5 (n=134) | 97.1/29.4 (n=34) | 85.0/0.0 (n=100) | 65.3 | 84 |
| evolve | 40.3/17.9 (n=134) | 94.1/55.9 (n=34) | 22.0/5.0 (n=100) | 39.1 | 2 |
| gplearn | 28.4/20.1 (n=134) | 52.9/47.1 (n=34) | 20.0/11.0 (n=100) | 28.2 | 16 |
| hsm | 85.8/20.1 (n=134) | 97.1/79.4 (n=34) | 82.0/0.0 (n=100) | 16.5 | 33 |
| pysr | 93.3/58.2 (n=134) | 100.0/94.1 (n=34) | 91.0/46.0 (n=100) | 22.8 | 1 |
| sindy | 46.3/18.7 (n=134) | 100.0/73.5 (n=34) | 28.0/0.0 (n=100) | 0.0 | 0 |

Non-polynomial laws recovered by evolve: feynman_II_15_4(0.01), feynman_II_15_4(0.0), feynman_I_18_12(0.01), feynman_I_18_12(0.0), feynman_I_39_11(0.0)
Non-polynomial laws recovered by PySR: 46

## Failure patterns
- Test R2 distribution (evolve): >0.999: 54; 0.99-0.999: 45; 0.9-0.99: 17; <0.9: 18. That gives 62 near-misses (0.9-0.999), mostly on non-polynomial laws.
- Budget-bound: the 40 s GA completes only ~5 generations (~73 evaluations) per run. Of the 80 failing runs, 22 were still improving best NMSE (>1%) in the final generation. Best fitness often plateaus from generation 2 on, so the population is too small or unsure, not only too short.
- Accuracy collapses versus hsm/bigbank (40% vs 86-88%). Correction (checked in code for Exp34): the export does not lose a fallback. `export_best` always keeps the exact network formula as a candidate, and evolve val NMSE tracks test R2. The small 2-5 type nets simply underfit where the larger HSM/bigbank nets approximate well. Evolve has no HSM fallback at all, which Exp34 adds. Non-polynomial accuracy is 22% vs 82%.
- Plus: polynomial symbolic 55.9% (vs bigbank 29.4%), first non-polynomial exact recoveries (5), and only 2 sympy timeouts (vs 84). Equations are much cleaner.

## Verdict
Evolving small unit mixes fixes the bigbank clutter and gives the first non-polynomial recoveries, but at 40 s it underfits. It is still below hsm on polynomial laws (55.9 vs 79.4) and far below PySR (58.2 overall).

## Exp34 fixes
1. Budget/population: 150-300 s or >=30 generations. Seed the population with the Exp30 hsm individual (poly bank), so evolve can never do worse than hsm. Add an hsm/network fallback (evolve had none) when no evolved equation passes validation.
2. Early exit with seed retrials keyed on curve type: kill diverging candidates after 1 seed, give plateaus 2 seeds, give noisy/oscillating ones 3-4 seeds. Spend the saved evaluations on more generations, with an experience table of unit-mix success by problem features.

