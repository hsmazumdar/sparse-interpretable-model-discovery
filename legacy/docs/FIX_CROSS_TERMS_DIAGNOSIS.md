# Diagnosis: why HSM fails on cross terms (Exp21 cross/mixed, Exp22 L3)

Branch fix-cross-terms, box-only rerun (net8.0 console build of NnBpLib, same splits as Exp21/Exp22).

1. Structural cause (Exp12/21/22 bank): the operator bank has no unit that can form x1*x2.
   Types 4 and 7 square each input separately (z = b + sum w*y_i^2); METHOD.md says "There is no explicit x1x2 operator".
   Exp12 summary: cross/mixed struct 0%, explicit xy 0%, oracle diagonal R^2 0.026/0.372 vs full 1.000.
   Scoring requires x1*x2 to appear in the export, so these are 0/10 and 0/60 by construction.
   Pass E deliberately never installs a product.
2. Product unit exists (funno 8, Exp25) and raises L3 to 14-16/20, but 4-6/20 seeds still go non-finite.
3. Divergence mechanism (reproduced, L3 noise 0.02 seed 4, product bank): NaN occurs inside the FIRST dense epoch
   (sample 12). Trace: a square-linear unit (funno 7) fed by another funno-7 unit had its weight jump from ~1 to 16.9
   in one SGD step, then everything went NaN. Hidden layer is fully cascaded, so funno-7-of-funno-7 is quartic in x
   and the per-sample step eta*delta*y_src^2 has positive feedback with no saturation. L3 targets (up to ~7) give
   larger errors than L1/L2 (up to ~2-3), which is why the original bank diverged on 9-11/20 L3 seeds too.
   Exp25's fallback per-weight clip of 0.5 is too loose (dense-NaN on seeds 1-10: 2/10 and 4/10 at noise 0 / 0.05;
   unclipped 2/10 and 5/10). Clip 0.1 and 0.02: 0/10 in both.
4. Not the cause: export (Exp25 export check matched 710/710 finite seeds) or scoring (product named in export on 20/20 L3).

Fix: product units (funno 8, 2 units, input-wired x1*x2) in the bank plus a per-weight SGD step clip of 0.1 on all
dense and retrain updates. The clip value was picked using only one criterion: whether dense training on the TRAINING split
stays finite on L3 seeds 1-10 (noise 0 and 0.05). No validation or test loss was looked at.
