#!/bin/bash
# waits for Exp32 full run to finish, then launches Exp32 full scoring and Exp33 workers 2-7
cd /workspace/pruning_merge/repo
while true; do
  n=$(ls results/Exp32_BigBank/runs/bigbank/*/*/*.json 2>/dev/null | wc -l)
  p=$(pgrep -f "exp29_run.py bigbank" | wc -l)
  if [ "$n" -ge 670 ] && [ "$p" -eq 0 ]; then break; fi
  if [ "$p" -eq 0 ]; then echo "exp32 workers gone with $n json" ; break; fi
  sleep 60
done
date; echo "exp32 done n=$n"
nohup ../venv/bin/python scripts/exp29_score.py results/Exp32_BigBank/runs results/Exp32_BigBank/scored.csv 60 4 > results/Exp32_BigBank/logs/score_full.log 2>&1 &
bash results/Exp33_Evolve/run.sh 2 3 4 5 6 7
