#Requires -Version 5.1
<#
.SYNOPSIS
    Matches gear JSON items to images in the data/images directory, copies matched
    images to wwwroot/icon/{IconId}.png, and writes IconId into each JSON item.

    Safe to run multiple times (idempotent — skips items that already have IconId).
#>

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

$DataDir   = Join-Path $PSScriptRoot 'FFXIGearOptimizer.Data\data'
$ImagesDir = Join-Path $DataDir 'images'
$IconDir   = Join-Path $PSScriptRoot 'FFXIGearOptimizer.UI.Shared\wwwroot\icon'

$JsonFileNames = @(
    'weapons.json', 'shields.json', 'ranged.json', 'ammo.json',
    'head.json',    'body.json',    'hands.json',  'legs.json',  'feet.json',
    'neck.json',    'waist.json',   'earrings.json','rings.json', 'back.json'
)

# ---------------------------------------------------------------------------
# Build image index: lowercase item name -> { Id, Path }
# Filename format: "[NNNNN] Item Name.png"
# ---------------------------------------------------------------------------
Write-Host "`n=== Building image index ==="
$imageIndex = @{}
foreach ($f in (Get-ChildItem -Path $ImagesDir -Filter '*.png')) {
    $m = [regex]::Match($f.Name, '^\[(\d+)\]\s+(.+)\.png$')
    if (-not $m.Success) { continue }
    $datId = [int]$m.Groups[1].Value
    $name  = $m.Groups[2].Value.ToLower()
    $imageIndex[$name] = @{ Id = $datId; Path = $f.FullName }
}
Write-Host "  $($imageIndex.Count) images indexed"

# ---------------------------------------------------------------------------
# Process each JSON file
# ---------------------------------------------------------------------------
$totalMatched   = 0
$totalUnmatched = 0
$totalSkipped   = 0
$iconsCopied    = 0

foreach ($jsonFile in $JsonFileNames) {
    $jsonPath = Join-Path $DataDir $jsonFile
    if (-not (Test-Path $jsonPath)) { continue }

    $raw      = [System.IO.File]::ReadAllText($jsonPath, [System.Text.Encoding]::UTF8)
    $items    = $raw | ConvertFrom-Json
    $modified = $false

    $updated = foreach ($item in $items) {
        # Skip items that already have a non-zero IconId
        $hasIconId  = ($item | Get-Member -Name 'IconId' -ErrorAction SilentlyContinue) -ne $null
        $existingId = if ($hasIconId) { [int]$item.IconId } else { 0 }

        if ($existingId -gt 0) {
            $totalSkipped++
            $item
            continue
        }

        # Build candidate name list: Name, Name2, and any Aliases
        $candidates = [System.Collections.Generic.List[string]]::new()
        if ($item.Name)  { $candidates.Add($item.Name.ToLower()) }
        if ($item.Name2 -and $item.Name2 -ne $item.Name) { $candidates.Add($item.Name2.ToLower()) }
        $hasAliases = ($item | Get-Member -Name 'Aliases' -ErrorAction SilentlyContinue) -ne $null
        if ($hasAliases -and $item.Aliases) {
            foreach ($a in $item.Aliases) {
                if ($a) { $candidates.Add($a.ToLower()) }
            }
        }

        $foundId = 0
        foreach ($n in $candidates) {
            if ($imageIndex.ContainsKey($n)) {
                $foundId  = $imageIndex[$n].Id
                $srcPath  = $imageIndex[$n].Path
                $dstPath  = Join-Path $IconDir "$foundId.png"

                if (-not (Test-Path $dstPath)) {
                    Copy-Item -Path $srcPath -Destination $dstPath
                    $iconsCopied++
                }

                $item | Add-Member -MemberType NoteProperty -Name 'IconId' -Value $foundId -Force
                $modified = $true
                $totalMatched++
                break
            }
        }

        if ($foundId -eq 0) { $totalUnmatched++ }
        $item
    }

    if ($modified) {
        $arr  = @($updated)
        $json = $arr | ConvertTo-Json -Depth 10
        [System.IO.File]::WriteAllText($jsonPath, $json, [System.Text.Encoding]::UTF8)
        Write-Host "  $jsonFile updated"
    }
}

Write-Host "`n=== Results ==="
Write-Host "  Matched:                      $totalMatched"
Write-Host "  Unmatched (no image found):   $totalUnmatched"
Write-Host "  Skipped (IconId already set): $totalSkipped"
Write-Host "  New icon files copied:        $iconsCopied"
Write-Host "`n=== Icon import complete ==="
