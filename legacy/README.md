# Sparse Interpretable Model Discovery

Heterogeneous neural graph → validation-constrained prune–retrain–rollback → exported equation.

This repository holds the `.NET Framework 4.0` Client (x86) implementation (`src/NnPruneHsm`) and archived seed logs, tables, and figures. The unpublished manuscript is **not** included.

It is not ordinary weight compression. The measured claim is whether the pruned graph recovers **both structure and coefficients**, with equation-vs-network fidelity.

## Frozen vs live

| Path | Meaning |
|------|---------|
| `STATUS.md` | Live dashboard (Exp01–20 complete; prior-art freeze) |
| `docs/SUCCESS_CRITERIA.md` | Pre-registered gates (Exp18 freeze) |
| `docs/PI_NEVER_OBJECTIVE.md` | π is never a train/prune objective |
| `docs/PRIOR_ART.md` | Appendix A item 10 — literature freeze |
| `docs/RECONCILIATION.md` | V02 results ↔ claims audit |
| `docs/METHOD.md` | Operators, prune rule, Pass-E strip |
| `docs/CHECKPOINT_RESUME.md` | Short resume (no paper file) |
| `results/` | Authoritative run folders (never invent numbers) |
| `src/NnPruneHsm/` | C# source used for Exp01–25 (no `bin` / `obj`) |
| `scripts/` | Python Exp11/14–25 helpers + Exp02 reproduce wrapper |

**π is never used to generate labels.** Pixel counts and perimeters come from geometry or Monte Carlo. π is scored only after a model is frozen (Exp19).

## Reproduce Experiment 02 (area law \(A = b + k r^2\))

Requirements: Windows, .NET Framework 4.0 Client, MSBuild.

```powershell
.\scripts\reproduce_exp02.ps1
```

Or:

```powershell
cd src\NnPruneHsm
msbuild NnPruneHsm.csproj /p:Configuration=Debug /p:Platform=x86
.\bin\Debug\NnPruneHsm.exe --exp02 --out ..\..\results\Exp02_PiArea
```

CLI in this snapshot: `--exp01` … `--exp20`, `--exp22`, `--exp23`, `--exp25` (Exp14–25 also have Python entry points under `scripts/`).

## Experiment status

| Exp | Result folder | Headline |
|-----|---------------|----------|
| 01 Circle | `results/Exp01_CircleBoundary/` | 30/30 canonical; mean test acc 93.57% vs no-quad 82.02% |
| 02 Area | `results/Exp02_PiArea/` | 30/30; \|k−π\|/π ≈ 0.0017% |
| 03 Circumference | `results/Exp03_Circumference/` | 60/60 form; ~5.46% digitization bias vs 2π |
| 04 Stochastic | `results/Exp04_StochasticPi/` | 87/90; error falls with N |
| 05 Synthetics | `results/Exp05_SyntheticRecovery/` | 150/150 structure |
| 06 Noise | `results/Exp06_Noise/` | 250/250 structure |
| 07 Operators | `results/Exp07_OperatorAblation/` | Model A 0/15 vs E 15/15 |
| 08 Retrain | `results/Exp08_PruningAblation/` | 0% / 0% / 8% / 67% / 100% |
| 09 Size | `results/Exp09_NetworkSize/` | 99/100 |
| 10 Tolerance | `results/Exp10_PruneTolerance/` | Pareto vs factor |
| 11 Baselines | `results/Exp11_Baselines/` | HSM 10/10 without FE; poly2 only with prior r² |
| 12 Cross-product | `results/Exp12_CrossProduct/` | 0% exact xy; 30/30 limitation_ok |
| 13 Export | `results/Exp13_EquationExport/` | fidelity+manual 13/13 |
| 14–15 | `results/Exp14_Reproducibility/`, `Exp15_ManuscriptTables/` | Archive audit + Tables A–J |
| 16 Figures | `results/Exp16_Figures/` | 11 PNG/PDF from CSVs |
| 17–20 | `results/Exp17_Statistics/` … `Exp20_ManuscriptGates/` | CIs; criteria; π-policy; 10/10 gates |
| 21 Same-split Exp12 | `results/Exp21_SymbolicSameSplit/` | diag: graph 10/10, SINDy 10/10; cross/mixed: graph 0/10, SINDy 10/10 |
| 22 Known laws | `results/Exp22_KnownLaws/` | σ=0: L1 20/20, L2 20/20, L3 0/20, L4 0/20 (graph); SINDy 20/20/20/0; gplearn+sin wins L4 |
| 23 Kepler | `results/Exp23_Kepler/` | log–log 20/20, gplearn 15/20, SINDy 0/20, graph 0/20 |
| 24 SINDy libraries | `results/Exp24_SINDyLibraryMismatch/` | L1/L2 need x1², x2² in the library (0/20 without, 20/20 with) |
| 25 Product/power | `results/Exp25_OperatorExtension/` | L3 0/20 → 14–16/20 with a fixed x1·x2 feature; Kepler 2/20 with power path; export check 710/710 |

`results/SUMMARY_Exp24_25.md` summarises Exp24–25. For Exp21–25 only the cell-level files are mirrored (`seed_logs.csv`, `PROTOCOL.md`, `INDEX.md`, `headline.txt`, `CLIP.txt`, and small supporting CSVs); the per-seed folders (splits, predictions, exports) stay in the research tree. In those logs the method value `hsm` is the heterogeneous quadratic neural graph (HQNG).

Do not treat a best seed as the result. Structure-recovery **frequency** is the headline metric. Denominators retain every planned run.

## Novelty (do not over-claim)

Surviving wording is the **joint** prune–retrain–rollback pipeline on a mixed linear/sigmoid/quadratic graph with equation-vs-network fidelity (`docs/PRIOR_ART.md`). Closest neighbours: EQL/EQL÷, SymbolNet (2024), PruneSymNet (2024), KAN (2024). Exp11 did **not** run PySR/EQL/KAN.

## Known archive gaps

`results/Exp14_Reproducibility/GAP_REPORT.md` lists missing per-seed files (often `predictions.csv` / `config.json` on later experiments). Exp02 seed packs are complete. Exp20 “missing=0” refers to the minimum gate file list, not every Exp14 filename.

## Exp27–34: cross terms, SRBench pilot, shorter export, real data, many-operator extension

Python 3 environment: `numpy`, `torch`, `sympy`, `pysr==2.7.2`, `pysindy`, `gplearn`, `pmlb` (SRBench data). The C# runner for Exp27–31 is `src/NnPruneHsm` (`Exp29Runner.cs`; build as above, or with Mono/`dotnet` using `results/Exp29_SRBench_Pilot/patches/`).
Accuracy = test R² > 0.999; symbolic = SymPy equivalence with the true law (SRBench rule, 60 s limit, timeout = miss). The test split is never read during training, pruning, export or selection.

| Exp | Result folder | Headline |
|-----|---------------|----------|
| 27 Product bank + step clip | `results/Exp27_FixCrossTerms/` | cross/mixed 0/10 → 10/10; L3 product law 0/20 → 20/20 at noise 0/0.02/0.05; 0 diverged |
| 28 Sine unit | `results/Exp28_SineUnit/` | not adopted: sin(x) not identifiable from its cubic Taylor form on [−1, 1] |
| 29 SRBench pilot | `results/Exp29_SRBench_Pilot/` | 67 Feynman/Strogatz problems (≤3 inputs), 5 seeds × noise 0/0.01 = 670 runs/method. acc/sym %: HSM 79.7/0.3, PySR 90.6/56.6, SINDy 46.0/19.9, gplearn 28.1/19.6 |
| 30 Shorter export | `results/Exp30_ShorterExport/` | HSM 84.5/19.1; polynomial laws 97.1/75.3 (PySR 93.5, SINDy 78.2 sym); non-polynomial 0 sym. Median 18.6 s vs PySR 22.7 s |
| 31 Real data | `results/Exp31_RealData/` | Kepler (log form) and Boyle exact in 19/20 runs each; raw Kepler 1/20 (PySR 18/20). ~0.4 s vs ~14 s for PySR |
| 32 Big unit bank | `results/Exp32_BigBank/` | 29 smooth unit types in one pruned net. 134-run subset: 88.1/7.5 (Exp30 85.8/20.1) — more operators alone hurt symbolic recovery |
| 33 GA of small typed nets | `results/Exp33_Evolve/` | 40.3/17.9; first exact non-polynomial recoveries (II_15_4, I_18_12, I_39_11) |
| 34 GA + early exit | `results/Exp34_EarlyExit/` | experience-weighted early exit with K seed retrials by error-curve class: 86.6/23.1, non-poly sym 5.0 (PySR 46.0); 1,175 retrials, 441 rescued; median 13 generations; HSM fallback chosen in 77/134. Ablation without early exit (same budget): 86.6/26.9, non-poly sym 7.0, median 17 generations: the early exit did not help on this subset. |

Design of Exp32–34: `results/Exp32_34_Design.md`. Per-run JSON for Exp29–34 is in `runs_archive/*.tar.gz` (extract into the result folder before rescoring).

Reproduce (scripts assume the checkout at `/workspace/pruning_merge/repo` with a venv at `../venv`; edit the `cd`/`E29_OUT` lines in the `run*.sh` files for another location; `PY` = that Python):
```bash
PY scripts/exp29_data.py                                    # fetch SRBench pilot problems (PMLB)
bash results/Exp30_ShorterExport/run_all.sh                 # HSM Exp30 export on the pilot (needs the C# runner)
bash results/Exp32_BigBank/run.sh results/Exp32_BigBank/tasks_subset.txt
bash results/Exp33_Evolve/run.sh 0 1 2 3                    # worker ids
bash results/Exp34_EarlyExit/run.sh evolve34 4 0 1 2 3      # main run (4 workers)
bash results/Exp34_EarlyExit/run.sh evolve34_noee 4 0 1 2 3 # ablation without early exit
PY scripts/exp29_score.py results/Exp34_EarlyExit/runs results/Exp34_EarlyExit/scored.csv 60 4
PY scripts/exp34_summary.py evolve34_noee
```
Results are pilot-scale (≤3 inputs, two noise levels; Exp32–34 one seed per problem) and exploratory. PySR remains more accurate overall and on non-polynomial laws.
