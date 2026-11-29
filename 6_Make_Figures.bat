@echo off
title Redraw the figures of the paper
cd /d "%~dp0"
call scripts\python.cmd || (pause & exit /b 1)
%PY% scripts\make_figures.py && start "" figures
pause
