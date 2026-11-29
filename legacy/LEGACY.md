# Legacy material (not the evidence for the current paper)

This folder keeps the results of earlier versions of the project, as they were before the move to random sparse networks of mixed neuron types (Experiment 40):

* `results/Exp01`–`Exp20`: fully connected heterogeneous graph, π experiments, ablations, manuscript gates (Sep 2026).
* `results/Exp21`–`Exp34`: same-split comparison with symbolic regression and SINDy, known laws, Kepler, operator extension, cross-term fix, SRBench pilot, shorter export, real data, larger operator bank, evolution, early exit (Oct–Nov 2026).
* `runs_archive/`: per-run JSON archives of Exp29–34.
* `scripts/`, `docs/`, `README.md` and `STATUS.md` belong to those versions.

The C# code that produced these results is no longer in `src/`, which holds only the current program. It is preserved in the git history: check out commit `f49c6ca` (the last commit before Experiment 40) to rebuild it.

```bash
git checkout f49c6ca
```
