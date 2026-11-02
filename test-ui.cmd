@echo off
setlocal
cd /d "%~dp0"

set "DOTNET_CLI_HOME=%CD%\.tmp\dotnet"
set "NUGET_PACKAGES=%CD%\.tmp\nuget"
set "DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "DOTNET_NOLOGO=1"
set "MSBuildEnableWorkloadResolver=false"
set "MSBUILDDISABLENODEREUSE=1"

if not exist ".tmp\dotnet" mkdir ".tmp\dotnet" >nul 2>nul
if not exist ".tmp\nuget" mkdir ".tmp\nuget" >nul 2>nul

dotnet build "src\TaskPupu\TaskPupu.csproj" -c Release -v:minimal
if errorlevel 1 exit /b 1

powershell.exe -NoProfile -ExecutionPolicy Bypass -File "tests\ui-smoke.ps1"
if errorlevel 1 exit /b 1

endlocal
