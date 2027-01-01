[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$Out)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$Out=(Resolve-Path -LiteralPath $Out).Path
$setup=Join-Path $Out 'PointBlankX-Setup.exe'
$zip=Join-Path $Out 'PointBlankX-PC-Preview.zip'
$tool=Join-Path $root 'tools\Mono.Cecil.dll'
if((Get-FileHash -LiteralPath $tool).Hash -ne '7AE470288FFF4A402899C254D0A76CEFEF55877F5C54F96E83C797CC5BB6E2F6'){
    throw 'Unexpected Mono.Cecil build.'
}
Add-Type -Path $tool
Add-Type -AssemblyName System.IO.Compression.FileSystem
$expected=@(& "$root\Pack.ps1" -ListFiles)
$archive=[IO.Compression.ZipFile]::OpenRead($zip)
try {
    if($expected.Count -ne $archive.Entries.Count){throw 'Wrong number of files in the ZIP.'}
    foreach($name in $expected){
        if($name -match '\.(ps1|psm1|psd1)$' -or ($name -match '\.(cs|cmd)$' -and
            [IO.File]::ReadAllText("$root\$name") -match '(?i)\b(?:powershell|pwsh)(?:\.exe)?\b|System\.Management\.Automation')){
            throw "Unexpected shell dependency in $name"
        }
        $entry=$archive.GetEntry("PointBlankX/$name")
        if(!$entry -or $entry.Length -gt 500000 -or $name -match '(^/|\\|\.\.|:|(?:^|/)(PC|Save|QA|private|online|Backups)/|LeaguePreset|ArcadeLeague|\.exe$|\.dat$|\.sqlite|\.json|\.log$|_Data/)' -or
           ($name -match '\.dll$' -and $name -cne 'tools/Mono.Cecil.dll')){
            throw "Unexpected or missing file $name"
        }
        $stream=$entry.Open()
        try {
            if((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath "$root\$name").Hash){
                throw "The ZIP differs from the checkout at $name"
            }
        }finally{$stream.Dispose()}
        if($name -notmatch '\.(dll|ico|png)$' -and
            [IO.File]::ReadAllText("$root\$name") -match '(?i)\.workers[.]dev\b|[a-z]:\\(?:Users|Downloads)\\'){
            throw "Private configuration in $name"
        }
    }
}finally{$archive.Dispose()}
$module=[Mono.Cecil.ModuleDefinition]::ReadModule($setup)
try {
    $type=$module.GetType('Setup')
    $main=$type.Methods | Where-Object Name -eq Main
    $edition=$type.Fields | Where-Object Name -eq Edition
    if($module.Kind -ne 'Windows' -or $edition.Constant -ne 'PC Preview' -or !$main -or
       @($main.Body.Instructions.Operand -match '^--test-').Count -or
       'TestDiagnostics' -in $type.Methods.Name -or 'CopyDiagnostic' -notin $type.Methods.Name -or
       'CheckOriginal' -notin $type.Methods.Name){throw 'Expected the public Windows release installer with diagnostics.'}
    if('System.Management.Automation' -in $module.AssemblyReferences.Name -or !$module.GetType('GamePatch') -or
        'VerifyOriginal' -notin $type.Methods.Name -or 'Compile' -notin $type.Methods.Name){
        throw 'Expected the integrated C# installer.'
    }
    $version=$module.Assembly.Name.Version.ToString()
    foreach($source in 'launcher\Arcade.cs','launcher\Cabinet.cs','installer\Setup.manifest'){
        if(![IO.File]::ReadAllText("$root\$source").Contains('"'+$version+'"')){throw "Version mismatch in $source"}
    }
    foreach($source in 'RELEASE.md','README.md'){
        if(!(Get-Content -LiteralPath "$root\$source" -TotalCount 1).Contains($module.Assembly.Name.Version.ToString(3))){throw "Version mismatch in $source"}
    }
    $payload=$module.Resources | Where-Object Name -eq 'payload.zip'
    $stream=$payload.GetResourceStream()
    try {
        if((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $zip).Hash){throw 'Embedded package mismatch.'}
    }finally{$stream.Dispose()}
}finally{$module.Dispose()}
$lines=foreach($file in $setup,$zip){
    (Get-FileHash -LiteralPath $file).Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($file)
}
[IO.File]::WriteAllLines("$Out\SHA256SUMS.txt",[string[]]$lines,[Text.Encoding]::ASCII)
Write-Output "Verified public PC Preview $version, $($expected.Count) package files and the embedded ZIP."
$lines
