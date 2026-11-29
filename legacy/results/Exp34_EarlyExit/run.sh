#!/bin/bash
# usage: run.sh METHOD NW W1 W2 ...   METHOD = evolve34 | evolve34_noee  (resumable; finished JSONs skipped)
cd /workspace/pruning_merge/repo
M=$1; NW=$2; shift 2
export PATH=$HOME/.dotnet:$PATH DOTNET_ROOT=$HOME/.dotnet
export E29_OUT=/workspace/pruning_merge/repo/results/Exp34_EarlyExit/runs OMP_NUM_THREADS=1 E34_BUDGET=${E34_BUDGET:-150}
[ "$M" = evolve34_noee ] && export E34_EE=0 E34_EXP=/workspace/pruning_merge/repo/results/Exp34_EarlyExit/experience_noee.json
for w in "$@"; do
  if pgrep -f "exp29_run.py $M .* $w $NW\$" >/dev/null; then echo "worker $M $w already running"; continue; fi
  nohup ../venv/bin/python scripts/exp29_run.py $M results/Exp32_BigBank/tasks_subset.txt $w $NW >> results/Exp34_EarlyExit/logs/${M}_w$w.log 2>&1 &
done
