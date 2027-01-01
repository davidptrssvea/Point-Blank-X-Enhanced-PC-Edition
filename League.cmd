@echo off
setlocal
set PYTHONUTF8=1
pushd "%~dp0league" || exit /b 1
python admin.py
if errorlevel 1 pause
popd
