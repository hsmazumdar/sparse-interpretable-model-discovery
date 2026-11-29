@echo off
rem Shared helper: builds src\NnPruneHsm.sln (Release) if the program is missing or if called with "force".
rem Used by the launcher .bat files in the repository root.
set "ROOT=%~dp0.."
set "EXE=%ROOT%\src\NnPruneHsm\bin\Release\NnPruneHsm.exe"
if exist "%EXE%" if /i not "%~1"=="force" exit /b 0
set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
set "MSB="
if exist "%VSWHERE%" for /f "usebackq delims=" %%i in (`"%VSWHERE%" -latest -requires Microsoft.Component.MSBuild -find MSBuild\**\Bin\MSBuild.exe`) do set "MSB=%%i"
if not defined MSB (
  echo MSBuild was not found. Install Visual Studio 2022 or its Build Tools with the .NET desktop workload,
  echo or open src\NnPruneHsm.sln in Visual Studio and build the Release configuration.
  exit /b 1
)
echo Building NnPruneHsm (Release) ...
"%MSB%" "%ROOT%\src\NnPruneHsm.sln" /t:Rebuild /p:Configuration=Release /v:minimal /nologo
if errorlevel 1 (echo Build failed. & exit /b 1)
if not exist "%EXE%" (echo Build finished but %EXE% was not found. & exit /b 1)
echo Build OK.
exit /b 0
