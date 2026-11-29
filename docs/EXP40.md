# Experiment 40 — protocol and definitions

Run used in the paper: `results/Exp40_MixedTypes/20261129_1507` (5 targets × 2 configurations × 30 seeds = 300 runs, 23.7 min in total).

## Targets (u = x − ½, v = y − ½; labels 0/1 from geometry only)

| Target | Positive class |
|---|---|
| circle | u² + v² ≤ 0.3² |
| ellipse | (u/0.4)² + (v/0.2286)² ≤ 1 (true C/A = 3.06) |
| line | y > 0.25 + 0.5 x |
| xor | u·v > 0 |
| ring | 0.18² ≤ u² + v² ≤ 0.38² |

2000 points uniform on [0,1]² (seed 777); per seed a stratified 70/15/15 train/validation/test split, saved in `data/`. The test split is used only for the reported accuracy.

## Networks and training

* Hidden rows 10,10 (ring: 10,10,10); connection fraction 40 %.
* Configurations: `mixed` (five types, equal shares) and `sigmoid` (all hidden neurons sigmoid). One seed fixes the candidate wiring for both.
* Per-sample SGD on ½(ŷ − t)², learning rate 0.05.
* At most 600 epochs (ring 2000), with a validation check every 10 epochs.
* On a plateau of 100 epochs (ring 300), restore the best network and halve the learning rate, down to 0.00625.
* Up to 3 starts with new initial weights if validation accuracy stays below 0.95. A net that never reaches 0.95 is "not trained" and is not pruned.

## Per-run columns in `results.csv`

| Columns | Meaning |
|---|---|
| `conns_built` | connections drawn |
| `conns0` | connections after the exact structural rules, before training |
| `conns` | connections at the end |
| `stop` | `converged`, `drift stop`, `10 rounds`, `refused: …` or `not trained …` |
| `quad_hidden` | quadratic neurons (`sqrt` or `sq`) in the final net |
| `ideal` | textbook form (see below) |
| `equiv` | equivalent form (see below) |
| `fit_cx`, `fit_cy`, `fit_ratio`, `fit_cross`, `grid_agree` | the conic fitted to the net's 0.5-contour |

## Equivalent form

* **Circle and ellipse:** test accuracy ≥ 0.95; grid agreement ≥ 0.97; at least one quadratic neuron and at most 4 hidden neurons; centre within 0.03 of (½, ½) in each coordinate; |C/A ÷ true − 1| ≤ 0.15; |B|/√|AC| ≤ 0.15.
* **Line:** the same accuracy conditions and no quadratic neuron.

## Textbook form

* **Circle and ellipse:** exactly one hidden quadratic neuron, 3 connections, no direct input–output connection, test accuracy ≥ 0.95.
* **Line:** no quadratic neuron, test accuracy ≥ 0.97.

## Baselines (`scripts/exp40_baselines.py`, seeds 1–10, same splits)

* **polylog:** L1 logistic regression on {x, y, x², xy, y²}, with C chosen on validation (best accuracy, then fewest terms).
* **gpsr:** gplearn `SymbolicClassifier` (+, −, ×; population 1000; 20 generations).
* **mlp:** 2-10-10-1 tanh/sigmoid network with Adam and iterative 20 % magnitude pruning with retraining, stopping at a validation drop of more than 1 point.

Each baseline's boundary is checked with the same conic fit. For polylog and gpsr the equivalent form also requires the true term set.

## Development history

Earlier runs of the same experiment (not in this repository) were used to develop the rules: start-of-training structural clean-up, refusal ceiling, gate cap, round loop, type simplification and restart schedule. `20261129_1507` is the final run after all of them were fixed.
