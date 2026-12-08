<#
.SYNOPSIS
    Copies the clean-room engine work between this repository and the clean workspace.

.DESCRIPTION
    The engine (FFXIGearOptimizer.Engine) is written by agents that never see this repository. They work in a
    separate folder that holds only the specs, the engine projects and the data files they may read.

    -Direction Out  repository -> workspace: docs/engine-specs -> specs, the permitted data files -> data,
                    docs/engine-specs/data -> data/rebuilt, global.json, BRIEF.md; generates CleanRoom.sln.
                    The engine projects are copied only if the workspace has none yet (the workspace copy is the
                    newer one). Other existing workspace files of the same name are overwritten.
    -Direction In   workspace -> repository: only the two engine project folders and data/rebuilt
                    (-> docs/engine-specs/data). Nothing else is copied back.

.EXAMPLE
    ./tools/CleanRoom/Sync-CleanRoom.ps1 -Direction Out
#>
param(
    [Parameter(Mandatory)] [ValidateSet('Out', 'In')] [string] $Direction,
    [string] $Workspace = 'C:\Coding\FFXIGO-CleanRoom'
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path

# Data the clean agents may read: the user's own item export and job tables. Files derived from other tools
# (weaponskills, spells, buff_definitions, job_traits, enemies) are never copied; their BG Wiki rebuilds live in
# docs/engine-specs/data instead.
$permittedData = @(
    'weapons.json', 'shields.json', 'grip.json', 'ammo.json', 'ranged.json', 'head.json', 'neck.json',
    'earrings.json', 'body.json', 'hands.json', 'rings.json', 'back.json', 'waist.json', 'legs.json', 'feet.json',
    'gear_overrides.json', 'set_bonuses.json', 'job_base_stats.json', 'job_skills.json', 'job_gifts.json',
    'job_mastery_bonuses.json'
)
$projects = @('FFXIGearOptimizer.Engine', 'FFXIGearOptimizer.Engine.Tests')
$excludeDirs = @('bin', 'obj', '.vs')

function Copy-Tree([string] $from, [string] $to) {
    if (-not (Test-Path $from)) { return }
    New-Item -ItemType Directory -Force $to | Out-Null
    Get-ChildItem $from -Recurse -File -Force | Where-Object {
        $rel = $_.FullName.Substring($from.Length + 1)
        -not ($rel.Split('\') | Where-Object { $excludeDirs -contains $_ })
    } | ForEach-Object {
        $dest = Join-Path $to $_.FullName.Substring($from.Length + 1)
        New-Item -ItemType Directory -Force (Split-Path $dest) | Out-Null
        Copy-Item $_.FullName $dest -Force
    }
}

if ($Direction -eq 'Out') {
    New-Item -ItemType Directory -Force $Workspace | Out-Null
    $specs = Join-Path $repo 'docs\engine-specs'
    New-Item -ItemType Directory -Force (Join-Path $Workspace 'specs') | Out-Null
    if (Test-Path $specs) {
        Get-ChildItem $specs -Recurse -File | Where-Object { $_.FullName -notlike (Join-Path $specs 'data\*') } | ForEach-Object {
            $dest = Join-Path $Workspace ('specs\' + $_.FullName.Substring($specs.Length + 1))
            New-Item -ItemType Directory -Force (Split-Path $dest) | Out-Null
            Copy-Item $_.FullName $dest -Force
        }
    }
    New-Item -ItemType Directory -Force (Join-Path $Workspace 'data\rebuilt') | Out-Null
    foreach ($f in $permittedData) { Copy-Item (Join-Path $repo "FFXIGearOptimizer.Data\data\$f") (Join-Path $Workspace "data\$f") -Force }
    Copy-Tree (Join-Path $specs 'data') (Join-Path $Workspace 'data\rebuilt')
    # The engine is written in the workspace, so the workspace copy is the newer one: seed it only when missing.
    foreach ($p in $projects) {
        if (Test-Path (Join-Path $Workspace $p)) { Write-Host "Kept workspace copy of $p" }
        else { Copy-Tree (Join-Path $repo $p) (Join-Path $Workspace $p) }
    }
    Copy-Item (Join-Path $repo 'global.json') (Join-Path $Workspace 'global.json') -Force
    Copy-Item (Join-Path $PSScriptRoot 'BRIEF.md') (Join-Path $Workspace 'BRIEF.md') -Force

    $sln = Join-Path $Workspace 'CleanRoom.sln'
    if (-not (Test-Path $sln)) {
        Push-Location $Workspace
        try {
            dotnet new sln -n CleanRoom --format sln | Out-Null
            foreach ($p in $projects) { dotnet sln CleanRoom.sln add "$p\$p.csproj" | Out-Null }
        } finally { Pop-Location }
    }
    Write-Host "Synced out to $Workspace"
}
else {
    foreach ($p in $projects) {
        $to = Join-Path $repo $p
        # Mirror the project: files removed in the workspace are removed here too (bin/obj untouched).
        Get-ChildItem $to -Recurse -File -Force | Where-Object {
            -not ($_.FullName.Substring($to.Length + 1).Split('\') | Where-Object { $excludeDirs -contains $_ })
        } | Remove-Item -Force
        Copy-Tree (Join-Path $Workspace $p) $to
    }
    Copy-Tree (Join-Path $Workspace 'data\rebuilt') (Join-Path $repo 'docs\engine-specs\data')

    # Anything else in the workspace stays there: report it so nothing is lost silently.
    $allowed = @($projects | ForEach-Object { Join-Path $Workspace $_ }) + (Join-Path $Workspace 'data\rebuilt')
    $other = Get-ChildItem $Workspace -Recurse -File -Force | Where-Object {
        $f = $_.FullName
        -not ($allowed | Where-Object { $f.StartsWith($_ + '\') }) -and
        -not ($f.Split('\') | Where-Object { $excludeDirs -contains $_ })
    }
    $newer = $other | Where-Object { $_.FullName -like (Join-Path $Workspace 'specs\*') -or $_.FullName -like (Join-Path $Workspace 'data\*') } |
        Where-Object {
            $src = if ($_.FullName -like (Join-Path $Workspace 'specs\*')) { Join-Path $repo ('docs\engine-specs\' + $_.FullName.Substring((Join-Path $Workspace 'specs').Length + 1)) }
                   else { Join-Path $repo ('FFXIGearOptimizer.Data\data\' + $_.Name) }
            -not (Test-Path $src) -or ((Get-FileHash $src).Hash -ne (Get-FileHash $_.FullName).Hash)
        }
    foreach ($s in $newer) { Write-Warning "Skipped (not copied back): $($s.FullName)" }
    Write-Host "Synced in from $Workspace"
}
