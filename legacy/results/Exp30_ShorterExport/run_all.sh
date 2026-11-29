#!/bin/bash
cd /workspace/pruning_merge/repo
export PATH=$HOME/.dotnet:$PATH DOTNET_ROOT=$HOME/.dotnet E30_EXPORT=1 E29_HSM_ARGS="--tol 1e-4 --nosig 1" \
  E29_OUT=/workspace/pruning_merge/repo/results/Exp30_ShorterExport/runs E29_SCRATCH=/workspace/pruning_merge/e30_scratch
for w in 0 1 2 3 4 5 6; do
  nohup ../venv/bin/python scripts/exp29_run.py hsm results/Exp29_SRBench_Pilot/tasks_pilot.txt $w 7 > results/Exp30_ShorterExport/logs/hsm_w$w.log 2>&1 &
done
