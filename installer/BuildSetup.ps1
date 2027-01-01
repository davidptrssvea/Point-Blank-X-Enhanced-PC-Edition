[CmdletBinding()]
param([string]$Out,[switch]$Friends,[switch]$Tests)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$kind=if($Friends){'PointBlankX-ArcadeLeague'}else{'PointBlankX-PC-Preview'}
$exe=if($Friends){'PointBlankX-ArcadeLeague-Setup.exe'}else{'PointBlankX-Setup.exe'}
if(!$Out){$Out=Join-Path $root 'tests\tmp\setup-build'}
[void][IO.Directory]::CreateDirectory($Out)
$Out=(Resolve-Path -LiteralPath $Out).Path
$zip=Join-Path $Out "$kind.zip"
if((Test-Path -LiteralPath $zip) -or (Test-Path -LiteralPath "$Out\$exe")){throw 'Use a fresh build directory.'}
& "$root\Pack.ps1" -Path $zip -Friends:$Friends |ForEach-Object {"Verified package "+$_.Hash}
$cs="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
$options=@('/nologo','/optimize+','/codepage:65001','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll','/r:Microsoft.CSharp.dll',"/win32icon:$root\launcher\pbx.ico","/resource:$zip,payload.zip")
$options+="/win32manifest:$PSScriptRoot\Setup.manifest"
$options+=@("/r:$root\tools\Mono.Cecil.dll","$PSScriptRoot\Verification.cs","$PSScriptRoot\GameBuild.cs","$PSScriptRoot\GamePatch.cs")
if($Friends){$options+='/define:FRIEND'}
& $cs /target:winexe "/out:$Out\$exe" @options "$PSScriptRoot\Setup.cs" "$PSScriptRoot\Diagnostics.cs"
if($LASTEXITCODE){throw 'Setup compilation failed'}
if($Tests){
    & $cs /nologo /target:exe /r:System.Windows.Forms.dll /r:System.Drawing.dll "/win32manifest:$PSScriptRoot\Setup.manifest" "/out:$Out\SetupSmoke.exe" "$PSScriptRoot\SetupSmoke.cs"
    if($LASTEXITCODE){throw 'Setup smoke test compilation failed'}
    & $cs /target:exe /define:SETUP_TEST "/out:$Out\$kind-Checks.exe" @options "$PSScriptRoot\Setup.cs" "$PSScriptRoot\Diagnostics.cs" "$PSScriptRoot\SetupTests.cs"
    if($LASTEXITCODE){throw 'Setup checks compilation failed'}
    & "$Out\$kind-Checks.exe" --preview "$Out\$kind.png"
    if($LASTEXITCODE){throw 'Missing preview'}
    & "$Out\$kind-Checks.exe" --test-diagnostics "$Out\$kind-diagnostic-tests"
    if($LASTEXITCODE){throw 'Installer diagnostic tests failed'}
}
Get-FileHash -LiteralPath "$Out\$exe" |ForEach-Object {"Built $exe "+$_.Hash}
