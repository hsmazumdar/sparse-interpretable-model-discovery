@echo off
title Reproduce the result tables of the paper
cd /d "%~dp0"
call scripts\python.cmd || (pause & exit /b 1)
%PY% scripts\summarise_exp40.py
echo.
echo Source files: results\Exp40_MixedTypes\20261129_1507\results.csv and results\Exp40_MixedTypes\baselines\baselines.csv
pause
