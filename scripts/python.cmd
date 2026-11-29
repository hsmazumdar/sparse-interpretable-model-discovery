@echo off
rem Shared helper: finds Python 3 and installs the packages the scripts need (once).
set "PY="
where py >nul 2>nul && set "PY=py -3"
if not defined PY where python >nul 2>nul && set "PY=python"
if not defined PY (
  echo Python 3 was not found. Install it from https://www.python.org/downloads/ and tick "Add python.exe to PATH".
  exit /b 1
)
%PY% -c "import numpy, pandas, scipy, matplotlib, sklearn" >nul 2>nul
if errorlevel 1 (
  echo Installing numpy, pandas, scipy, matplotlib, scikit-learn ...
  %PY% -m pip install --user numpy pandas scipy matplotlib scikit-learn
)
exit /b 0
