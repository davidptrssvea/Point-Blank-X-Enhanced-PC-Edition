@echo off
setlocal
pushd "%~dp0" || exit /b 1
if "%~1"=="" (
  powershell.exe -NoProfile -STA -File "%~dp0Build.ps1" -PickSource
) else (
  powershell.exe -NoProfile -STA -File "%~dp0Build.ps1" -Source "%~f1"
)
if errorlevel 1 (
  echo Build failed. See ArcadeLeague.txt or README.md.
  pause
  exit /b 1
)
if exist "PC\PBX100-2-NA-MPR0-A63.exe" echo Done. Launch PointBlankX.exe.
if exist "PointBlankX.Direct.exe" echo Arcade cabinets can use PointBlankX.Direct.exe for a direct start.
popd
pause
