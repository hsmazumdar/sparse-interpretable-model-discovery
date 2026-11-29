@echo off
title NnPruneHsm - interactive program
cd /d "%~dp0"
call scripts\build.cmd || (pause & exit /b 1)
echo Starting the interactive program.
echo   Sel Net ^> Partly Conn: give the connection percentage (e.g. 40) and answer Yes to mixed neuron types.
echo   Train the net, then type  auto  in the Prune box and press Prune to run the gated pruning search.
start "" "src\NnPruneHsm\bin\Release\NnPruneHsm.exe"
