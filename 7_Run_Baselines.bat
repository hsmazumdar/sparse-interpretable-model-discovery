@echo off
title Baselines on the saved splits (seeds 1-10)
cd /d "%~dp0"
call scripts\python.cmd || (pause & exit /b 1)
%PY% -c "import gplearn" >nul 2>nul || %PY% -m pip install --user gplearn
echo Running L1 polynomial logistic regression, gplearn and a magnitude-pruned MLP on seeds 1-10 (a few minutes).
echo Output: results\Exp40_MixedTypes\20261129_1507\baselines.csv  (compare with results\Exp40_MixedTypes\baselines\baselines.csv)
%PY% scripts\exp40_baselines.py results\Exp40_MixedTypes\20261129_1507 10
pause
