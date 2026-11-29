# Pruning Chooses the Neurons

Code, data splits and per-run results for the paper

> **Pruning Chooses the Neurons: Recovering the Form of a Decision Boundary from a Random Sparse Network of Mixed Neuron Types**
> Himanshu S. Mazumdar, R&D Centre, Dharmsinh Desai University (manuscript under preparation; the manuscript itself is not in this repository).

A network is built at random: sparse forward connections (including connections that skip rows), and hidden neurons drawn in equal shares from five types: linear, sigmoid, centred sigmoid, quadratic sigmoid and square-linear. After training, a **gated pruning search** removes connections and whole neurons, merges relay neurons and replaces neurons by simpler types. A change is kept only if the retrained validation loss is not measurably worse than a reference measured by repeated retraining of the unchanged network. Nothing tells the method which neuron types a target needs; pruning chooses them.

![Circle, seed 1: trained mixed-type network (50 connections) and the pruned network (3 connections)](figures/fig1_net_before_after.png)

## Main result (Experiment 40, 30 seeds per row)

Five two-input targets on [0,1]²: circle, ellipse (true axis ratio 3.06), straight line, XOR and ring. The control is an all-sigmoid network pruned by the same procedure.

| Target | Types | Trained | Pruned | Connections before → after (median) | Test acc. | Kept a quadratic neuron | Equivalent form |
|---|---|---|---|---|---|---|---|
| Circle | mixed | 30 | 29 | 46 → **7** | 0.983 | 30/30 | **19/30** |
| Circle | sigmoid | 30 | 30 | 37 → 13 | 0.983 | 0/30 | 0/30 |
| Ellipse | mixed | 30 | 30 | 46.5 → **7** | 0.977 | 30/30 | **17/30** |
| Ellipse | sigmoid | 30 | 30 | 37 → 11.5 | 0.980 | 0/30 | 0/30 |
| Line | mixed | 30 | 30 | 46.5 → 3 | 0.993 | **7/30** | 23/30 |
| Line | sigmoid | 30 | 30 | 37 → 2 | 0.990 | 0/30 | 29/30 |
| XOR | mixed | 28 | 28 | 46.5 → **10** | 0.965 | 29/30 | – |
| XOR | sigmoid | 30 | 30 | 37 → 14 | 0.977 | 0/30 | – |
| Ring | mixed | **16** | **5** | 119 → 6 | 0.993 | 30/30 | – |
| Ring | sigmoid | 27 | 27 | 106 → 29 | 0.977 | 0/30 | – |

*Trained*: validation accuracy ≥ 0.95. *Pruned*: the pruning loop ended normally. Connections and accuracy are medians over pruned runs. *Equivalent form*: the decision boundary of the pruned net is the right conic (centre within 0.03, axis ratio within 15 %, no cross term), checked by fitting a conic to the net's own 0.5-contour. See [`docs/EXP40.md`](docs/EXP40.md) for every definition.

What the claims are, and where each number comes from:

1. **Pruning keeps quadratic neurons only where they are needed:** 30/30 circle and ellipse runs, but 7/30 straight-line runs (Fisher p = 1.7 × 10⁻¹⁰).
2. **The boundary has the right form:** 19/30 circle and 17/30 ellipse runs, against 0/30 for the sigmoid control. Median fitted axis ratio among them: 0.96 (true 1) and 3.15 (true 3.06). The ratio is never a label or a target.
3. **Smaller at equal accuracy:** circle, ellipse and XOR mixed nets are smaller than the sigmoid net of the same seed in 24/29, 25/30 and 23/28 seeds (paired Wilcoxon p = 1.3 × 10⁻⁴, 1.3 × 10⁻³, 2.7 × 10⁻⁴).
4. **Baselines on identical splits (seeds 1–10):** L1 polynomial logistic regression given exactly the right terms recovers the ellipse more precisely, but keeps x² and y² on the straight line in 10/10 runs and reaches only 0.770 on the ring. gplearn produces 52–136-node expressions with lower accuracy, and a magnitude-pruned 2-10-10-1 network keeps 41–94 weights.

**Limitations, stated in the paper as well:** mixed nets for the ring trained to standard in only 16/30 runs and finished pruning in only 5 (11 were refused by the safety ceiling), although those 5 reached 5–8 connections. The single-neuron textbook form appeared in only 3 of 60 circle/ellipse runs. The rules and thresholds were developed on earlier runs of the same five targets.

![Boundaries of four pruned mixed networks](figures/fig2_boundaries.png)

## Reproduce (Windows, double-click)

| Launcher | What it does | Needs |
|---|---|---|
| `1_Build.bat` | builds `src\NnPruneHsm.sln` (Release) | Visual Studio 2022 or Build Tools (.NET desktop, .NET Framework 4.8) |
| `2_Open_Interactive_Program.bat` | opens the program; *Sel Net → Partly Conn* (answer Yes to mixed types), train, type `auto` in the Prune box | as above |
| `3_Quick_Check_1_minute.bat` | 12 runs (circle and line, 3 seeds, both settings) and opens the result folder | as above |
| `4_Run_Full_Experiment_40.bat` | all 300 runs of the paper (about 25 min); `results.csv` should match the saved run except for timings | as above |
| `5_Reproduce_Paper_Tables.bat` | recomputes both result tables of the paper from the saved CSVs | Python 3 (packages installed on first use) |
| `6_Make_Figures.bat` | redraws `figures\` from the CSVs and the exported equations | Python 3 |
| `7_Run_Baselines.bat` | reruns the three baselines on the saved splits (seeds 1–10) | Python 3 + gplearn (installed on first use) |

Launchers 2–4 build the program first if it is not built yet. New runs are written to `src\Results\Exp40_MixedTypes\<date_time>\`; the run used in the paper is kept in `results\`. Every run is seeded (connections, neuron types, weights, data split).

Command-line options of the experiment: `NnPruneHsm.exe --exp40 [--seeds 30] [--targets circle,ellipse,line,xor,ring] [--configs mixed,sigmoid] [--layers 10,10] [--pct 40] [--samples 2000]`. On Linux or macOS the Python scripts run directly, e.g. `python scripts/summarise_exp40.py`.

## Repository layout

| Path | Contents |
|---|---|
| `src/NnPruneHsm/` | C# source (.NET Framework 4.8). Network: `NnBpLib/VnnBpNet.cs`; gated pruning: `NnBpLib/PruneGate.cs`; experiment: `NnBpLib/Exp40Runner.cs` |
| `results/Exp40_MixedTypes/20261129_1507/` | The paper's run: `results.csv` (one row per run), `summary.md`, `STATUS.txt` (console log), one folder per run with `auto_prune_log.csv` (every attempted change), `dense_equation.txt` and `final_equation.txt`; `data/` holds the exact train/val/test splits |
| `results/Exp40_MixedTypes/baselines/` | `baselines.csv` for seeds 1–10. The splits are identical to `20261129_1507/data` (same generator and seeds) |
| `1_…7_*.bat` | launchers (see above) |
| `scripts/` | `exp40_baselines.py`, `summarise_exp40.py`, `make_figures.py`, `neteq.py`, and the launchers' helpers `build.cmd`, `python.cmd` |
| `figures/` | The four figures of the paper |
| `docs/EXP40.md`, `docs/METHOD.md` | Protocol, definitions and the pruning algorithm |
| `legacy/` | Earlier versions of this project (Experiments 01–34: fully connected heterogeneous graph, polynomial export, SINDy/PySR comparisons, SRBench pilot, real data). Kept for the record; it is **not** the evidence for the current paper. See [`legacy/LEGACY.md`](legacy/LEGACY.md) |

## Licence

MIT, see `LICENSE`.
