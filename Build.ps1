[CmdletBinding()]
param(
    [string]$Source,
    [string]$Cecil,
    [switch]$PickSource,
    [switch]$TestBuild,
    [switch]$SetupProgress
)
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -eq 5) {
    # A parent terminal can have a different PSModulePath from Windows PowerShell.
    Import-Module -Name "$PSHOME\Modules\Microsoft.PowerShell.Utility\Microsoft.PowerShell.Utility.psd1"
}
$game = 'PBX100-2-NA-MPR0-A63'
$data = $game + '_Data'
if ($PickSource -or [string]::IsNullOrWhiteSpace($Source)) {
    Add-Type -AssemblyName System.Windows.Forms
    $dialog = New-Object System.Windows.Forms.OpenFileDialog
    $dialog.Title = "Point Blank X - $game.exe"
    $dialog.Filter = "Point Blank X A63|$game.exe"
    if ($Source -and (Test-Path -LiteralPath $Source -PathType Container)) { $dialog.InitialDirectory = $Source }
    if ($dialog.ShowDialog() -ne 'OK') { return }
    $Source = [IO.Path]::GetDirectoryName($dialog.FileName)
    $dialog.Dispose()
}
$Source = (Get-Item -LiteralPath $Source).FullName.TrimEnd('\')
$name = if ($TestBuild) { 'QA' } else { 'PC' }
$out = Join-Path $PSScriptRoot $name
if (Test-Path -LiteralPath $out) { throw "Preserving existing build and saves at $out. Rename it before rebuilding." }
if (!$PSBoundParameters.ContainsKey('Cecil')) {
    $Cecil = Join-Path $PSScriptRoot 'tools\Mono.Cecil.dll'
}
if (!(Test-Path -LiteralPath $Cecil -PathType Leaf)) { throw 'Missing Mono.Cecil.dll. Extract the complete PointBlankX-PC-Preview.zip package including tools.' }
if ((Get-FileHash -LiteralPath $Cecil).Hash -ne '7AE470288FFF4A402899C254D0A76CEFEF55877F5C54F96E83C797CC5BB6E2F6') {
    throw 'Expected the bundled Mono.Cecil 0.10.4.'
}
Add-Type -Path $Cecil
if (Get-ChildItem -LiteralPath "$Source\$data" -Force -Recurse -Attributes ReparsePoint) {
    throw 'The input data tree contains links.'
}

# Only copy files from the verified runtime list and the Unity scene/media sets.
$files = foreach ($line in (Get-Content -LiteralPath "$PSScriptRoot\A63.sha256")) {
    $hash, $relative = $line -split '  ', 2
    if ((Get-FileHash -LiteralPath "$Source\$relative").Hash -ne $hash) { throw "Different A63 file: $relative" }
    $relative
}
$media = @(Get-ChildItem -LiteralPath "$Source\$data" -File -Recurse | ForEach-Object {
    $path = $_.FullName.Substring($Source.Length + $data.Length + 2)
    if ($path -match '^(level\d+|(sharedassets\d+|resources)\.(resource|assets)|Videos\\(InstructionVideos\\)?[^\\]+\.avi)$') {
        "$data\$path"
    }
})
$levels = @($media -match '\\level\d+$')
if ($media.Count -ne 613 -or $levels.Count -ne 231 -or @($media -match '\.assets$').Count -ne 233 -or
    @($media -match '\.resource$').Count -ne 51 -or @($media -match '\.avi$').Count -ne 98 -or
    @($media -match '\\InstructionVideos\\').Count -ne 94) {
    throw "Expected 231 levels, 233 assets, 51 resources and 98 videos including 94 instruction videos. Check the original A63 data folder."
}
foreach ($number in 0..230) {
    if ("$data\level$number" -notin $levels) { throw "Expected 231 levels. Missing level$number in the original A63 data folder." }
}
$stage = Join-Path $PSScriptRoot ('.stage-' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($stage)
$fileCount=0
foreach ($path in ($files + $media)) {
    $target = Join-Path $stage $path
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
    [IO.File]::Copy("$Source\$path", $target, $false)
    if ($SetupProgress -and (++$fileCount % 15 -eq 0)) { Write-Output ("PBX_STEP " + (10 + [int](64 * $fileCount / 648))) }
}
if ($SetupProgress) { Write-Output 'PBX_STEP 76' }
foreach ($dir in 'Save\Main','Save\Backup') { [void][IO.Directory]::CreateDirectory("$stage\$dir") }
Copy-Item -LiteralPath "$PSScriptRoot\Setting.ini" -Destination "$stage\$data\Setting.ini"

$managed = "$stage\$data\Managed"
$dll = "$managed\Assembly-CSharp.dll"
$mod = [Mono.Cecil.ModuleDefinition]::ReadModule([IO.MemoryStream]::new([IO.File]::ReadAllBytes($dll)))
function Get-GameMethod([string]$type, [string]$method) {
    $found = @($mod.GetType($type).Methods | Where-Object Name -CEQ $method)
    if ($found.Count -ne 1) { throw "Missing or ambiguous $type.$method" }
    $found[0]
}
function Set-SimpleOp($instruction, $opcode) {
    $instruction.OpCode = $opcode
    $instruction.Operand = $null
}
try {
    # Respect the Unity player command line instead of forcing fullscreen at boot.
    $boot = (Get-GameMethod BootSceneController Start).Body.Instructions
    if ($boot[3].Operand.Name -ne 'set_visible' -or
        ($boot | Where-Object Offset -eq 0x48).Operand.Name -ne 'SetResolution') { throw 'Unexpected boot code' }
    foreach ($i in $boot) {
        if ($i.Offset -ge 0x0d -and $i.Offset -le 0x48) { Set-SimpleOp $i ([Mono.Cecil.Cil.OpCodes]::Nop) }
    }
    # The simulated board maps keys 1 and 2 both to START and to deliberate error tests.
    $update = (Get-GameMethod BNUsioController update).Body.Instructions
    foreach ($offset in 0x063d, 0x0649) {
        $call = $update | Where-Object Offset -eq $offset
        if ($call.Operand.Name -notin 'setCoinError','setServiceError' -or $call.Previous.Operand.Name -ne 'GetKey') {
            throw 'Unexpected simulated input code'
        }
        Set-SimpleOp $call.Previous.Previous ([Mono.Cecil.Cil.OpCodes]::Ldc_I4_0)
        Set-SimpleOp $call.Previous ([Mono.Cecil.Cil.OpCodes]::Nop)
    }
    # Show each active player's built-in reticle when the scene supplies one.
    $aim = (Get-GameMethod Player Update).Body.Instructions | Where-Object Offset -eq 0x94
    if ($aim.Operand.Name -ne 'isCrosshairVisible' -or $aim.Previous.Operand.Name -ne 'shared') {
        throw 'Unexpected player reticle code'
    }
    Set-SimpleOp $aim.Previous ([Mono.Cecil.Cil.OpCodes]::Ldarg_0)
    $aim.OpCode = [Mono.Cecil.Cil.OpCodes]::Call
    $aim.Operand = Get-GameMethod Player isPlayerActive
    # Keep the operator menu from changing the PC clock. Both callers discard the result.
    $clock = Get-GameMethod Artoncode.Core.Utility.SystemTimeUtility SetSystemTime
    $clockCalls = @(foreach ($type in $mod.GetTypes()) {
        foreach ($method in $type.Methods) {
            if ($method.HasBody) {
                foreach ($i in $method.Body.Instructions) {
                    if ($i.Operand -eq $clock) { $i }
                }
            }
        }
    })
    if ($clockCalls.Count -ne 2) { throw 'Unexpected clock code' }
    foreach ($call in $clockCalls) {
        if ($call.Next.OpCode.Code -ne 'Pop') { throw 'Unexpected clock result consumer' }
        Set-SimpleOp $call ([Mono.Cecil.Cil.OpCodes]::Pop)
        Set-SimpleOp $call.Next ([Mono.Cecil.Cil.OpCodes]::Nop)
    }
    # TICKET in Setting.ini selects the I/O driver. The game has a separate operator
    # setting for how many physical dispensers the results screen must wait for.
    $read = (Get-GameMethod Config loadConfig).Body.Instructions | Where-Object Offset -eq 0x188
    if ($read.Operand -ne 'TICKET_DISPENSER' -or $read.Previous.Operand.Name -ne 'get_defaultManager' -or
            $read.Next.Operand.Name -ne 'getString') { throw 'Unexpected ticket option' }
    Set-SimpleOp $read.Previous ([Mono.Cecil.Cil.OpCodes]::Nop)
    $read.Operand = 'OFF'
    Set-SimpleOp $read.Next ([Mono.Cecil.Cil.OpCodes]::Nop)
    if ($TestBuild) { . "$PSScriptRoot\tests\Instrument.ps1" }
    . "$PSScriptRoot\Desktop.ps1"
    $mod.Write($dll)
} finally { $mod.Dispose() }
$check = [Mono.Cecil.ModuleDefinition]::ReadModule($dll)
try {
    $hasProbe = 'PbxProbe' -in $check.AssemblyReferences.Name
    if ($hasProbe -ne [bool]$TestBuild -or $check.GetTypes().Methods.Count -ne 6357) {
        throw 'Unexpected output assembly'
    }
} finally { $check.Dispose() }
if ($SetupProgress) { Write-Output 'PBX_STEP 90' }
if (!$TestBuild) { & "$PSScriptRoot\launcher\BuildLauncher.ps1" }
[IO.Directory]::Move($stage, $out)
Write-Host "Created $out"
Write-Host "Assembly-CSharp.dll SHA256 $((Get-FileHash -LiteralPath "$out\$data\Managed\Assembly-CSharp.dll").Hash)"
