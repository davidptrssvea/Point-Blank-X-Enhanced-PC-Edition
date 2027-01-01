[CmdletBinding()]
param([string]$Path, [switch]$Friends, [switch]$ListFiles)
$ErrorActionPreference = 'Stop'
if (!$Path) {
    $fileName = if ($Friends) { 'PointBlankX-ArcadeLeague.zip' } else { 'PointBlankX-PC-Preview.zip' }
    $Path = Join-Path $PSScriptRoot $fileName
}
# Explicit list only. No user data, invitations, original game files, logs or binaries from the game.
$include = @(
    'README.md','RELEASE.md','TESTS.md','preview/local-initials.png','preview/initials.png','preview/setup.png',
    'Build.cmd','Play.cmd','League.cmd','Build.ps1','A63.sha256','Desktop.ps1',
    'Desktop.cs','RawPair.cs','Gamepad.cs','ScoreEvents.cs','Setting.ini','Pack.ps1',
    'tools/Mono.Cecil.dll','tools/Mono.Cecil-LICENSE.txt',
    'launcher/Arcade.cs','launcher/League.cs','launcher/BuildLauncher.ps1',
    'league/board.css','league/board.js','league/index.html','league/server.py','league/admin.py',
    'league/test_league.py','league/Caddyfile.example','league/requirements.txt',
    'tests/Checks.cs','tests/Probe.cs','tests/Instrument.ps1','tests/roundtrip.py'
)
if ($Friends) {
    $include = @('ArcadeLeague.txt','Build.cmd','Play.cmd','Build.ps1','A63.sha256','Desktop.ps1',
                 'Desktop.cs','RawPair.cs','Gamepad.cs','ScoreEvents.cs','Setting.ini',
                 'tools/Mono.Cecil.dll','tools/Mono.Cecil-LICENSE.txt',
                 'launcher/Arcade.cs','launcher/League.cs','launcher/LeaguePreset.cs','launcher/BuildLauncher.ps1')
}
$include += @('A63Check.ps1','A63.media.sha256','launcher/Home.xaml','launcher/Scores.cs','launcher/TargetArt.cs','launcher/Cabinet.cs','launcher/ScoreFeed.cs','launcher/pbx.ico','GameHud.cs')
if ($ListFiles) { return $include }
Add-Type -AssemblyName System.IO.Compression.FileSystem
if ((Get-FileHash -LiteralPath "$PSScriptRoot\tools\Mono.Cecil.dll").Hash -ne '7AE470288FFF4A402899C254D0A76CEFEF55877F5C54F96E83C797CC5BB6E2F6') { throw 'Unexpected tooling.' }
foreach ($name in $include) {
    $file = Get-Item -LiteralPath "$PSScriptRoot\$name"
    if ($file.Attributes -band [IO.FileAttributes]::ReparsePoint -or $file.Length -gt 500000) {throw "Unexpected file: $name"}
    if (!$Friends -and $file.Extension -notin '.dll','.png','.ico' -and
        [IO.File]::ReadAllText($file.FullName) -match '(?i)\.workers[.]dev\b|[a-z]:\\(?:Users|Downloads)\\') {
        throw "Local path or private league address in $name"
    }
}
$zip = [IO.Compression.ZipFile]::Open($Path, [IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($name in $include) {
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, "$PSScriptRoot\$name", "PointBlankX/$name")
    }
} finally { $zip.Dispose() }
$zip = [IO.Compression.ZipFile]::OpenRead($Path)
try {
    if ($zip.Entries.Count -ne $include.Count) { throw 'Incomplete package' }
    foreach ($item in $zip.Entries) {
        $name = $item.FullName.Substring('PointBlankX/'.Length)
        if ($name -notin $include) { throw "Unexpected file: $name" }
        $contents = $item.Open()
        try {
            if ((Get-FileHash -InputStream $contents).Hash -ne (Get-FileHash -LiteralPath "$PSScriptRoot\$name").Hash) {
                throw "Content mismatch: $name"
            }
        } finally { $contents.Dispose() }
    }
} finally { $zip.Dispose() }
Get-FileHash -LiteralPath $Path
