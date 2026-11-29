# Fix-cross-terms rerun (product bank, 2 x1*x2 units + per-weight step clip 0.1)
Same splits as Exp21 (Exp12 diag/cross/mixed, noise 0, seeds 1-10) and Exp22 (L1-L4 x noise 0/0.02/0.05, seeds 1-20).
150 dense epochs, prune factor 1.1, 5000 retrain updates, Pass E only for L1/diag. Scored by scripts/exp27_score.py (Exp25/Exp22 gates).

| task | noise | old HSM | new | diverged (new) |
|---|---|---|---|---|
| diag | 0 | 10/10 | 10/10 | 0 |
| cross | 0 | 0/10 | 10/10 | 0 |
| mixed | 0 | 0/10 | 10/10 | 0 |
| L1 | 0/0.02/0.05 | 20/20/20 | 20/20/20 | 0 |
| L2 | 0/0.02/0.05 | 20/18/18 | 20/20/20 | 0 |
| L3 | 0/0.02/0.05 | 0/0/0 (Exp25 product: 15/14/15) | 20/20/20 | 0 |
| L4 | 0/0.02/0.05 | 0/0/0 | 0/0/0 | 0 |

L4 still fails: the bank has no sin unit (the scorer requires sin in the export). This fix does not address it.
The clip value was chosen only on whether dense training stayed finite on the TRAINING split, L3 seeds 1-10. No test or validation data was used.
