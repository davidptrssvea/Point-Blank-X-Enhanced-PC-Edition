# Shared by Check files, Install, Update and the manual ZIP build.
# Only controlled codes and relative manifest names are sent to the setup UI.
function Get-PbxFileIssue([Exception]$Failure) {
    $cause = $Failure.GetBaseException()
    if ($cause -is [IO.FileNotFoundException] -or $cause -is [IO.DirectoryNotFoundException]) { return 'MISSING' }
    if ($cause -is [UnauthorizedAccessException]) { return 'DENIED' }
    if ($cause -is [IO.PathTooLongException]) { return 'LONG_PATH' }
    switch ($cause.HResult -band 65535) {
        32 { return 'LOCKED' }
        33 { return 'LOCKED' }
        112 { return 'DISK_FULL' }
        default { return 'UNREADABLE' }
    }
}

function Test-PbxOriginal {
    param([string]$Folder, [switch]$Setup)
    $core = [IO.File]::ReadAllLines("$PSScriptRoot\A63.sha256")
    $assets = [IO.File]::ReadAllLines("$PSScriptRoot\A63.media.sha256")
    if ($core.Length -ne 35 -or $assets.Length -ne 613) { throw 'Incomplete verification lists. Extract the full mod ZIP again.' }
    $catalog = $core + $assets
    $seen = @{}
    $files = [Collections.Generic.List[string]]::new()
    $bad = 0
    $changed = 0
    $index = 0
    $algorithm = [Security.Cryptography.SHA256CryptoServiceProvider]::new()
    try {
        foreach ($row in $catalog) {
            $expected, $relative = $row -split '  ', 2
            if ($expected -notmatch '^[A-F0-9]{64}$' -or
                $relative -notmatch '^PBX100-2-NA-MPR0-A63(\.exe|_Data\\[A-Z0-9_.\\ -]+)$' -or
                $relative.Contains('..') -or $seen.ContainsKey($relative)) { throw 'Invalid A63 verification list.' }
            $seen[$relative] = $true
            $files.Add($relative)
            $index++
            $issue = $null
            $file = [IO.Path]::Combine($Folder, $relative)
            try {
                # Inspect the directory chain before opening any file from the source.
                $parent = [IO.Path]::GetDirectoryName($file)
                $dirs = @()
                while ($parent -and $parent.Length -gt $Folder.Length) {
                    $dirs = @($parent) + $dirs
                    $parent = [IO.Path]::GetDirectoryName($parent)
                }
                foreach ($path in ($dirs + $file)) {
                    if ([IO.File]::GetAttributes($path) -band [IO.FileAttributes]::ReparsePoint) { $issue = 'LINK'; break }
                }
                if (!$issue) {
                    $inputFile = [IO.File]::OpenRead($file)
                    try {
                        if ($inputFile.Length -eq 0) { $issue = 'EMPTY' }
                        else {
                            $hash = [BitConverter]::ToString($algorithm.ComputeHash($inputFile)).Replace('-','')
                            if ($hash -ne $expected) {
                                # v0.3.4 allowed alternate media. Keep those playable but report them.
                                if ($index -gt $core.Length) { $issue = 'MEDIA_CHANGED' }
                                else { $issue = 'HASH_MISMATCH' }
                            }
                        }
                    } finally { $inputFile.Dispose() }
                }
            } catch { $issue = Get-PbxFileIssue $_.Exception }
            if ($issue) {
                if ($issue -eq 'MEDIA_CHANGED') { $changed++ } else { $bad++ }
                if ($Setup) {
                    Write-Host "PBX_ISSUE $issue $relative"
                    if ($issue -in 'HASH_MISMATCH','MEDIA_CHANGED') {
                        Write-Host "PBX_HASH $($expected.Substring(0,12)) $($hash.Substring(0,12))"
                    }
                }
                else { Write-Host "[$issue] $relative" }
            }
            if ($Setup -and (($index % 8) -eq 0 -or $index -eq $catalog.Length)) {
                Write-Host "PBX_CHECK $index"
            }
        }
    } finally { $algorithm.Dispose() }
    if (!$Setup) { Write-Host "A63 verification finished. $index checked, $bad errors, $changed media warnings." }
    if ($bad) { throw 'A63 verification failed. Fix the listed files and retry.' }
    return $files
}
