# Called from Build.ps1. Compile against the game's Mono 2.0 assemblies.
$helper = "$managed\PbxDesktop.dll"
$options = @("$PSScriptRoot\RawPair.cs","$PSScriptRoot\Gamepad.cs","$PSScriptRoot\GameHud.cs")
if ($TestBuild) { $options += @('/define:PROBE', "/reference:$managed\PbxProbe.dll") }
& "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /noconfig /nostdlib /target:library /optimize+ "/out:$helper" "/reference:$managed\mscorlib.dll" "/reference:$managed\UnityEngine.dll" "/reference:$managed\UnityEngine.UI.dll" "/reference:$managed\Assembly-CSharp.dll" @options "$PSScriptRoot\Desktop.cs" "$PSScriptRoot\ScoreEvents.cs"
if ($LASTEXITCODE) { throw 'Cannot compile PbxDesktop.' }
$desktop = [Mono.Cecil.ModuleDefinition]::ReadModule($helper)
function Get-DesktopCall([string]$name) {
    $method = $desktop.GetType('PbxDesktop').Methods | Where-Object Name -CEQ $name
    $mod.ImportReference([Mono.Cecil.MethodReference]$method)
}
function Add-DesktopCall($body, $before, [string]$name) {
    $il = $body.GetILProcessor()
    $il.InsertBefore($before, $il.Create([Mono.Cecil.Cil.OpCodes]::Call, (Get-DesktopCall $name)))
}
try {
    # Hook the same pixel coordinates used for the game's button raycast.
    $playerUpdate=(Get-GameMethod Player Update).Body
    $aimAt=$playerUpdate.Instructions | Where-Object Offset -eq 104
    if ($aimAt.Next.Operand.Name -ne 'crosshair' -or $playerUpdate.Variables[2].VariableType.Name -ne 'Vector2') {throw 'Unexpected aim coordinates.'}
    $ilAim=$playerUpdate.GetILProcessor()
    $ilAim.InsertBefore($aimAt,$ilAim.Create([Mono.Cecil.Cil.OpCodes]::Ldarg_0))
    $ilAim.InsertBefore($aimAt,$ilAim.Create([Mono.Cecil.Cil.OpCodes]::Ldloc_2))
    Add-DesktopCall $playerUpdate $aimAt Aim
    $activate=(Get-GameMethod LevelThumbnailController activate).Body
    $exitActivate=$activate.Instructions[$activate.Instructions.Count-1]
    $set=$activate.GetILProcessor()
    $set.InsertBefore($exitActivate,$set.Create([Mono.Cecil.Cil.OpCodes]::Ldarg_0))
    Add-DesktopCall $activate $exitActivate Register
    # Leave ticket handling, accounting and player cleanup ahead of the board.
    $endGame=(Get-GameMethod 'GameOverController/<closeCoroutine>c__Iterator117' MoveNext).Body.Instructions
    $loadTitle=$endGame | Where-Object Offset -eq 250
    if ($loadTitle.Operand.Name -ne 'LoadLevel' -or $loadTitle.Previous.Operand -ne 'InitialScene') {throw 'Unexpected return from Game Over.'}
    $loadTitle.Operand=Get-DesktopCall AfterGame
    # Keep the original delay, button activation, initial frame and played-state
    # dimming. End the iterator after its first pass instead of cycling colours.
    $blink=(Get-GameMethod 'LevelThumbnailController/<blinkFrame>c__IteratorB0' MoveNext).Body.Instructions
    $repeat=$blink | Where-Object Offset -eq 334
    if ($repeat.OpCode.Code -ne 'Br' -or $repeat.Operand.Offset -ne 123 -or $repeat.Next.Offset -ne 339 -or
        $repeat.Next.Next.OpCode.Code -ne 'Ldc_I4_M1' -or ($blink | Where-Object Offset -eq 99).Operand.Name -ne 'set_interactable') {
        throw 'Unexpected thumbnail activation sequence.'
    }
    Set-SimpleOp $repeat ([Mono.Cecil.Cil.OpCodes]::Nop)
    # The scene manager owns the countdown and transition. Only replace the
    # visual coroutine that paints the selected thumbnail and flames black.
    $selection=(Get-GameMethod LevelThumbnailController select).Body
    $dark=$mod.GetType('LevelThumbnailController').Fields | Where-Object Name -eq isBlacken
    if ($selection.Instructions.Count -ne 6 -or $selection.Instructions[2].Operand.Name -ne 'selectCoroutine' -or
        $selection.Instructions[3].Operand.Name -ne 'StartCoroutine' -or !$dark) {throw 'Unexpected thumbnail confirmation.'}
    $selIL=$selection.GetILProcessor()
    $selection.Instructions.Clear()
    $selIL.Emit([Mono.Cecil.Cil.OpCodes]::Ldarg_0)
    $selIL.Emit([Mono.Cecil.Cil.OpCodes]::Ldc_I4_1)
    $selIL.Emit([Mono.Cecil.Cil.OpCodes]::Stfld,[Mono.Cecil.FieldReference]$dark)
    $selIL.Emit([Mono.Cecil.Cil.OpCodes]::Ldarg_0)
    $selIL.Emit([Mono.Cecil.Cil.OpCodes]::Call,(Get-DesktopCall MarkSelected))
    $selIL.Emit([Mono.Cecil.Cil.OpCodes]::Ret)
    if ($TestBuild) {
        $init=(Get-GameMethod LevelThumbnailController initWith).Body
        $begin=$init.Instructions[0]
        $builder=$init.GetILProcessor()
        $builder.InsertBefore($begin,$builder.Create([Mono.Cecil.Cil.OpCodes]::Ldarg_1))
        Add-DesktopCall $init $begin PrepareTile
    }
    $free = @((Get-GameMethod Config loadConfig).Body.Instructions | Where-Object { $_.Operand -eq 'COIN_FREE_PLAY' })
    if ($free.Count -ne 1 -or $free[0].Next.Operand.Name -ne 'getString' -or
        $free[0].Next.Next.Operand -ne 'ON' -or $free[0].Next.Next.Next.Operand.Name -ne 'op_Equality' -or
        $free[0].Next.Next.Next.Next.Next.Operand.Name -ne 'isFreePlay') {throw 'Unexpected Free Play configuration.'}
    Add-DesktopCall (Get-GameMethod Config loadConfig).Body $free[0].Next.Next.Next.Next FreePlay
    foreach ($hook in @('Tracking','trackGame','Track'), @('FinalResultSceneController','Start','Complete'), @('TitleController','Start','Clear')) {
        $body = (Get-GameMethod $hook[0] $hook[1]).Body
        $il = $body.GetILProcessor()
        $entry = $body.Instructions[0]
        if ($hook[2] -eq 'Track') { $il.InsertBefore($entry, $il.Create([Mono.Cecil.Cil.OpCodes]::Ldarg_0)) }
        $target = $desktop.GetType('ScoreEvents').Methods | Where-Object Name -CEQ $hook[2]
        $il.InsertBefore($entry, $il.Create([Mono.Cecil.Cil.OpCodes]::Call, $mod.ImportReference([Mono.Cecil.MethodReference]$target)))
    }
    Add-DesktopCall (Get-GameMethod BootSceneController Start).Body ($boot | Where-Object Offset -eq 0x4d) Init
    $tickBody = (Get-GameMethod BNUsioController update).Body
    Add-DesktopCall $tickBody $tickBody.Instructions[0] Tick
    $startKeys = @($tickBody.Instructions | Where-Object { $_.Operand.Name -eq 'GetKey' -and $_.Previous.Operand -in 49,50 })
    $creditKeys = @((Get-GameMethod InputWrapper isCreditAdded).Body.Instructions | Where-Object { $_.Operand.Name -eq 'GetKeyDown' -and $_.Previous.Operand -eq 48 })
    if ($startKeys.Count -ne 2 -or $creditKeys.Count -ne 1) {throw 'Unexpected start or credit input.'}
    foreach ($key in $startKeys) { $key.Operand=Get-DesktopCall StartButton }
    $creditKeys[0].Operand=Get-DesktopCall Credit
    $sceneBody = (Get-GameMethod SceneManager restructureScene).Body
    $last = $sceneBody.Instructions[$sceneBody.Instructions.Count-1]
    $sil = $sceneBody.GetILProcessor()
    $sil.InsertBefore($last, $sil.Create([Mono.Cecil.Cil.OpCodes]::Ldarg_0))
    Add-DesktopCall $sceneBody $last AfterScene
    Add-DesktopCall (Get-GameMethod Player Update).Body $aim.Next ShowReticle
    foreach ($method in 'Update', 'shoot', 'simulateButtonClick') {
        $body = (Get-GameMethod Player $method).Body
        foreach ($i in $body.Instructions) {
            if ($i.OpCode.Code -eq 'Ldc_R4' -and $i.Operand -in 1920,1080) {
                $who = if ($i.Operand -eq 1920) { 'UiWidth' } else { 'UiHeight' }
                $i.OpCode = [Mono.Cecil.Cil.OpCodes]::Call
                $i.Operand = Get-DesktopCall $who
            }
        }
    }
    $pos = (Get-GameMethod InputWrapper getPositionOnScreen).Body.Instructions
    foreach ($i in $pos) {
        if ($i.Operand.Name -eq 'get_mousePosition') { $i.Operand = Get-DesktopCall Pointer }
    }
    foreach ($i in (Get-GameMethod InputWrapper isShooting).Body.Instructions) {
        if ($i.Operand.Name -eq 'GetMouseButton') { $i.Operand = Get-DesktopCall FireOne }
        if ($i.Operand.Name -eq 'GetKey') { $i.Operand = Get-DesktopCall FireTwo }
    }
    $axis = $pos | Where-Object Offset -eq 0x75
    if ($axis.Operand -ne 'Horizontal') { throw 'Unexpected P2 axes' }
    $axis.OpCode = [Mono.Cecil.Cil.OpCodes]::Call
    $axis.Operand = Get-DesktopCall PlayerTwo
    Set-SimpleOp $axis.Next ([Mono.Cecil.Cil.OpCodes]::Ret)
    while ($pos[$pos.Count - 1] -ne $axis.Next) { $pos.RemoveAt($pos.Count - 1) }
} finally { $desktop.Dispose() }
