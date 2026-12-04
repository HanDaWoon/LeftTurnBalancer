param(
    [string]$GamePath = "${env:ProgramFiles(x86)}\Steam\steamapps\common\Cities Skylines II"
)
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GamePath 'Cities2_Data/Managed'
foreach ($name in 'Unity.Mathematics','Unity.Collections','Unity.Entities','Game','Colossal.Mono.Cecil') {
    $null = [Reflection.Assembly]::LoadFrom((Join-Path $managed "$name.dll"))
}
$dll = Join-Path $PSScriptRoot 'dist/LeftTurnBalancer/LeftTurnBalancer.dll'
$assembly = [Reflection.Assembly]::LoadFrom($dll)
$binding = [Reflection.BindingFlags]'Static,NonPublic,Public'
$balancer = $assembly.GetType('LeftTurnBalancer.LaneBalancerSystem', $true)
$topology = $assembly.GetType('LeftTurnBalancer.LaneTopology', $true)
$labels = $assembly.GetType('LeftTurnBalancer.Locale', $true).GetMethod('Labels', $binding)
$titles = [ordered]@{
    'en-US' = 'Left Turn Balancer'
    'ko-KR' = '좌회전 차로 분산'
    'ja-JP' = '左折車線の分散'
    'zh-CN' = '左转车道分流'
    'fr-FR' = 'Left Turn Balancer'
}
foreach ($locale in $titles.Keys) {
    $entry = $labels.Invoke($null, @($locale))
    if ($entry.Item1 -cne $titles[$locale] -or !$entry.Item2 -or !$entry.Item3 -or !$entry.Item4) {
        throw "Incomplete option labels or unexpected fallback for $locale."
    }
}
Write-Output 'Passed the four option translations and the translation lookup fallback.'
$fullForward = $topology.GetMethod('FullForward', $binding).CreateDelegate([Func[Game.Pathfind.PathElement,bool]])

function Test-ForwardElement([float]$start, [float]$end, [Game.Pathfind.PathElementFlags]$flags) {
    $element = [Activator]::CreateInstance([Game.Pathfind.PathElement])
    $element.m_TargetDelta = [Unity.Mathematics.float2]::new($start,$end)
    $element.m_Flags = $flags
    return $fullForward.Invoke($element)
}

if (!(Test-ForwardElement 0 1 0)) { throw 'A full forward road path was rejected' }
foreach ($bounds in @(@(1,0),@(0.5,1),@(0,0.5))) {
    if (Test-ForwardElement $bounds[0] $bounds[1] 0) { throw 'A reversed or partial road path was accepted' }
}
foreach ($flag in [Enum]::GetValues([Game.Pathfind.PathElementFlags])) {
    if ([int]$flag -ne 0 -and (Test-ForwardElement 0 1 $flag)) { throw "A special route was accepted: $flag" }
}
Write-Output 'Compiled full-forward predicate passed full, partial, reversed and special road path cases.'

$choose = $balancer.GetMethod('ChooseDedicated', $binding).CreateDelegate([Func[int,int,int,int,int,bool]])
if (!$choose.Invoke(0,0,0,0,0) -or !$choose.Invoke(1,0,0,0,0)) {
    throw 'A tie or narrow lead failed to prefer the dedicated lane'
}
if (!$choose.Invoke(2,0,0,0,0) -or $choose.Invoke(3,0,0,0,0)) {
    throw 'Dedicated priority or shared-lane overflow failed at its boundary'
}
if (!$choose.Invoke(0,3,-4,0,0) -or $choose.Invoke(0,1,3,0,0)) {
    throw 'Committed native turns and pending assignments must influence the next choice'
}
foreach ($starting in -17,0,17) {
    foreach ($dedicatedQueue in 0,1,5,16) {
        foreach ($mixedQueue in 0,1,5,16) {
            $pending = 0
            for ($i = 0; $i -lt 100; $i++) {
                if ($choose.Invoke($starting,$pending,0,$dedicatedQueue,$mixedQueue)) { $pending++ } else { $pending-- }
            }
            $queueBias = [Math]::Clamp($dedicatedQueue - $mixedQueue,-2,2)
            $score = $starting + $pending + $queueBias
            if ($score -notin 2,3) { throw "Unbounded lane bias at $starting/$dedicatedQueue/$mixedQueue" }
        }
    }
}
Write-Output 'Compiled policy preferred dedicated at a narrow lead, allowed overflow, and bounded assignments across 48 asymmetric demand and queue cases.'

$flexible = $topology.GetMethod('FlexibleNavigation', $binding).CreateDelegate([Func[Game.Vehicles.CarNavigationLane,bool]])
function Test-FlexibleNavigation([float]$start, [float]$end, [Game.Vehicles.CarLaneFlags]$flags) {
    $row = [Activator]::CreateInstance([Game.Vehicles.CarNavigationLane])
    $row.m_CurvePosition = [Unity.Mathematics.float2]::new($start,$end)
    $row.m_Flags = $flags
    return $flexible.Invoke($row)
}
$allowed = [Game.Vehicles.CarLaneFlags]::UpdateOptimalLane -bor [Game.Vehicles.CarLaneFlags]::TurnLeft -bor [Game.Vehicles.CarLaneFlags]::TurnRight
if (!(Test-FlexibleNavigation 0 1 0) -or !(Test-FlexibleNavigation 0 1 $allowed)) {
    throw 'Available full-length native navigation was not eligible'
}
foreach ($flag in [Enum]::GetValues([Game.Vehicles.CarLaneFlags])) {
    if (($flag -band $allowed) -eq 0 -and [int]$flag -ne 0 -and (Test-FlexibleNavigation 0 1 ($flag -bor $allowed))) {
        throw "Locked or special navigation could be changed: $flag"
    }
}
foreach ($bounds in @(@(1,0),@(0.5,1),@(0,0.5))) {
    if (Test-FlexibleNavigation $bounds[0] $bounds[1] $allowed) { throw 'Partial or reversed navigation could be rewritten' }
}
Write-Output 'Compiled navigation guards preserved reserved, fixed, partial, reverse and special rows.'

$stable = $balancer.GetMethod('Stable', $binding).CreateDelegate([Func[Game.Pathfind.PathOwner,bool]])
$owner = [Activator]::CreateInstance([Game.Pathfind.PathOwner])
if (!$stable.Invoke($owner)) { throw 'A stable vehicle route was rejected' }
foreach ($flag in 'Pending','Failed','Obsolete','Updated','Scheduled','Append','Stuck','Divert','DivertObsolete','CachedObsolete') {
    $owner.m_State = [Game.Pathfind.PathFlags]$flag
    if ($stable.Invoke($owner)) { throw "Rebuilding or invalid route state was accepted: $flag" }
}
Write-Output 'Compiled navigation skipped vehicles whose route is invalid, scheduled for replacement, or still being rebuilt.'

$turnType = $assembly.GetType('LeftTurnBalancer.TurnDemand', $true)
$pair = [Activator]::CreateInstance($assembly.GetType('LeftTurnBalancer.TurnPair', $true))
$instance = [Reflection.BindingFlags]'Instance,NonPublic,Public'
$state = [Activator]::CreateInstance($turnType,$instance,$null,[object[]]@($pair,[uint32]0),$null)
$commit = $turnType.GetMethod('Commit', $instance)
$begin = $turnType.GetMethod('BeginSample', $instance)
$observe = $turnType.GetMethod('Observe', $instance)
$end = $turnType.GetMethod('EndSample', $instance)
$advance = $turnType.GetMethod('AdvanceTime', $instance)
$recent = $turnType.GetField('RecentDifference', $instance)
$pendingField = $turnType.GetField('PendingDifference', $instance)
$car = [Unity.Entities.Entity]::new()
$car.Index = 1
$car.Version = 1
$commit.Invoke($state,[object[]]@($car,3,$true,[uint32]1))
$commit.Invoke($state,[object[]]@($car,3,$true,[uint32]1))
if ($pendingField.GetValue($state) -ne 1) { throw 'Duplicate commitment was counted twice' }
foreach ($pass in 1,2) {
    $begin.Invoke($state,@())
    $observe.Invoke($state,[object[]]@($car,$false))
    $observe.Invoke($state,[object[]]@($car,$false))
    $end.Invoke($state,@())
}
if ($recent.GetValue($state) -ne -1 -or $pendingField.GetValue($state) -ne 0) {
    throw 'An observed turn must replace its estimate exactly once across samples'
}
$begin.Invoke($state,@())
for ($i = 2; $i -le 33; $i++) {
    $car.Index = $i
    $observe.Invoke($state,[object[]]@($car,$true))
}
$end.Invoke($state,@())
if ($recent.GetValue($state) -ne 32) { throw 'Wrong size or eviction order for rolling turn history' }
$advance.Invoke($state,[object[]]@([uint32]8192))
if ($recent.GetValue($state) -ne 32) { throw 'Crossing history expired at the inclusive 8192-frame boundary' }
$advance.Invoke($state,[object[]]@([uint32]8193))
if ($recent.GetValue($state) -ne 0) { throw 'Old history continued biasing the new arrivals' }
Write-Output 'Compiled state passed duplicate assignments, rerouted turns, repeated observations, 32-entry eviction and history expiry.'

# The mod specializes a path element while vanilla still owns reservation and
# the lookahead buffer. Check the non-master branch in the installed game IL.
$game = [Colossal.Mono.Cecil.ModuleDefinition]::ReadModule((Join-Path $managed 'Game.dll'))
try {
    $job = $game.GetType('Game.Simulation.CarNavigationSystem').NestedTypes | Where-Object Name -eq UpdateNavigationJob
    $expand = $job.Methods | Where-Object { $_.Name -eq 'GetSlaveLaneFromMasterLane' -and $_.Parameters.Count -eq 3 }
    $fill = $job.Methods | Where-Object Name -eq FillNavigationPaths
    $branch = $expand.Body.Instructions | Where-Object { $_.OpCode.Name -like 'brfalse*' } | Select-Object -First 1
    $code = $branch.Operand
    $concreteBranch = while ($code) { $code.ToString(); $code = $code.Next }
    $flag = [int][Game.Vehicles.CarLaneFlags]::FixedLane
    $body = $concreteBranch -join ' '
    if ($body -notmatch 'CarNavigationLane::m_Flags' -or $body -notmatch "ldc.i4 $flag\b.*? or\b.*? stind.i4") {
        throw 'The installed game no longer marks concrete path targets as fixed in the expected branch.'
    }
    $calls = $fill.Body.Instructions | Where-Object { $_.Operand -is [Colossal.Mono.Cecil.MethodReference] }
    if ($expand.FullName -notin $calls.Operand.FullName -or 'UpdateOptimalLane' -notin $calls.Operand.Name) {
        throw 'The installed navigation job uses a different lane selection flow.'
    }
    Write-Output 'Installed navigation job consumes concrete targets and sets FixedLane before optimal lane selection.'

    $pathUtils = $game.GetType('Game.Pathfind.PathUtils')
    $restrictionField = 'Game.Vehicles.CarTypes Game.Prefabs.CarLaneData::m_RestrictedCarTypes'
    $driveMethods = $pathUtils.Methods | Where-Object Name -eq 'GetCarDriveSpecification'
    if (!($driveMethods.Body.Instructions | Where-Object { [string]$_.Operand -eq $restrictionField })) {
        throw 'The installed pathfinder no longer reads the expected lane restriction field.'
    }
    $mod = [Colossal.Mono.Cecil.ModuleDefinition]::ReadModule($dll)
    try {
        $open = $mod.GetType('LeftTurnBalancer.LaneTopology').Methods | Where-Object Name -eq 'Open'
        $restriction = $open.Body.Instructions | Where-Object { [string]$_.Operand -eq $restrictionField }
        if (!$restriction -or $restriction.Next.OpCode.Name -ne 'ldc.i4.0' -or
            $restriction.Next.Next.OpCode.Name -ne 'ceq' -or $restriction.Next.Next.Next.OpCode.Name -ne 'ret') {
            throw 'The mod must only accept unrestricted lanes for concrete lane selection.'
        }
        $stillPlanned = $mod.GetType('LeftTurnBalancer.LaneTopology').Methods | Where-Object Name -eq 'StillPlanned'
        $checks = @($stillPlanned.Body.Instructions | Where-Object { $_.OpCode.Name -eq 'call' } | Select-Object -First 2)
        if ($checks.Count -ne 2 -or [string]$checks[0].Operand -notmatch 'Game.Common.Deleted>::HasComponent' -or
            [string]$checks[1].Operand -notmatch 'Game.Tools.Temp>::HasComponent' -or
            @($checks | Where-Object { $_.Next.OpCode.Name -notlike 'brtrue*' }).Count -ne 0) {
            throw 'Pending turns must stop counting deleted and temporary vehicles before reading their path.'
        }
    } finally { $mod.Dispose() }
    Write-Output 'Installed pathfinder reads vehicle restrictions; mod lane eligibility rejects restricted lane prefabs.'
} finally { $game.Dispose() }
