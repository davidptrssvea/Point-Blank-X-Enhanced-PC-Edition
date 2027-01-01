param([switch]$Tests)
$ErrorActionPreference='Stop'
$root = Split-Path -Parent $PSScriptRoot
$cs = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
$common = @('/nologo','/codepage:65001','/optimize+','/nowarn:0649','/r:System.Web.Extensions.dll','/r:System.Net.Http.dll','/r:System.Security.dll',"$PSScriptRoot\League.cs","$PSScriptRoot\Cabinet.cs")
$common += "$PSScriptRoot\ScoreFeed.cs"
if ((Test-Path -LiteralPath "$root\ArcadeLeague.txt" -PathType Leaf) -and
    (Test-Path -LiteralPath "$PSScriptRoot\LeaguePreset.cs" -PathType Leaf)) {
    $common += @('/define:ARCADE_LEAGUE',"$PSScriptRoot\LeaguePreset.cs")
}
& $cs /target:winexe /define:CABINET "/win32icon:$PSScriptRoot\pbx.ico" "/out:$root\PointBlankX.Direct.exe" @common
if ($LASTEXITCODE) {throw 'Cannot compile Direct Start'}
$fx = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\WPF"
$common += @("$PSScriptRoot\Arcade.cs",'/r:System.Xaml.dll',"/r:$fx\WindowsBase.dll","/r:$fx\PresentationCore.dll","/r:$fx\PresentationFramework.dll",
    "/resource:$PSScriptRoot\Home.xaml,home.xaml","$PSScriptRoot\TargetArt.cs","$PSScriptRoot\Scores.cs")
$hostDir=Join-Path $root 'league\online'
if (Test-Path -LiteralPath "$hostDir\Friends.cs" -PathType Leaf) {
    $common += @('/define:LEAGUE_HOST',"$hostDir\Friends.cs","/resource:$hostDir\Friends.xaml,friends.xaml")
}
& $cs /target:winexe "/win32icon:$PSScriptRoot\pbx.ico" "/out:$root\PointBlankX.exe" @common
if ($LASTEXITCODE) {throw 'Cannot compile launcher'}
if ($Tests) {
    $out = "$root\tests\tmp"
    [void][IO.Directory]::CreateDirectory($out)
    if ($common -contains '/define:LEAGUE_HOST') { $common += "$hostDir\HostChecks.cs" }
    & $cs /target:exe /main:Checks /define:PAIR_TEST "/out:$out\Checks.exe" @common "$root\tests\Checks.cs" "$root\RawPair.cs" "$root\Gamepad.cs"
    if ($LASTEXITCODE) {throw 'Cannot compile launcher tests'}
    & "$out\Checks.exe"
    if ($LASTEXITCODE) {throw 'Launcher checks failed'}
}
