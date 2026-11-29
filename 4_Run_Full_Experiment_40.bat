@echo off
title NnPruneHsm - full Experiment 40 (300 runs, about 25 minutes)
cd /d "%~dp0"
call scripts\build.cmd || (pause & exit /b 1)
echo Full Experiment 40: 5 targets x 2 neuron-type settings x 30 seeds = 300 runs (about 25 minutes on a desktop PC).
echo Every run is seeded, so results.csv should match results\Exp40_MixedTypes\20261129_1507\results.csv
echo (apart from the timing column).
echo.
src\NnPruneHsm\bin\Release\NnPruneHsm.exe --exp40 %*
echo.
echo Results: src\Results\Exp40_MixedTypes\  (newest folder)
pause
