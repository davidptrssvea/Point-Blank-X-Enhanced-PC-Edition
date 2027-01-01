@echo off
setlocal
pushd "%~dp0" || exit /b 1
if not exist "PointBlankX.exe" (
  echo Run Build.ps1 first.
  pause
  exit /b 1
)
start "" "PointBlankX.exe"
popd
