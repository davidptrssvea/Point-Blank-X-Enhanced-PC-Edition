# Called only by Build.ps1 -TestBuild. No test hooks are installed in PC.
$probeFile = "$managed\PbxProbe.dll"
& "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /noconfig /nostdlib /target:library /optimize+ "/out:$probeFile" "/reference:$managed\mscorlib.dll" "/reference:$managed\UnityEngine.dll" "$PSScriptRoot\Probe.cs"
if ($LASTEXITCODE) { throw 'Cannot compile the test probe.' }
$probe = [Mono.Cecil.ModuleDefinition]::ReadModule($probeFile)
function Get-ProbeCall([string]$name) {
    $method = $probe.GetType('PbxProbe').Methods | Where-Object Name -CEQ $name
    $mod.ImportReference([Mono.Cecil.MethodReference]$method)
}
function Add-Probe([string]$type, [string]$method, [string]$hook) {
    $body = (Get-GameMethod $type $method).Body
    $il = $body.GetILProcessor()
    $entry = $body.Instructions[0]
    if ($type -eq 'Player') {
        $il.InsertBefore($entry, $il.Create([Mono.Cecil.Cil.OpCodes]::Ldarg_0))
        $il.InsertBefore($entry, $il.Create([Mono.Cecil.Cil.OpCodes]::Call, (Get-GameMethod Player getName)))
    }
    $il.InsertBefore($entry, $il.Create([Mono.Cecil.Cil.OpCodes]::Call, (Get-ProbeCall $hook)))
}
try {
    Add-Probe BootSceneController Start Init
    Add-Probe BNUsioController update Tick
    Add-Probe Player shoot Shot
    Add-Probe Player addHitCount Hit
    Add-Probe Player addHitScore Hit
    Add-Probe Player playerStartNewGame Join
    Add-Probe FinalResultSceneController doorClosed Doors
    Add-Probe FinalResultSceneController loadNextScene EndScreen
    $select = (Get-GameMethod ResultSceneController loadNextScene).Body.Instructions | Where-Object Offset -eq 0x184
    if ($select.Operand -ne 'LevelSelectionScene') { throw 'Unexpected stage selection' }
    $select.OpCode = [Mono.Cecil.Cil.OpCodes]::Call
    $select.Operand = Get-ProbeCall NextPractice
    $sceneBody = (Get-GameMethod SceneManager restructureScene).Body
    $il = $sceneBody.GetILProcessor()
    $first = $sceneBody.Instructions[0]
    $il.InsertBefore($first, $il.Create([Mono.Cecil.Cil.OpCodes]::Ldarg_1))
    $il.InsertBefore($first, $il.Create([Mono.Cecil.Cil.OpCodes]::Call, (Get-ProbeCall 'Scene')))
    foreach ($method in @((Get-GameMethod BNUsioController update)) + @($mod.GetType('InputWrapper').Methods)) {
        foreach ($i in $method.Body.Instructions) {
            if ($i.Operand -is [Mono.Cecil.MethodReference] -and $i.Operand.DeclaringType.FullName -eq 'UnityEngine.Input' -and
                $i.Operand.Name -in 'GetKey', 'GetKeyDown', 'get_mousePosition', 'GetMouseButton', 'GetAxis') {
                $i.Operand = Get-ProbeCall $i.Operand.Name
            }
        }
    }
} finally { $probe.Dispose() }
