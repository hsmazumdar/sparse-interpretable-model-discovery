#!/bin/bash
# usage: run.sh TASKFILE  (resumable: finished per-run JSONs are skipped)
cd /workspace/pruning_merge/repo
export E29_OUT=/workspace/pruning_merge/repo/results/Exp32_BigBank/runs OMP_NUM_THREADS=1
for w in 0 1 2 3 4 5 6 7; do
  nohup ../venv/bin/python scripts/exp29_run.py bigbank $1 $w 8 > results/Exp32_BigBank/logs/bb_$(basename $1 .txt)_w$w.log 2>&1 &
done
