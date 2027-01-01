@echo off
setlocal
pushd "%~dp0" || exit /b 1
if not exist "PointBlankX.exe" (
  echo Run setup or Build.cmd first.
  pause
  exit /b 1
)
start "" "PointBlankX.exe"
popd
