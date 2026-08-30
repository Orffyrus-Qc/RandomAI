[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$sourcePath = Join-Path $PSScriptRoot "..\RandomAI.cs"
$source = Get-Content -LiteralPath $sourcePath -Raw

function Assert-True {
    param(
        [Parameter(Mandatory)]
        [bool]$Condition,

        [Parameter(Mandatory)]
        [string]$Message
    )

    if (-not $Condition) {
        throw $Message
    }
}

Assert-True ($source.Contains("private const float DefaultBossChance = 0.07f;")) "The default 7% Apex chance is missing."
Assert-True ($source.Contains("private const float DefaultBossGrowthPerKill = 0.2f;")) "The default 20% kill growth is missing."
Assert-True ($source.Contains("private const float DefaultBossMaxGrowthMultiplier = 2f;")) "The default 2.00x growth cap is missing."
Assert-True ($source.Contains("private const float DefaultBossMaxAnimalScaleMultiplier = 1.5f;")) "The default 1.50x animal scale cap is missing."

$applyStart = $source.IndexOf("private void TryApplyModifiers", [StringComparison]::Ordinal)
$speedStart = $source.IndexOf("private bool TryApplySpeed", $applyStart, [StringComparison]::Ordinal)
Assert-True ($applyStart -ge 0 -and $speedStart -gt $applyStart) "Could not isolate interaction-driven activation."
$applyBody = $source.Substring($applyStart, $speedStart - $applyStart)
Assert-True ($applyBody.Contains("UnityEngine.Random.value < configData.BossChance")) "Apex status must be rolled during activation."
Assert-True ($applyBody.Contains("BossScaleEligible = isBoss && SupportedAnimals.Contains(shortName)")) "Only supported animals may receive visual growth."

$growthStart = $source.IndexOf("private void TryGrowBossFromKill", [StringComparison]::Ordinal)
$victimStart = $source.IndexOf("private bool IsBossGrowthVictim", $growthStart, [StringComparison]::Ordinal)
Assert-True ($growthStart -ge 0 -and $victimStart -gt $growthStart) "Could not isolate Apex kill growth."
$growthBody = $source.Substring($growthStart, $victimStart - $growthStart)
Assert-True ($growthBody.Contains("npcModifiers.TryGetValue(killer.net.ID")) "Only an already tracked killer may grow."
Assert-True (-not $growthBody.Contains("TryApplyModifiers(killer")) "Kill handling must not activate an ambient killer."
Assert-True ($growthBody.Contains("oldGrowth * (1f + configData.BossGrowthPerKill)")) "Kill growth must compound from the current value."
Assert-True ($growthBody.Contains("configData.BossMaxGrowthMultiplier")) "Kill growth must use the configured cap."

Assert-True ($source.Contains("return IsSupportedTarget(NormalizePrefabName(victim.ShortPrefabName));")) "Supported NPC and animal victims must count."
Assert-True ($source.Contains("if (victim is BasePlayer)")) "Human victims must count."
Assert-True ($source.Contains("entity.transform.localScale = modifiers.OriginalScale * scaleMultiplier;")) "Animal growth must use uniform scale."
Assert-True ($source.Contains("entity.networkEntityScale = true;")) "Animal growth must be replicated to clients."
Assert-True ($source.Contains("entity.networkEntityScale = modifiers.OriginalNetworkEntityScale;")) "Unload must restore the original scale replication flag."
Assert-True ($source.Contains("RestoreBossScale(entity, pair.Value);")) "Unload must restore original animal scale."
Assert-True ($source.Contains('"NpcInspectInfoV5"')) "Targeted inspection must expose Apex state."

Write-Output "Apex Evolution source checks passed."
