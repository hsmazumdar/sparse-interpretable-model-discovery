#!/bin/bash
# usage: run.sh W1 W2 ...  (8-way split of tasks_subset; resumable, finished JSONs skipped)
cd /workspace/pruning_merge/repo
export E29_OUT=/workspace/pruning_merge/repo/results/Exp33_Evolve/runs OMP_NUM_THREADS=1 E33_BUDGET=${E33_BUDGET:-40}
for w in "$@"; do
  nohup ../venv/bin/python scripts/exp29_run.py evolve results/Exp32_BigBank/tasks_subset.txt $w 8 >> results/Exp33_Evolve/logs/w$w.log 2>&1 &
done
