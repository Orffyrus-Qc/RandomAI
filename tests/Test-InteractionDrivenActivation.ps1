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

Assert-True ($source.Contains('[Info("Random AI", "Orffyrus", "1.13.0")]')) "Expected Apex Evolution 1.13.0."
Assert-True (-not $source.Contains("private void OnServerInitialized()")) "Ambient startup activation must remain disabled."
Assert-True (-not $source.Contains("private void OnEntitySpawned(")) "Spawn-time activation must remain disabled."
Assert-True (-not $source.Contains("SweepAptitudeRerolls")) "The global aptitude sweep must remain disabled."
Assert-True (-not $source.Contains("AptitudeSweepIntervalSeconds")) "The global aptitude timer constant must remain removed."

$damageStart = $source.IndexOf("private void OnEntityTakeDamage", [StringComparison]::Ordinal)
$damageEnd = $source.IndexOf("private void TryDebugDamage", $damageStart, [StringComparison]::Ordinal)
Assert-True ($damageStart -ge 0 -and $damageEnd -gt $damageStart) "Could not isolate the damage hook."
$damageHook = $source.Substring($damageStart, $damageEnd - $damageStart)
$playerVictimActivation = $damageHook.IndexOf("ActivateForPlayerInteraction(entity, attacker);", [StringComparison]::Ordinal)
$playerAttackerActivation = $damageHook.IndexOf("ActivateForPlayerInteraction(attacker, entity);", [StringComparison]::Ordinal)
$damageScaling = $damageHook.IndexOf("info.damageTypes.ScaleAll", [StringComparison]::Ordinal)
Assert-True ($playerVictimActivation -ge 0) "Player-to-NPC interaction activation is missing."
Assert-True ($playerAttackerActivation -ge 0) "NPC-to-player interaction activation is missing."
Assert-True ($damageScaling -gt $playerVictimActivation -and $damageScaling -gt $playerAttackerActivation) "Activation must occur before outgoing damage scaling."

Assert-True ($source.Contains('"chicken"')) "Chicken support is missing."
Assert-True ($source.Contains('"snake.entity"')) "The current snake prefab is missing."
Assert-True ($source.Contains('modifiers.SpeedAdapter = "SnakeHazard";')) "The snake slither-speed adapter is missing."
Assert-True ($source.Contains('["chicken"] = Settings(0.7f, 1.5f, 0.8f, 1.2f)')) "Chicken defaults are missing."
Assert-True ($source.Contains('["snake"] = Settings(0.75f, 1.5f, 0.8f, 1.25f)')) "Snake defaults are missing."

$rerollStart = $source.IndexOf("private void RerollChatCommand", [StringComparison]::Ordinal)
$inspectStart = $source.IndexOf("private void InspectNpcCommand", [StringComparison]::Ordinal)
Assert-True ($rerollStart -ge 0 -and $inspectStart -gt $rerollStart) "Could not isolate admin activation commands."
$rerollBody = $source.Substring($rerollStart, $inspectStart - $rerollStart)
$inspectBody = $source.Substring($inspectStart)
Assert-True ($rerollBody.Contains("TryApplyModifiers(entity);")) "Admin reroll must intentionally activate its target."
Assert-True ($inspectBody.Contains("TryApplyModifiers(entity);")) "Admin inspect must intentionally activate its target."

Write-Output "Interaction-driven activation checks passed."
