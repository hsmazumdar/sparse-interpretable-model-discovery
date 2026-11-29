@echo off
title NnPruneHsm - quick check (Experiment 40, 3 seeds, circle and line)
cd /d "%~dp0"
call scripts\build.cmd || (pause & exit /b 1)
echo Quick check: 3 seeds x circle, line x mixed, sigmoid = 12 runs (about one minute).
echo Expected: mixed circle nets end at a few connections and keep a quadratic neuron; line nets mostly do not.
echo.
src\NnPruneHsm\bin\Release\NnPruneHsm.exe --exp40 --seeds 3 --targets circle,line
echo.
echo Results: src\Results\Exp40_MixedTypes\  (newest folder: summary.md, results.csv, one folder per run)
for /f "delims=" %%d in ('dir /b /ad /o-d "src\Results\Exp40_MixedTypes" 2^>nul') do (start "" "src\Results\Exp40_MixedTypes\%%d" & goto :done)
:done
pause
