#!/bin/bash
cd /workspace/pruning_merge/repo
export PATH=$HOME/.dotnet:$PATH DOTNET_ROOT=$HOME/.dotnet E30_EXPORT=1 E29_HSM_ARGS="--tol 1e-4 --nosig 1" \
  E29_DATA=/workspace/pruning_merge/exp31_splits E29_OUT=/workspace/pruning_merge/repo/results/Exp31_RealData/runs \
  E29_SCRATCH=/workspace/pruning_merge/e31_scratch
T=results/Exp31_RealData/tasks.txt; L=results/Exp31_RealData/logs
nohup ../venv/bin/python scripts/exp29_run.py hsm $T 0 1 > $L/hsm.log 2>&1 &
nohup ../venv/bin/python scripts/exp29_run.py sindy $T 0 1 > $L/sindy.log 2>&1 &
for w in 0 1 2; do nohup ../venv/bin/python scripts/exp29_run.py gplearn $T $w 3 > $L/gp_w$w.log 2>&1 &
  nohup ../venv/bin/python scripts/exp29_run.py pysr $T $w 3 > $L/pysr_w$w.log 2>&1 & done
