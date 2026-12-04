param(
    [string]$GamePath = "${env:ProgramFiles(x86)}\Steam\steamapps\common\Cities Skylines II"
)
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GamePath 'Cities2_Data\Managed'
Add-Type -Path (Join-Path $managed 'Colossal.Mono.Cecil.dll')
$resolver = [Colossal.Mono.Cecil.DefaultAssemblyResolver]::new()
$resolver.AddSearchDirectory($managed)
$reader = [Colossal.Mono.Cecil.ReaderParameters]::new()
$reader.AssemblyResolver = $resolver
$dll = Join-Path $PSScriptRoot 'dist\LeftTurnBalancer\LeftTurnBalancer.dll'
$module = [Colossal.Mono.Cecil.ModuleDefinition]::ReadModule($dll, $reader)
try {
    # Resolve each shipped call, field and type against the installed game's managed DLLs.
    $types = @($module.GetTypeReferences() | Where-Object { $_.Scope.Name -match '^(Game$|Unity|Colossal)' })
    $members = @($module.GetMemberReferences() | Where-Object { $_.DeclaringType.Scope.Name -match '^(Game$|Unity|Colossal)' })
    foreach ($reference in $types + $members) {
        if ($null -eq $reference.Resolve()) { throw "Unresolved game reference: $($reference.FullName)" }
    }
    if ($module.AssemblyReferences.Name -match '(^Traffic$|TrafficToolEssentials|Harmony)') {
        throw 'The distribution unexpectedly depends on a traffic mod or Harmony.'
    }
    $onLoad = $module.GetType('LeftTurnBalancer.Mod').Methods | Where-Object Name -eq 'OnLoad'
    $calls = ($onLoad.Body.Instructions | ForEach-Object { [string]$_.Operand }) -join "`n"
    if (!$calls.Contains('UpdateBefore<LeftTurnBalancer.LaneBalancerSystem,Game.Simulation.CarNavigationSystem>')) {
        throw 'The mod must run before the native car navigation system.'
    }
    $game = $resolver.Resolve(($module.AssemblyReferences | Where-Object Name -eq 'Game')).MainModule
    $initialize = $game.GetType('Game.SceneFlow.GameManager').Methods | Where-Object Name -eq 'InitializeLocalization'
    $english = $initialize.Body.Instructions | Where-Object { $_.OpCode.Name -eq 'ldstr' -and $_.Operand -ceq 'en-US' }
    if (!$english -or [string]$english.Next.Next.Next.Operand -notmatch 'LocalizationManager::\.ctor') {
        throw 'The game no longer initializes its localization manager with English.'
    }
    $navigation = $game.GetType('Game.Simulation.CarNavigationSystem').Methods | Where-Object Name -eq 'OnUpdate'
    $tick = $navigation.Body.Instructions | Where-Object { $_.Operand.Name -eq 'get_frameIndex' } | Select-Object -First 1
    $groups = $module.GetType('LeftTurnBalancer.LaneBalancerSystem').Fields | Where-Object Name -eq 'VehicleGroups'
    if (!$tick -or !$groups.HasConstant -or $tick.Next.OpCode.Name -notin 'ldc.i4.s','ldc.i4' -or
        [int]$tick.Next.Operand -ne [int]$groups.Constant -or $tick.Next.Next.OpCode.Name -ne 'rem.un') {
        throw 'The installed navigation system selects a different frame group from this mod.'
    }
    Write-Output "Resolved $($types.Count) game/Unity/Colossal types and $($members.Count) members. Simulation order and $($groups.Constant) navigation frame groups verified."
} finally {
    $module.Dispose()
    $resolver.Dispose()
}
