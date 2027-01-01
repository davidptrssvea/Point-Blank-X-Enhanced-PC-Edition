@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "compiler=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
set "edition=MANUAL"
if exist "ArcadeLeague.txt" if exist "launcher\LeaguePreset.cs" set "edition=MANUAL,FRIEND"
if not exist "%compiler%" (
  echo Repair or install .NET Framework 4.8 and try again.
  set "rc=1"
  goto finish
)
"%compiler%" /nologo /target:exe /define:%edition% /codepage:65001 /optimize+ /out:PointBlankX.Build.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.CSharp.dll /r:tools\Mono.Cecil.dll /win32manifest:installer\Setup.manifest installer\Setup.cs installer\Manual.cs installer\Diagnostics.cs installer\Verification.cs installer\GameBuild.cs installer\GamePatch.cs
if errorlevel 1 (
  set "rc=1"
  goto finish
)
".\PointBlankX.Build.exe" %*
set "rc=%errorlevel%"
:finish
popd
if "%~1"=="" pause
exit /b %rc%
