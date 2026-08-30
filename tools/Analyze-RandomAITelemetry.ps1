[CmdletBinding()]
param(
    [Parameter()]
    [string]$DataDirectory = (Get-Location).Path,

    [Parameter()]
    [ValidateRange(1, 1000000)]
    [int]$CommonTarget = 200,

    [Parameter()]
    [ValidateRange(1, 1000000)]
    [int]$RareTarget = 50,

    [Parameter()]
    [string[]]$RarePrefab = @(),

    [Parameter()]
    [ValidateRange(1, 1000000)]
    [int]$MinimumCellSamples = 10,

    [Parameter()]
    [string]$OutputPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$invariantCulture = [Globalization.CultureInfo]::InvariantCulture
$summaryFileName = "RandomAI_Telemetry_Summary.csv"
$matrixFileName = "RandomAI_Telemetry_Matrix.csv"
if (-not $PSBoundParameters.ContainsKey("DataDirectory")) {
    $packagedDataDirectory = Join-Path $PSScriptRoot "server\oxide\data"
    if (Test-Path -LiteralPath $packagedDataDirectory -PathType Container) {
        $DataDirectory = $packagedDataDirectory
    }
}
$summaryPath = Join-Path $DataDirectory $summaryFileName
$matrixPath = Join-Path $DataDirectory $matrixFileName

function Assert-RequiredColumns {
    param(
        [Parameter(Mandatory)]
        [string]$Path,

        [Parameter(Mandatory)]
        [string[]]$Columns
    )

    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw "Telemetry export was not found: $Path"
    }

    $header = Get-Content -LiteralPath $Path -TotalCount 1
    if ([string]::IsNullOrWhiteSpace($header)) {
        throw "Telemetry export has no header: $Path"
    }

    $actualColumns = @($header -split ",")
    foreach ($column in $Columns) {
        if ($actualColumns -cnotcontains $column) {
            throw "Telemetry export '$Path' is missing required column '$column'."
        }
    }
}

function Get-ColumnValue {
    param(
        [Parameter(Mandatory)]
        [psobject]$Row,

        [Parameter(Mandatory)]
        [string]$Column,

        [Parameter(Mandatory)]
        [string]$Context
    )

    $property = $Row.PSObject.Properties[$Column]
    if ($null -eq $property) {
        throw "$Context is missing column '$Column'."
    }

    return [string]$property.Value
}

function ConvertTo-NonNegativeInt64 {
    param(
        [Parameter(Mandatory)]
        [psobject]$Row,

        [Parameter(Mandatory)]
        [string]$Column,

        [Parameter(Mandatory)]
        [string]$Context
    )

    $text = Get-ColumnValue -Row $Row -Column $Column -Context $Context
    [long]$value = 0
    $valid = [long]::TryParse(
        $text,
        [Globalization.NumberStyles]::Integer,
        $invariantCulture,
        [ref]$value)
    if (-not $valid -or $value -lt 0) {
        throw "$Context has invalid non-negative integer '$text' in '$Column'."
    }

    return $value
}

function ConvertTo-NonNegativeDouble {
    param(
        [Parameter(Mandatory)]
        [psobject]$Row,

        [Parameter(Mandatory)]
        [string]$Column,

        [Parameter(Mandatory)]
        [string]$Context
    )

    $text = Get-ColumnValue -Row $Row -Column $Column -Context $Context
    [double]$value = 0
    $valid = [double]::TryParse(
        $text,
        [Globalization.NumberStyles]::Float,
        $invariantCulture,
        [ref]$value)
    if (-not $valid -or $value -lt 0 -or [double]::IsNaN($value) -or [double]::IsInfinity($value)) {
        throw "$Context has invalid non-negative number '$text' in '$Column'."
    }

    return $value
}

function Get-WilsonInterval {
    param(
        [Parameter(Mandatory)]
        [long]$Successes,

        [Parameter(Mandatory)]
        [long]$Trials
    )

    if ($Trials -eq 0) {
        return @(0.0, 1.0)
    }

    $z = 1.959963984540054
    $proportion = [double]$Successes / $Trials
    $zSquared = $z * $z
    $denominator = 1.0 + ($zSquared / $Trials)
    $center = ($proportion + ($zSquared / (2.0 * $Trials))) / $denominator
    $margin = ($z / $denominator) * [Math]::Sqrt(
        (($proportion * (1.0 - $proportion)) / $Trials) +
        ($zSquared / (4.0 * $Trials * $Trials)))
    return @(
        [Math]::Max(0.0, $center - $margin),
        [Math]::Min(1.0, $center + $margin))
}

function Format-Percent {
    param([double]$Value)

    return ($Value * 100.0).ToString("0.0", $invariantCulture) + "%"
}

function Format-Number {
    param([double]$Value)

    return $Value.ToString("0.###", $invariantCulture)
}

function Escape-MarkdownCell {
    param([string]$Value)

    if ($null -eq $Value) {
        return ""
    }

    return $Value.Replace("|", "\|").Replace("`r", " ").Replace("`n", " ")
}

$summaryRequiredColumns = @(
    "prefab",
    "spawns",
    "completed_encounters",
    "player_combat_encounters",
    "player_involved_deaths",
    "player_involved_escapes",
    "deaths",
    "escaped_encounters",
    "administrative_removals",
    "censored_samples",
    "mean_ttk_seconds",
    "total_damage_received",
    "total_damage_dealt",
    "populated_roll_cells")
$matrixRequiredColumns = @(
    "prefab",
    "speed_bucket",
    "health_bucket",
    "spawns",
    "completed_encounters",
    "player_combat_encounters",
    "player_involved_deaths",
    "player_involved_escapes",
    "deaths",
    "escaped_encounters",
    "administrative_removals",
    "censored_samples",
    "mean_ttk_seconds",
    "total_damage_received",
    "total_damage_dealt")

Assert-RequiredColumns -Path $summaryPath -Columns $summaryRequiredColumns
Assert-RequiredColumns -Path $matrixPath -Columns $matrixRequiredColumns

$summaryRows = @(Import-Csv -LiteralPath $summaryPath)
$matrixRows = @(Import-Csv -LiteralPath $matrixPath)
$summaries = [Collections.Generic.Dictionary[string, object]]::new([StringComparer]::OrdinalIgnoreCase)
$matrixByPrefab = [Collections.Generic.Dictionary[string, object]]::new([StringComparer]::OrdinalIgnoreCase)
$seenCells = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$rarePrefabs = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
foreach ($prefab in $RarePrefab) {
    if (-not [string]::IsNullOrWhiteSpace($prefab)) {
        [void]$rarePrefabs.Add($prefab.Trim())
    }
}

foreach ($row in $summaryRows) {
    $prefab = (Get-ColumnValue -Row $row -Column "prefab" -Context "Summary row").Trim()
    if ([string]::IsNullOrWhiteSpace($prefab)) {
        throw "Summary export contains a row with an empty prefab."
    }
    if ($summaries.ContainsKey($prefab)) {
        throw "Summary export contains duplicate prefab '$prefab'."
    }

    $context = "Summary prefab '$prefab'"
    $summary = [pscustomobject]@{
        Prefab = $prefab
        Spawns = ConvertTo-NonNegativeInt64 $row "spawns" $context
        Completed = ConvertTo-NonNegativeInt64 $row "completed_encounters" $context
        PlayerCombat = ConvertTo-NonNegativeInt64 $row "player_combat_encounters" $context
        PlayerDeaths = ConvertTo-NonNegativeInt64 $row "player_involved_deaths" $context
        PlayerEscapes = ConvertTo-NonNegativeInt64 $row "player_involved_escapes" $context
        Deaths = ConvertTo-NonNegativeInt64 $row "deaths" $context
        Escapes = ConvertTo-NonNegativeInt64 $row "escaped_encounters" $context
        Administrative = ConvertTo-NonNegativeInt64 $row "administrative_removals" $context
        Censored = ConvertTo-NonNegativeInt64 $row "censored_samples" $context
        MeanTimeToKill = ConvertTo-NonNegativeDouble $row "mean_ttk_seconds" $context
        DamageReceived = ConvertTo-NonNegativeDouble $row "total_damage_received" $context
        DamageDealt = ConvertTo-NonNegativeDouble $row "total_damage_dealt" $context
        PopulatedCells = ConvertTo-NonNegativeInt64 $row "populated_roll_cells" $context
    }

    if (($summary.PlayerDeaths + $summary.PlayerEscapes) -ne $summary.PlayerCombat) {
        throw "$context does not reconcile: player deaths plus player escapes must equal player-combat encounters."
    }
    if (($summary.Deaths + $summary.Escapes + $summary.Administrative + $summary.Censored) -ne $summary.Completed) {
        throw "$context does not reconcile: lifecycle outcomes must equal completed encounters."
    }
    if ($summary.PlayerCombat -gt $summary.Completed -or $summary.PlayerDeaths -gt $summary.Deaths -or $summary.PlayerEscapes -gt $summary.Escapes) {
        throw "$context does not reconcile: player-involved counts cannot exceed their corresponding lifecycle counts."
    }

    $summaries.Add($prefab, $summary)
}

foreach ($row in $matrixRows) {
    $prefab = (Get-ColumnValue -Row $row -Column "prefab" -Context "Matrix row").Trim()
    $speedBucket = (Get-ColumnValue -Row $row -Column "speed_bucket" -Context "Matrix row '$prefab'").Trim()
    $healthBucket = (Get-ColumnValue -Row $row -Column "health_bucket" -Context "Matrix row '$prefab'").Trim()
    if (-not $summaries.ContainsKey($prefab)) {
        throw "Matrix export contains prefab '$prefab' without a summary row."
    }
    if ([string]::IsNullOrWhiteSpace($speedBucket) -or [string]::IsNullOrWhiteSpace($healthBucket)) {
        throw "Matrix prefab '$prefab' contains an empty speed or health bucket."
    }

    $cellKey = "$prefab|$speedBucket|$healthBucket"
    if (-not $seenCells.Add($cellKey)) {
        throw "Matrix export contains duplicate roll cell '$cellKey'."
    }

    $context = "Matrix cell '$cellKey'"
    $cell = [pscustomobject]@{
        Prefab = $prefab
        SpeedBucket = $speedBucket
        HealthBucket = $healthBucket
        Spawns = ConvertTo-NonNegativeInt64 $row "spawns" $context
        Completed = ConvertTo-NonNegativeInt64 $row "completed_encounters" $context
        PlayerCombat = ConvertTo-NonNegativeInt64 $row "player_combat_encounters" $context
        PlayerDeaths = ConvertTo-NonNegativeInt64 $row "player_involved_deaths" $context
        PlayerEscapes = ConvertTo-NonNegativeInt64 $row "player_involved_escapes" $context
        Deaths = ConvertTo-NonNegativeInt64 $row "deaths" $context
        Escapes = ConvertTo-NonNegativeInt64 $row "escaped_encounters" $context
        Administrative = ConvertTo-NonNegativeInt64 $row "administrative_removals" $context
        Censored = ConvertTo-NonNegativeInt64 $row "censored_samples" $context
        MeanTimeToKill = ConvertTo-NonNegativeDouble $row "mean_ttk_seconds" $context
        DamageReceived = ConvertTo-NonNegativeDouble $row "total_damage_received" $context
        DamageDealt = ConvertTo-NonNegativeDouble $row "total_damage_dealt" $context
    }

    if (($cell.PlayerDeaths + $cell.PlayerEscapes) -ne $cell.PlayerCombat) {
        throw "$context does not reconcile: player deaths plus player escapes must equal player-combat encounters."
    }
    if (($cell.Deaths + $cell.Escapes + $cell.Administrative + $cell.Censored) -ne $cell.Completed) {
        throw "$context does not reconcile: lifecycle outcomes must equal completed encounters."
    }
    if ($cell.PlayerCombat -gt $cell.Completed -or $cell.PlayerDeaths -gt $cell.Deaths -or $cell.PlayerEscapes -gt $cell.Escapes) {
        throw "$context does not reconcile: player-involved counts cannot exceed their corresponding lifecycle counts."
    }

    if (-not $matrixByPrefab.ContainsKey($prefab)) {
        $matrixByPrefab.Add($prefab, [Collections.Generic.List[object]]::new())
    }
    $matrixByPrefab[$prefab].Add($cell)
}

$subsetCountFields = @(
    "Spawns",
    "Completed",
    "Deaths",
    "Escapes",
    "Administrative",
    "Censored")
$exactCountFields = @(
    "PlayerCombat",
    "PlayerDeaths",
    "PlayerEscapes")
$countFields = @($subsetCountFields) + @($exactCountFields)
$matrixTotalsByPrefab = [Collections.Generic.Dictionary[string, object]]::new([StringComparer]::OrdinalIgnoreCase)
foreach ($summary in $summaries.Values) {
    $cells = if ($matrixByPrefab.ContainsKey($summary.Prefab)) { @($matrixByPrefab[$summary.Prefab]) } else { @() }
    if ($summary.PopulatedCells -ne $cells.Count) {
        throw "Prefab '$($summary.Prefab)' does not reconcile: summary populated cells $($summary.PopulatedCells), matrix rows $($cells.Count)."
    }

    $totals = [ordered]@{}
    foreach ($field in $countFields) {
        [long]$cellTotal = 0
        foreach ($cell in $cells) {
            $cellTotal += [long]$cell.$field
        }
        if ($exactCountFields -contains $field -and $cellTotal -ne [long]$summary.$field) {
            throw "Prefab '$($summary.Prefab)' does not reconcile for '$field': summary $($summary.$field), matrix $cellTotal. Player-combat fields were introduced with roll cells and must match exactly."
        }
        if ($subsetCountFields -contains $field -and $cellTotal -gt [long]$summary.$field) {
            throw "Prefab '$($summary.Prefab)' is invalid for '$field': matrix $cellTotal exceeds summary $($summary.$field)."
        }
        $totals[$field] = $cellTotal
    }
    $matrixTotalsByPrefab.Add($summary.Prefab, [pscustomobject]$totals)
}

$report = [Text.StringBuilder]::new()
[void]$report.AppendLine("# Random AI telemetry tuning report")
[void]$report.AppendLine()
[void]$report.AppendLine(('Sources: `{0}` and `{1}`.' -f $summaryFileName, $matrixFileName))
[void]$report.AppendLine("Targets: $CommonTarget player-combat encounters for common prefabs; $RareTarget for explicitly listed rare prefabs. Minimum well-sampled roll cell: $MinimumCellSamples player-combat encounters.")
[void]$report.AppendLine()
[void]$report.AppendLine("## Validation")
[void]$report.AppendLine()
[void]$report.AppendLine("Passed: $($summaryRows.Count) prefab summary rows and $($matrixRows.Count) matrix rows have valid non-negative values. Player-combat and populated-cell counts match exactly; preserved lifecycle totals are valid supersets of matrix totals.")
[void]$report.AppendLine("Completed-encounter cell coverage can be lower than summary coverage after a schema 2 to 3 migration because preserved historical lifecycle aggregates intentionally have no reconstructed roll cells.")
[void]$report.AppendLine()
[void]$report.AppendLine("## Prefab readiness")
[void]$report.AppendLine()

if ($summaries.Count -eq 0) {
    [void]$report.AppendLine("No prefab telemetry rows were present. Enable staging telemetry and collect genuine player-versus-NPC encounters before tuning.")
}
else {
    [void]$report.AppendLine("| Prefab | Status | Player combat | Target | Progress | NPC death rate in player combat (95% CI) | NPC escape rate in player combat | Cell-attributed completed encounters | Roll cells | Cells meeting minimum |")
    [void]$report.AppendLine("| --- | --- | ---: | ---: | ---: | --- | ---: | ---: | ---: | ---: |")
    foreach ($summary in @($summaries.Values | Sort-Object Prefab)) {
        $target = if ($rarePrefabs.Contains($summary.Prefab)) { $RareTarget } else { $CommonTarget }
        $status = if ($summary.PlayerCombat -ge $target) { "READY FOR REVIEW" } else { "COLLECT" }
        $progress = [double]$summary.PlayerCombat / $target
        $deathRate = if ($summary.PlayerCombat -gt 0) { [double]$summary.PlayerDeaths / $summary.PlayerCombat } else { 0.0 }
        $escapeRate = if ($summary.PlayerCombat -gt 0) { [double]$summary.PlayerEscapes / $summary.PlayerCombat } else { 0.0 }
        $deathRateText = "n/a"
        $escapeRateText = "n/a"
        if ($summary.PlayerCombat -gt 0) {
            $interval = Get-WilsonInterval -Successes $summary.PlayerDeaths -Trials $summary.PlayerCombat
            $deathRateText = "$(Format-Percent $deathRate) ($(Format-Percent $interval[0])-$(Format-Percent $interval[1]))"
            $escapeRateText = Format-Percent $escapeRate
        }
        $cells = if ($matrixByPrefab.ContainsKey($summary.Prefab)) { @($matrixByPrefab[$summary.Prefab]) } else { @() }
        $wellSampledCells = @($cells | Where-Object PlayerCombat -ge $MinimumCellSamples).Count
        $attributedCompleted = [long]$matrixTotalsByPrefab[$summary.Prefab].Completed
        $attributionText = if ($summary.Completed -gt 0) {
            "$attributedCompleted/$($summary.Completed) ($(Format-Percent ([double]$attributedCompleted / $summary.Completed)))"
        }
        else {
            "0/0 (n/a)"
        }
        [void]$report.AppendLine("| $(Escape-MarkdownCell $summary.Prefab) | $status | $($summary.PlayerCombat) | $target | $(Format-Percent $progress) | $deathRateText | $escapeRateText | $attributionText | $($cells.Count) | $wellSampledCells |")
    }
}

[void]$report.AppendLine()
[void]$report.AppendLine("## Well-sampled roll cells")
[void]$report.AppendLine()
$wellSampled = @(@(
    foreach ($cells in $matrixByPrefab.Values) {
        foreach ($cell in $cells) {
            if ($cell.PlayerCombat -ge $MinimumCellSamples) {
                $cell
            }
        }
    }) | Sort-Object Prefab, SpeedBucket, HealthBucket)

if ($wellSampled.Count -eq 0) {
    [void]$report.AppendLine("No roll cell has reached the minimum sample count. Cell-level differences are not yet suitable for tuning decisions.")
}
else {
    [void]$report.AppendLine("| Prefab | Speed | Health | Player combat | NPC death rate in player combat (95% CI) | Mean death TTK (s) | Damage in | Damage out |")
    [void]$report.AppendLine("| --- | --- | --- | ---: | --- | ---: | ---: | ---: |")
    foreach ($cell in $wellSampled) {
        $deathRate = [double]$cell.PlayerDeaths / $cell.PlayerCombat
        $interval = Get-WilsonInterval -Successes $cell.PlayerDeaths -Trials $cell.PlayerCombat
        $deathRateText = "$(Format-Percent $deathRate) ($(Format-Percent $interval[0])-$(Format-Percent $interval[1]))"
        [void]$report.AppendLine("| $(Escape-MarkdownCell $cell.Prefab) | $(Escape-MarkdownCell $cell.SpeedBucket) | $(Escape-MarkdownCell $cell.HealthBucket) | $($cell.PlayerCombat) | $deathRateText | $(Format-Number $cell.MeanTimeToKill) | $(Format-Number $cell.DamageReceived) | $(Format-Number $cell.DamageDealt) |")
    }
}

[void]$report.AppendLine()
[void]$report.AppendLine("## Guardrails")
[void]$report.AppendLine()
[void]$report.AppendLine("- READY FOR REVIEW means only that the prefab reached its sample target; it is not an automatic range-change recommendation.")
[void]$report.AppendLine("- Use genuine player-versus-NPC encounters with representative equipment and group sizes. Exclude verifier-generated and NPC-only sessions from balance decisions.")
[void]$report.AppendLine("- Compare confidence intervals and well-sampled roll cells before changing defaults. Under-sampled cell differences should be treated as noise.")

$reportText = $report.ToString()
if (-not [string]::IsNullOrWhiteSpace($OutputPath)) {
    $resolvedOutputPath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
    $outputDirectory = Split-Path -Parent $resolvedOutputPath
    if (-not [string]::IsNullOrWhiteSpace($outputDirectory)) {
        [void](New-Item -ItemType Directory -Force -Path $outputDirectory)
    }
    [IO.File]::WriteAllText($resolvedOutputPath, $reportText, [Text.UTF8Encoding]::new($false))
}

Write-Output $reportText
