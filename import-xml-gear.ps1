#Requires -Version 5.1
<#
.SYNOPSIS
    Imports FFXI game data from XML DAT export files into JSON gear data files.
.DESCRIPTION
    Reads Armor2DatExport.xml (iLevel 119+ armor), ArmorDatExport.xml (accessories
    regardless of iLevel), and WeaponDatExport.xml (iLevel 119+ weapons/ranged/ammo),
    then merges the data into the existing JSON gear data files.

    Safe to run multiple times (idempotent).
#>

Set-StrictMode -Version 2.0
$ErrorActionPreference = 'Stop'

# ---------------------------------------------------------------------------
# Configuration
# ---------------------------------------------------------------------------
$DataDir = Join-Path $PSScriptRoot 'FFXIGearOptimizer.Data\data'

$XmlFiles = @{
    Armor2      = Join-Path $DataDir 'Armor2DatExport.xml'
    ArmorDat    = Join-Path $DataDir 'ArmorDatExport.xml'
    Weapons     = Join-Path $DataDir 'WeaponDatExport.xml'
    NewWeapons  = Join-Path $DataDir 'NewWeaponExport.xml'
    NewArmor    = Join-Path $DataDir 'NewArmorExport.xml'
}

$JsonFiles = @{
    '0001' = 'weapons.json'
    '0002' = 'shields.json'
    '0003' = 'weapons.json'   # main+sub → weapons
    '0004' = 'ranged.json'
    '0008' = 'ammo.json'
    '0010' = 'head.json'
    '0020' = 'body.json'
    '0040' = 'hands.json'
    '0080' = 'legs.json'
    '0100' = 'feet.json'
    '0200' = 'neck.json'
    '0400' = 'waist.json'
    '1800' = 'earrings.json'
    '6000' = 'rings.json'
    '8000' = 'back.json'
}

# Accessory slots processed from ArmorDatExport (regardless of iLevel)
$AccessorySlots = @('0200', '0400', '1800', '6000', '8000')

# Jobs bitmask: bit 0 (0x1) is unused in FFXI; jobs start at bit 1 (0x2)=war
# Array index 0 = unused placeholder; indices 1..22 map to the 22 jobs
$JobsByBit = @(
    $null,                                                          # bit 0 unused
    'war', 'mnk', 'whm', 'blm', 'rdm', 'thf', 'pld', 'drk',      # bits 1-8
    'bst', 'brd', 'rng', 'sam', 'nin', 'drg', 'smn', 'blu',       # bits 9-16
    'cor', 'pup', 'dnc', 'sch', 'geo', 'run'                       # bits 17-22
)

# Weapon skill type hex → display string
$SkillTypeMap = @{
    '01' = 'Hand-to-Hand'
    '02' = 'Dagger'
    '03' = 'Sword'
    '04' = 'Great Sword'
    '05' = 'Axe'
    '06' = 'Great Axe'
    '07' = 'Scythe'
    '08' = 'Polearm'
    '09' = 'Katana'
    '0a' = 'Great Katana'
    '0b' = 'Club'
    '0c' = 'Staff'
    '0d' = 'Archery'
    '0e' = 'Marksmanship'
    '0f' = 'Throwing'
}

# ---------------------------------------------------------------------------
# Helpers
# ---------------------------------------------------------------------------
$TextInfo = (Get-Culture).TextInfo

function Get-TitleCase {
    param([string]$s)
    if ([string]::IsNullOrWhiteSpace($s)) { return $s }
    return $TextInfo.ToTitleCase($s)
}

function Get-FieldValue {
    param($Thing, [string]$FieldName)
    $node = $Thing.SelectSingleNode("field[@name='$FieldName']")
    if ($node) { return $node.InnerText } else { return $null }
}

function Decode-Jobs {
    param([string]$JobsHex)
    # IMPORTANT: use the comma operator (,) before every return so PS5.1 does NOT
    # unwrap single-element arrays — otherwise @('nin') becomes the string "nin".
    if ([string]::IsNullOrWhiteSpace($JobsHex)) { return ,@() }
    try {
        $val = [convert]::ToInt32($JobsHex.Trim(), 16)
    } catch {
        return ,@()
    }
    if ($val -eq 0) { return ,@() }

    # Count how many of the 22 known job bits (1-22) are set
    $knownBits = 0
    for ($i = 1; $i -le 22; $i++) {
        if ($val -band (1 -shl $i)) { $knownBits++ }
    }
    if ($knownBits -ge 20) { return ,@('all') }

    $jobs = New-Object System.Collections.Generic.List[string]
    for ($i = 1; $i -le 22; $i++) {
        if ($val -band (1 -shl $i)) {
            $jobs.Add($JobsByBit[$i])
        }
    }
    return ,$jobs.ToArray()
}

function Parse-Stats {
    param([string]$Description)
    # Returns a hashtable of stat name -> value (numeric)
    $stats = @{}
    if ([string]::IsNullOrWhiteSpace($Description) -or $Description -eq '.') { return $stats }

    # Helper: try a regex, add to stats if found
    # Note: description may contain newlines; [regex]::Match works on full text
    # We flatten newlines for easier parsing
    $desc = $Description -replace "`r`n", ' ' -replace "`n", ' ' -replace "`r", ' '

    # DEF:(\d+)
    if ($desc -match 'DEF:(\d+)') {
        $stats['Defense'] = [int]$Matches[1]
    }
    # HP[+-](\d+)
    if ($desc -match 'HP([+-]\d+)') {
        $stats['HP'] = [int]$Matches[1]
    }
    # MP[+-](\d+)
    if ($desc -match 'MP([+-]\d+)') {
        $stats['MP'] = [int]$Matches[1]
    }
    # Stat attributes - must not conflict with prefixed versions
    foreach ($stat in @('STR','DEX','VIT','AGI','INT','MND','CHR')) {
        if ($desc -match "$stat([+-]\d+)") {
            $stats[$stat] = [int]$Matches[1]
        }
    }

    # Magic Accuracy BEFORE plain Accuracy (order matters - check longer first)
    if ($desc -match 'Magic Accuracy([+-]\d+)') {
        $stats['Magic Accuracy'] = [int]$Matches[1]
    }
    # Magic Evasion BEFORE plain Evasion
    if ($desc -match 'Magic Evasion([+-]\d+)') {
        $stats['Magic Evasion'] = [int]$Matches[1]
    }
    # Ranged Accuracy BEFORE plain Accuracy
    if ($desc -match 'Ranged Accuracy([+-]\d+)') {
        $stats['Ranged Accuracy'] = [int]$Matches[1]
    }
    # Ranged Attack BEFORE plain Attack
    if ($desc -match 'Ranged Attack([+-]\d+)') {
        $stats['Ranged Attack'] = [int]$Matches[1]
    }

    # Plain Accuracy (not preceded by Magic or Ranged)
    # Use negative lookbehind approach: find 'Accuracy' not preceded by 'Magic ' or 'Ranged '
    $accMatches = [regex]::Matches($desc, '(?<!Magic |Ranged )Accuracy([+-]\d+)')
    if ($accMatches.Count -gt 0) {
        $stats['Accuracy'] = [int]$accMatches[0].Groups[1].Value
    }

    # Plain Attack (not preceded by Ranged)
    $atkMatches = [regex]::Matches($desc, '(?<!Ranged )Attack([+-]\d+)')
    if ($atkMatches.Count -gt 0) {
        $stats['Attack'] = [int]$atkMatches[0].Groups[1].Value
    }

    # Plain Evasion (not preceded by Magic)
    $evaMatches = [regex]::Matches($desc, '(?<!Magic )Evasion([+-]\d+)')
    if ($evaMatches.Count -gt 0) {
        $stats['Evasion'] = [int]$evaMatches[0].Groups[1].Value
    }

    # "Magic Atk. Bonus"+N → Magic Attack
    if ($desc -match '"Magic Atk\. Bonus"([+-]\d+)') {
        $stats['Magic Attack'] = [int]$Matches[1]
    }
    # "Magic Def. Bonus"+N → Magic Defense
    if ($desc -match '"Magic Def\. Bonus"([+-]\d+)') {
        $stats['Magic Defense'] = [int]$Matches[1]
    }
    # "Store TP"[+-]N
    if ($desc -match '"Store TP"([+-]\d+)') {
        $stats['Store TP'] = [int]$Matches[1]
    }
    # "Dual Wield"[+-]N
    if ($desc -match '"Dual Wield"([+-]\d+)') {
        $stats['Dual Wield'] = [int]$Matches[1]
    }
    # "Double Attack"[+-]N%
    if ($desc -match '"Double Attack"([+-]\d+)%') {
        $stats['DA'] = [int]$Matches[1]
    }
    # "Triple Attack"[+-]N%
    if ($desc -match '"Triple Attack"([+-]\d+)%') {
        $stats['TA'] = [int]$Matches[1]
    }
    # "Quadruple Attack"[+-]N%
    if ($desc -match '"Quadruple Attack"([+-]\d+)%') {
        $stats['QA'] = [int]$Matches[1]
    }
    # Haste[+-]N%  → Gear Haste (store as positive int)
    if ($desc -match 'Haste([+-]\d+)%') {
        $stats['Gear Haste'] = [Math]::Abs([int]$Matches[1])
    }
    # Physical Damage taken[+-]N%  → PDT (signed; negative = less damage)
    if ($desc -match 'Physical Damage taken([+-]\d+)%') {
        $stats['PDT'] = [int]$Matches[1]
    }
    # Magic Damage taken[+-]N%  → MDT (signed; negative = less damage)
    if ($desc -match 'Magic Damage taken([+-]\d+)%') {
        $stats['MDT'] = [int]$Matches[1]
    }
    # "Subtle Blow"[+-]N
    if ($desc -match '"Subtle Blow"([+-]\d+)') {
        $stats['Subtle Blow'] = [int]$Matches[1]
    }
    # Critical hit rate[+-]N%
    if ($desc -match 'Critical hit rate([+-]\d+)%') {
        $stats['Crit Rate'] = [int]$Matches[1]
    }
    # Critical hit damage[+-]N%
    if ($desc -match 'Critical hit damage([+-]\d+)%') {
        $stats['Crit Damage'] = [int]$Matches[1]
    }
    # Weapon skill damage[+-]N%
    if ($desc -match 'Weapon skill damage([+-]\d+)%') {
        $stats['Weapon Skill Damage'] = [int]$Matches[1]
    }

    return $stats
}

function Build-NewItem {
    param($Thing, [string]$SlotHex, [bool]$IsWeapon)
    $name      = Get-FieldValue $Thing 'name'
    $logName   = Get-FieldValue $Thing 'log-name-singular'
    $desc      = Get-FieldValue $Thing 'description'
    $jobsHex   = Get-FieldValue $Thing 'jobs'
    $idStr     = Get-FieldValue $Thing 'id'

    $canonName = Get-TitleCase $logName
    $jobs      = Decode-Jobs $jobsHex

    $item = [ordered]@{}
    $item['Name'] = $canonName
    # The sub slot (0002, shields.json) holds grips (from the weapon exports) and shields (from the armor exports).
    # GearCompatibility tells them apart by Type: a grip needs a two-handed weapon in main.
    if ($SlotHex -eq '0002') { $item['Type'] = if ($IsWeapon) { 'Grip' } else { 'Shield' } }

    $iconId = 0
    if ($idStr -and [int]::TryParse($idStr, [ref]$iconId) -and $iconId -gt 0) {
        $item['IconId'] = $iconId
    }

    if ($IsWeapon) {
        $damage    = Get-FieldValue $Thing 'damage'
        $delay     = Get-FieldValue $Thing 'delay'
        $skillHex  = Get-FieldValue $Thing 'skill'

        $skillType = $null
        if ($skillHex -and $SkillTypeMap.ContainsKey($skillHex.ToLower())) {
            $skillType = $SkillTypeMap[$skillHex.ToLower()]
        }
        if ($skillType) { $item['Skill Type'] = $skillType }

        if ($damage) { $item['DMG'] = [int]$damage }
        if ($delay)  { $item['Delay'] = [int]$delay }
    }

    # Parse stats from description
    $stats = Parse-Stats $desc
    foreach ($key in $stats.Keys) {
        $item[$key] = $stats[$key]
    }

    $item['Jobs']  = $jobs
    $item['Name2'] = $canonName

    # Add alias if abbreviated name differs from canonical
    # Use the comma operator to ensure single-element @() is not unwrapped by PS5.1
    if ($name -ne $canonName) {
        $item['Aliases'] = [object[]]@($name)
    } else {
        $item['Aliases'] = $null
    }

    return $item
}

# ---------------------------------------------------------------------------
# Load all existing JSON data
# ---------------------------------------------------------------------------
Write-Host "`n=== Loading existing JSON data ==="
$JsonData = @{}      # filename (e.g. head.json) -> [System.Collections.ArrayList]
$Modified = @{}      # filename -> $true if changed

foreach ($jsonFile in ($JsonFiles.Values | Sort-Object -Unique)) {
    $path = Join-Path $DataDir $jsonFile
    $raw  = [System.IO.File]::ReadAllText($path, [System.Text.Encoding]::UTF8)
    $arr  = $raw | ConvertFrom-Json
    $list = New-Object System.Collections.ArrayList
    foreach ($item in $arr) { [void]$list.Add($item) }
    $JsonData[$jsonFile] = $list
    $Modified[$jsonFile] = $false
    Write-Host "  Loaded $jsonFile : $($list.Count) items"
}

# ---------------------------------------------------------------------------
# Build lookup indexes for existing items
# ---------------------------------------------------------------------------
function Build-Lookups {
    param([System.Collections.ArrayList]$List)
    $byName    = @{}  # lowercase name -> index list
    $byName2   = @{}  # lowercase Name2 -> index list
    $byAlias   = @{}  # lowercase alias -> index list
    for ($i = 0; $i -lt $List.Count; $i++) {
        $item = $List[$i]
        if ($item.Name) {
            $key = $item.Name.ToLower()
            if (-not $byName.ContainsKey($key)) { $byName[$key] = New-Object System.Collections.ArrayList }
            [void]$byName[$key].Add($i)
        }
        if ($item.Name2) {
            $key = $item.Name2.ToLower()
            if (-not $byName2.ContainsKey($key)) { $byName2[$key] = New-Object System.Collections.ArrayList }
            [void]$byName2[$key].Add($i)
        }
        $hasAliasesProp = $item | Get-Member -Name 'Aliases' -ErrorAction SilentlyContinue
        if ($hasAliasesProp -and $item.Aliases) {
            foreach ($alias in $item.Aliases) {
                if ($alias) {
                    $key = $alias.ToLower()
                    if (-not $byAlias.ContainsKey($key)) { $byAlias[$key] = New-Object System.Collections.ArrayList }
                    [void]$byAlias[$key].Add($i)
                }
            }
        }
    }
    return @{ ByName = $byName; ByName2 = $byName2; ByAlias = $byAlias }
}

# Build lookups for each file
$Lookups = @{}
foreach ($jsonFile in $JsonData.Keys) {
    $Lookups[$jsonFile] = Build-Lookups $JsonData[$jsonFile]
}

# ---------------------------------------------------------------------------
# Process one XML item
# ---------------------------------------------------------------------------
function Process-Item {
    param(
        $Thing,
        [bool]$IsWeapon,
        [bool]$IsAccessorySource  # true = ArmorDatExport (all accessories regardless of iLevel)
    )

    $name    = Get-FieldValue $Thing 'name'
    $logName = Get-FieldValue $Thing 'log-name-singular'
    $desc    = Get-FieldValue $Thing 'description'
    $slotsHex = Get-FieldValue $Thing 'slots'
    $iLevelStr = Get-FieldValue $Thing 'iLevel'
    $jobsHex = Get-FieldValue $Thing 'jobs'

    # Skip invalid items
    if ([string]::IsNullOrWhiteSpace($name) -or $name -eq '.') { return }
    if ([string]::IsNullOrWhiteSpace($logName) -or $logName -eq '.') { return }
    if ($name -like 'Hexed *') { return }

    # iLevel filter
    $iLevel = 0
    if ($iLevelStr) { [void][int]::TryParse($iLevelStr, [ref]$iLevel) }

    if ($IsAccessorySource) {
        # Only process designated accessory slots, regardless of iLevel
        if ($slotsHex -notin $AccessorySlots) { return }
    } else {
        # Armor2DatExport or WeaponDatExport: require iLevel >= 119
        # Exception: grips (weapon slot 0002, DMG=0) have iLevel=0 by FFXI convention
        if ($iLevel -lt 119) {
            $dmg = Get-FieldValue $Thing 'damage'
            $isGrip = ($IsWeapon -and $slotsHex -eq '0002' -and ($dmg -eq '0' -or [string]::IsNullOrEmpty($dmg)))
            if (-not $isGrip) { return }
        }
    }

    # Determine target JSON file
    if (-not $JsonFiles.ContainsKey($slotsHex)) { return }
    $jsonFile = $JsonFiles[$slotsHex]

    $list    = $JsonData[$jsonFile]
    $lookups = $Lookups[$jsonFile]

    # Canonical (full) name from log-name-singular title-cased
    $canonName = Get-TitleCase $logName

    # Try to find an existing match:
    # 1. Exact match on item.Name (case-insensitive)
    # 2. Exact match on TitleCase(log-name-singular)
    $matchIdx = -1

    $searchKeys = @($name.ToLower(), $canonName.ToLower())
    $searchKeys = $searchKeys | Select-Object -Unique

    foreach ($searchKey in $searchKeys) {
        if ($matchIdx -ge 0) { break }
        if ($lookups.ByName.ContainsKey($searchKey)) {
            $matchIdx = $lookups.ByName[$searchKey][0]
        }
    }
    # Also check Name2 and Aliases
    if ($matchIdx -lt 0) {
        foreach ($searchKey in $searchKeys) {
            if ($matchIdx -ge 0) { break }
            if ($lookups.ByName2.ContainsKey($searchKey)) {
                $matchIdx = $lookups.ByName2[$searchKey][0]
            }
        }
    }
    if ($matchIdx -lt 0) {
        foreach ($searchKey in $searchKeys) {
            if ($matchIdx -ge 0) { break }
            if ($lookups.ByAlias.ContainsKey($searchKey)) {
                $matchIdx = $lookups.ByAlias[$searchKey][0]
            }
        }
    }

    if ($matchIdx -ge 0) {
        # --- Matched existing item ---
        $existing = $list[$matchIdx]
        $changed  = $false

        # Update jobs if empty
        $existingJobs = $existing.Jobs
        $jobsEmpty = ($null -eq $existingJobs)
        if (-not $jobsEmpty) {
            # Could be a single string, array, or empty array from ConvertFrom-Json
            $jobsCount = 0
            try { $jobsCount = @($existingJobs).Count } catch { $jobsCount = 0 }
            if ($jobsCount -eq 0) { $jobsEmpty = $true }
        }
        if ($jobsEmpty) {
            $newJobs = Decode-Jobs $jobsHex
            $newJobsCount = 0
            try { $newJobsCount = @($newJobs).Count } catch { $newJobsCount = 0 }
            if ($newJobsCount -gt 0) {
                $existing | Add-Member -MemberType NoteProperty -Name 'Jobs' -Value ([object[]]@($newJobs)) -Force
                $changed = $true
            }
        }

        # Add alias if name is abbreviated
        if ($name -ne $canonName) {
            $aliasProp = $existing | Get-Member -Name 'Aliases' -ErrorAction SilentlyContinue
            $currentAliases = $null
            if ($aliasProp) { $currentAliases = $existing.Aliases }
            $alreadyHasAlias = $false
            if ($currentAliases) {
                foreach ($a in $currentAliases) {
                    if ($a -and $a.ToLower() -eq $name.ToLower()) {
                        $alreadyHasAlias = $true
                        break
                    }
                }
            }
            if (-not $alreadyHasAlias) {
                $newAliases = New-Object System.Collections.Generic.List[object]
                if ($currentAliases) {
                    foreach ($a in $currentAliases) { if ($a) { $newAliases.Add([object]$a) } }
                }
                $newAliases.Add([object]$name)
                $existing | Add-Member -MemberType NoteProperty -Name 'Aliases' -Value ([object[]]$newAliases.ToArray()) -Force
                $changed = $true
            }
        }

        if ($changed) {
            $Modified[$jsonFile] = $true
        }
        return  # Do NOT overwrite existing stats
    }

    # --- New item: build and add ---
    $newItem = Build-NewItem -Thing $Thing -SlotHex $slotsHex -IsWeapon $IsWeapon

    # Validate: must have at least a name
    if (-not $newItem['Name']) { return }

    [void]$list.Add([PSCustomObject]$newItem)
    $Modified[$jsonFile] = $true

    # Update lookups so subsequent runs don't double-add
    $addedIdx = $list.Count - 1
    $nameLower = $newItem['Name'].ToLower()
    if (-not $lookups.ByName.ContainsKey($nameLower)) {
        $lookups.ByName[$nameLower] = New-Object System.Collections.ArrayList
    }
    [void]$lookups.ByName[$nameLower].Add($addedIdx)

    return $newItem
}

# ---------------------------------------------------------------------------
# Process XML source files
# ---------------------------------------------------------------------------
function Process-XmlFile {
    param(
        [string]$XmlPath,
        [bool]$IsWeapon,
        [bool]$IsAccessorySource,
        [string]$Label
    )

    Write-Host "`n=== Processing $Label ==="
    $xmlDoc = New-Object System.Xml.XmlDocument
    $xmlDoc.Load($XmlPath)
    $root = $xmlDoc.DocumentElement

    $totalItems  = 0
    $addedItems  = 0
    $updatedItems = 0

    # Count before
    $beforeCounts = @{}
    foreach ($f in $JsonData.Keys) { $beforeCounts[$f] = $JsonData[$f].Count }

    foreach ($thing in $root.ChildNodes) {
        $totalItems++
        $result = Process-Item -Thing $thing -IsWeapon $IsWeapon -IsAccessorySource $IsAccessorySource
        if ($result) { $addedItems++ }
    }

    # Count updates (modified but not added)
    foreach ($f in $JsonData.Keys) {
        $delta = $JsonData[$f].Count - $beforeCounts[$f]
        if ($delta -gt 0) {
            Write-Host "  $f : +$delta new items"
        }
    }
    Write-Host "  Total XML items examined: $totalItems"
}

# Counts snapshot before all processing
$beforeAll = @{}
foreach ($f in $JsonData.Keys) { $beforeAll[$f] = $JsonData[$f].Count }

# 1. Armor2DatExport.xml  — iLevel 119+ armor (head/body/hands/legs/feet/shields)
Process-XmlFile -XmlPath $XmlFiles.Armor2 -IsWeapon $false -IsAccessorySource $false -Label 'Armor2DatExport.xml'

# 2. ArmorDatExport.xml   — accessories (neck/waist/ear/ring/back), all iLevels
Process-XmlFile -XmlPath $XmlFiles.ArmorDat -IsWeapon $false -IsAccessorySource $true -Label 'ArmorDatExport.xml (accessories)'

# 3. WeaponDatExport.xml  — iLevel 119+ weapons/ranged/ammo
Process-XmlFile -XmlPath $XmlFiles.Weapons -IsWeapon $true -IsAccessorySource $false -Label 'WeaponDatExport.xml'

# 4. NewWeaponExport.xml  — new iLevel 119+ weapons + grips (iLevel=0 allowed)
Process-XmlFile -XmlPath $XmlFiles.NewWeapons -IsWeapon $true  -IsAccessorySource $false -Label 'NewWeaponExport.xml'

# 5. NewArmorExport.xml   — new iLevel 119+ armor
Process-XmlFile -XmlPath $XmlFiles.NewArmor   -IsWeapon $false -IsAccessorySource $false -Label 'NewArmorExport.xml'

# ---------------------------------------------------------------------------
# Save modified files
# ---------------------------------------------------------------------------
Write-Host "`n=== Saving modified JSON files ==="
$savedCount = 0
foreach ($jsonFile in ($Modified.Keys | Sort-Object)) {
    if ($Modified[$jsonFile]) {
        $path  = Join-Path $DataDir $jsonFile
        $list  = $JsonData[$jsonFile]
        $before = $beforeAll[$jsonFile]
        $after  = $list.Count
        $delta  = $after - $before

        # Convert to plain array for serialization
        $arr = @()
        foreach ($item in $list) { $arr += $item }

        $json = $arr | ConvertTo-Json -Depth 10
        [System.IO.File]::WriteAllText($path, $json, [System.Text.Encoding]::UTF8)

        $deltaStr = if ($delta -gt 0) { "+$delta" } else { "(updated)" }
        Write-Host "  Saved $jsonFile  ($before -> $after items, $deltaStr)"
        $savedCount++
    }
}

if ($savedCount -eq 0) {
    Write-Host "  No files needed updating."
} else {
    Write-Host "`n  $savedCount file(s) saved."
}

Write-Host "`n=== Import complete ==="
