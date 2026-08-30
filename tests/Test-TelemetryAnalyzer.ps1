[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$analyzer = Join-Path $PSScriptRoot "..\tools\Analyze-RandomAITelemetry.ps1"
$testRoot = Join-Path ([IO.Path]::GetTempPath()) ("RandomAI-telemetry-analyzer-" + [Guid]::NewGuid().ToString("N"))

function Assert-True {
    param(
        [Parameter(Mandatory)]
        [bool]$Condition,

        [Parameter(Mandatory)]
        [string]$Message
    )

    if (-not $Condition) {
        throw "Assertion failed: $Message"
    }
}

function Write-Utf8NoBom {
    param(
        [Parameter(Mandatory)]
        [string]$Path,

        [Parameter(Mandatory)]
        [string]$Content
    )

    [IO.File]::WriteAllText($Path, $Content, [Text.UTF8Encoding]::new($false))
}

$summaryHeader = "prefab,spawns,completed_encounters,player_combat_encounters,player_involved_deaths,player_involved_escapes,deaths,player_kills,npc_kills,environmental_deaths,escaped_encounters,administrative_removals,censored_samples,mean_ttk_seconds,mean_speed_multiplier,mean_health_multiplier,total_damage_received,total_damage_dealt,populated_roll_cells"
$matrixHeader = "prefab,speed_bucket,health_bucket,spawns,completed_encounters,player_combat_encounters,player_involved_deaths,player_involved_escapes,deaths,player_kills,npc_kills,environmental_deaths,escaped_encounters,administrative_removals,censored_samples,mean_ttk_seconds,total_damage_received,total_damage_dealt"
$summaryCsv = @"
$summaryHeader
wolf2,20,14,8,5,3,8,6,1,1,4,1,1,18.5,1.1,1.05,900,400,2
scientistnpc_heavy,5,4,4,2,2,2,2,0,0,2,0,0,30,0.9,1.2,500,250,1
"@
$matrixCsv = @"
$matrixHeader
wolf2,0.8-0.9,0.9-1.0,6,4,4,3,1,3,3,0,0,1,0,0,15,300,100
wolf2,1.1-1.2,1.2-1.3,4,4,4,2,2,2,2,0,0,2,0,0,22,350,200
scientistnpc_heavy,0.8-0.9,1.1-1.2,5,4,4,2,2,2,2,0,0,2,0,0,30,500,250
"@

try {
    [void](New-Item -ItemType Directory -Path $testRoot)
    $summaryPath = Join-Path $testRoot "RandomAI_Telemetry_Summary.csv"
    $matrixPath = Join-Path $testRoot "RandomAI_Telemetry_Matrix.csv"
    $reportPath = Join-Path $testRoot "report.md"
    Write-Utf8NoBom -Path $summaryPath -Content $summaryCsv
    Write-Utf8NoBom -Path $matrixPath -Content $matrixCsv

    & $analyzer `
        -DataDirectory $testRoot `
        -CommonTarget 8 `
        -RareTarget 4 `
        -RarePrefab "scientistnpc_heavy" `
        -MinimumCellSamples 4 `
        -OutputPath $reportPath | Out-Null

    $report = Get-Content -Raw -LiteralPath $reportPath
    Assert-True ($report.Contains("wolf2 | READY FOR REVIEW")) "common prefab should reach its explicit sample target"
    Assert-True ($report.Contains("scientistnpc_heavy | READY FOR REVIEW")) "rare prefab should use the rare target"
    Assert-True ($report.Contains("8/14 (57.1%)")) "partial migrated lifecycle attribution should be reported without failing validation"
    Assert-True ($report.Contains("62.5%")) "player death rate should be calculated"
    Assert-True ($report.Contains("## Well-sampled roll cells")) "well-sampled cell table should be emitted"
    Assert-True ($report.Contains('Sources: `RandomAI_Telemetry_Summary.csv` and `RandomAI_Telemetry_Matrix.csv`.')) "source filenames should render as Markdown code"

    $firstHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $reportPath).Hash
    & $analyzer `
        -DataDirectory $testRoot `
        -CommonTarget 8 `
        -RareTarget 4 `
        -RarePrefab "scientistnpc_heavy" `
        -MinimumCellSamples 4 `
        -OutputPath $reportPath | Out-Null
    $secondHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $reportPath).Hash
    Assert-True ($firstHash -eq $secondHash) "identical inputs should produce a byte-identical report"

    $invalidMatrix = $matrixCsv.Replace(
        "wolf2,0.8-0.9,0.9-1.0,6,4,4,3,1,3,3,0,0,1,0,0,15,300,100",
        "wolf2,0.8-0.9,0.9-1.0,21,4,4,3,1,3,3,0,0,1,0,0,15,300,100")
    Write-Utf8NoBom -Path $matrixPath -Content $invalidMatrix
    $invalidRejected = $false
    try {
        & $analyzer -DataDirectory $testRoot -OutputPath $reportPath | Out-Null
    }
    catch {
        $invalidRejected = $_.Exception.Message.Contains("exceeds summary")
    }
    Assert-True $invalidRejected "matrix totals above the summary must be rejected"

    $missingPlayerCombat = $matrixCsv.Replace(
        "scientistnpc_heavy,0.8-0.9,1.1-1.2,5,4,4,2,2,2,2,0,0,2,0,0,30,500,250",
        "scientistnpc_heavy,0.8-0.9,1.1-1.2,5,4,3,2,1,2,2,0,0,2,0,0,30,500,250")
    Write-Utf8NoBom -Path $matrixPath -Content $missingPlayerCombat
    $missingPlayerCombatRejected = $false
    try {
        & $analyzer -DataDirectory $testRoot -OutputPath $reportPath | Out-Null
    }
    catch {
        $missingPlayerCombatRejected = $_.Exception.Message.Contains("must match exactly")
    }
    Assert-True $missingPlayerCombatRejected "player-combat counts must reconcile exactly with roll cells"

    Write-Utf8NoBom -Path $summaryPath -Content ($summaryHeader + [Environment]::NewLine)
    Write-Utf8NoBom -Path $matrixPath -Content ($matrixHeader + [Environment]::NewLine)
    & $analyzer -DataDirectory $testRoot -OutputPath $reportPath | Out-Null
    $emptyReport = Get-Content -Raw -LiteralPath $reportPath
    Assert-True ($emptyReport.Contains("No prefab telemetry rows were present.")) "header-only exports should produce a collection-needed report"

    Write-Output "All Random AI telemetry analyzer tests passed."
}
finally {
    if (Test-Path -LiteralPath $testRoot) {
        Remove-Item -LiteralPath $testRoot -Recurse -Force
    }
}
