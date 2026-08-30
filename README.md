# RandomAI: Apex Evolution

This experimental 1.13.0 branch extends Random AI with rare Apex bosses. It applies evolving speed, health, damage, and combat-behavior variation to supported Rust scientist and animal NPCs while preserving the interaction-driven load profile introduced in 1.12.0.

uMod listing: https://umod.org/plugins/0EKYme2KXv

## Features

- Supports legacy `BaseNavigator`, current `RustNavMeshAgent`, `SimpleShark`, and dedicated `SnakeHazard` movement
- Recognizes current ScientistNPC, Scientist2, tunnel-dweller, underwater-dweller, and huntable-animal prefab names
- Supports chickens and snake hazards with their own conservative multiplier ranges
- Explicitly excludes horses, tutorial NPCs, zombies, corpses, test NPCs, and Frankenstein pets
- Activates and updates one NPC at a time only during real player combat or an explicit admin inspection/reroll; it does not scan or randomize the ambient world at startup
- Makes 7% of newly activated supported NPCs Apex bosses by default; no ambient boss scan or spawn-time roll runs
- Gives a tracked Apex boss 20% compounding growth after each confirmed supported-animal, NPC, or human kill, capped at 2.00x its current aptitude base
- Uniformly grows Apex animals with their stats, up to a conservative 1.50x visual scale; human NPCs receive stat growth without model scaling
- Reverts tracked speed and max-health changes on unload while preserving each NPC's health percentage
- Occasionally rerolls an activated NPC's speed, health, damage, and disposition on a later eligible player interaction after combat-safe cooldowns
- Lets NPCs independently flee, attack, stop fleeing, or become fight-to-the-death combatants
- Supports guarded legacy `AIState` and current Gen2 FSM behavior adapters
- Migrates existing configuration by adding missing keys without replacing valid custom ranges
- Validates finite, positive ranges and rejects excessive speed/damage (over 5x) or health (over 10x) values
- Provides opt-in aggregate balance telemetry, including exact 0.1x speed-by-health performance cells, without storing player identities or raw encounter logs
- Optional bounded debug diagnostics for applied speed, live health, and sampled combat damage
- All player-facing messages use the Lang API

## Permissions

This plugin uses the Oxide permission system.

- `randomai.npc.admin` - required for all commands below

## Commands

Chat commands use a `/` prefix. Console commands use the same names without `/`.

- `/npc.respawn` - removes all currently spawned supported NPCs; population spawners may replace them with newly randomized instances
- `/npc.reloadconfig` - reloads the configuration file; add `details` to also list every configured NPC type and its multiplier ranges
- `/npc.debug [on|off|status]` - persistently toggle or inspect live spawn/damage diagnostics
- `/npc.reroll` - chat only; look at an out-of-combat NPC within 10m to force a new aptitude and behavior roll
- `/npc.inspect` - chat only; look at an NPC within 10m to see speed, health, damage, disposition, reroll count, Apex status/kills/growth/size, and active encounter damage
- `/npc.telemetry status` - show whether collection is enabled, the inactivity timeout, and aggregate encounter counts
- `/npc.telemetry summary [prefab]` - show the ten largest prefab summaries or one exact prefab
- `/npc.telemetry matrix <prefab>` - show the busiest speed-by-health roll cells for one exact prefab
- `/npc.telemetry readiness [prefab] [target]` - compare player-combat samples with a target (default 200)
- `/npc.telemetry export` - write deterministic aggregate and speed-by-health CSV files to `oxide/data`
- `/npc.telemetry save` - immediately persist the aggregate dataset
- `/npc.telemetry reset confirm` - clear the aggregate dataset and begin fresh encounter tracking

## Configuration

```json
{
  "ConfigVersion": 7,
  "DebugMode": false,
  "DebugBroadcastToAdmins": true,
  "DebugPlayerCombatOnly": true,
  "DebugDamageCooldownSeconds": 0.5,
  "LogLevel": "Warning",
  "TelemetryEnabled": false,
  "TelemetryEncounterTimeoutSeconds": 60.0,
  "AptitudeRerollEnabled": true,
  "AptitudeCheckIntervalSeconds": 60.0,
  "AptitudeRerollChance": 0.05,
  "AptitudeCombatCooldownSeconds": 15.0,
  "BehaviorDecisionChanceOnDamage": 0.2,
  "BehaviorDecisionCooldownSeconds": 6.0,
  "BehaviorFleeChance": 0.2,
  "BehaviorAttackChance": 0.45,
  "BehaviorFightToDeathChance": 0.2,
  "BossesEnabled": true,
  "BossChance": 0.07,
  "BossGrowthPerKill": 0.2,
  "BossMaxGrowthMultiplier": 2.0,
  "BossScaleAnimals": true,
  "BossMaxAnimalScaleMultiplier": 1.5,
  "NpcMultipliers": {
    "default": { "MinSpeedMultiplier": 0.8, "MaxSpeedMultiplier": 1.2, "MinHealthMultiplier": 0.8, "MaxHealthMultiplier": 1.2, "MinDamageMultiplier": 0.8, "MaxDamageMultiplier": 1.2 },
    "chicken": { "MinSpeedMultiplier": 0.7, "MaxSpeedMultiplier": 1.5, "MinHealthMultiplier": 0.8, "MaxHealthMultiplier": 1.2, "MinDamageMultiplier": 0.8, "MaxDamageMultiplier": 1.2 },
    "snake": { "MinSpeedMultiplier": 0.75, "MaxSpeedMultiplier": 1.5, "MinHealthMultiplier": 0.8, "MaxHealthMultiplier": 1.25, "MinDamageMultiplier": 0.8, "MaxDamageMultiplier": 1.2 },
    "scientistnpc_heavy": { "MinSpeedMultiplier": 0.6, "MaxSpeedMultiplier": 1.2, "MinHealthMultiplier": 0.9, "MaxHealthMultiplier": 1.4, "MinDamageMultiplier": 0.8, "MaxDamageMultiplier": 1.2 },
    "wolf": { "MinSpeedMultiplier": 0.8, "MaxSpeedMultiplier": 2.2, "MinHealthMultiplier": 0.8, "MaxHealthMultiplier": 1.3, "MinDamageMultiplier": 0.8, "MaxDamageMultiplier": 1.2 }
  }
}
```

- `DebugMode` - enable spawn-roll and sampled damage diagnostics; `/npc.debug on` changes and saves this value
- `DebugBroadcastToAdmins` - also show diagnostic lines to connected authorized admins
- `DebugPlayerCombatOnly` - suppress ambient NPC-versus-NPC damage diagnostics by default
- `DebugDamageCooldownSeconds` - minimum interval per tracked NPC between damage messages, from 0.1 to 10 seconds
- `LogLevel` - `Verbose`, `Warning`, or `Error`
- `TelemetryEnabled` - opt in to anonymous aggregate balance measurements; disabled by default
- `TelemetryEncounterTimeoutSeconds` - close an inactive combat encounter as an escape after 10–600 seconds; defaults to 60
- `AptitudeRerollEnabled` - allow living NPCs to receive occasional new numeric and disposition rolls
- `AptitudeCheckIntervalSeconds` - minimum eligibility interval between per-NPC interaction-driven reroll checks, from 5–600 seconds; deadlines are jittered to avoid synchronized work
- `AptitudeRerollChance` - chance from 0–1 that an eligible later player interaction changes the NPC; no background reroll timer runs
- `AptitudeCombatCooldownSeconds` - minimum time since damage before speed, health, and damage may reroll; behavior can still change in combat
- `BehaviorDecisionChanceOnDamage` - chance that an eligible damage event causes a fresh flee/attack disposition decision
- `BehaviorDecisionCooldownSeconds` - minimum time between damage-driven decisions for the same NPC
- `BehaviorFleeChance`, `BehaviorAttackChance`, `BehaviorFightToDeathChance` - weighted disposition probabilities; their total must not exceed 1, and the remainder is neutral/stop-flee behavior. Flee/attack transitions require a recent valid combat target.
- `BossesEnabled` - enable the Apex boss roll for newly activated supported NPCs
- `BossChance` - probability from 0–1 that a newly activated supported NPC is an Apex boss; defaults to 0.07
- `BossGrowthPerKill` - compounding stat growth per confirmed supported-animal, NPC, or human kill; defaults to 0.20 and accepts values above 0 through 1
- `BossMaxGrowthMultiplier` - maximum Apex stat growth relative to the current aptitude base, from 1–3; defaults to 2.00
- `BossScaleAnimals` - let Apex animals grow visually as their stats grow; human NPCs are never scaled
- `BossMaxAnimalScaleMultiplier` - maximum uniform animal model scale, from 1–2; defaults to 1.50
- `NpcMultipliers` - per-prefab min/max speed, health, and outgoing-damage multiplier ranges. Supported NPCs without a more specific entry fall back through compatibility aliases and then `default`.

Compatibility aliases keep older configurations useful: `wolf2` uses `wolf`, `simpleshark` uses `shark`, `snake.entity` uses `snake`, current tunnel and underwater dwellers use their legacy scientist keys, and current Gen2 scientists use `scientist2` unless a more specific entry exists.

## Debug diagnostics

Run `/npc.debug on` or `npc.debug on` from the server console. Activation and reroll lines show applied speed, health, outgoing damage, disposition, adapter, and Apex status. Apex kill lines show kill count, compounding growth, updated stats, and visual size. Damage lines also show the current Apex kill/growth state. Human-player identities are not included in debug lines.

Damage output is player-combat-only and limited to one message per NPC every 0.5 seconds by default. Set `DebugPlayerCombatOnly` to `false` only when diagnosing NPC-versus-NPC interactions. Use `/npc.inspect` for an immediate, non-streaming view, and run `/npc.debug off` after testing.

## Staging collection

1. Begin with a staging-only dataset: run `/npc.telemetry reset confirm`, set `TelemetryEnabled` to `true`, then run `/npc.reloadconfig`.
2. Collect ordinary player-versus-NPC encounters under representative equipment and group sizes. Do not use verifier-generated or NPC-versus-NPC sessions as balance evidence.
3. Check common prefabs with `/npc.telemetry readiness 200` and rare prefabs with `/npc.telemetry readiness <prefab> 50`.
4. Run `/npc.telemetry export` before analysis or server maintenance. The command writes `RandomAI_Telemetry_Summary.csv` and `RandomAI_Telemetry_Matrix.csv` in `oxide/data` using invariant numeric formatting and stable row ordering.
5. Compare death/escape rate, death-only time-to-kill, and damage across populated roll cells before changing any range. Keep telemetry JSON and both CSV exports together so the analysis is reproducible.

## Offline analysis

After exporting telemetry, generate a validation and readiness report with PowerShell 7:

```powershell
pwsh ./tools/Analyze-RandomAITelemetry.ps1 `
  -DataDirectory ./server/oxide/data `
  -RarePrefab @("scientistnpc_heavy", "simpleshark") `
  -OutputPath ./TUNING-REPORT.md
```

The analyzer validates required columns, non-negative values, lifecycle totals, player-combat subsets, duplicate roll cells, and summary-to-matrix coverage. It calculates Wilson 95% confidence intervals, distinguishes common and rare sample targets, reports partial completed-encounter attribution after schema migration, and lists only roll cells that meet `-MinimumCellSamples` (default 10). Player-combat counts must reconcile exactly because they were introduced with roll cells. `READY FOR REVIEW` means the sample target was reached; it is deliberately not an automatic range-change recommendation.

## Notes

- Multipliers and disposition are rolled only when a real player first exchanges damage with that NPC, or when an authorized admin explicitly inspects/rerolls it. Later player interactions check a jittered eligibility deadline and a 5% reroll chance; there is no world-wide startup pass, spawn hook, or global aptitude sweep. Numeric changes preserve current health percentage.
- Apex status is materialized during that same first interaction/admin activation. A boss can gain an offscreen NPC kill only after it has already been tracked; kill handling never activates or scans unrelated ambient entities.
- Growth is compounded from the current aptitude base (1.20x, 1.44x, 1.728x, then capped at 2.00x with the defaults). A later aptitude reroll keeps the earned growth and applies it to the new base rolls.
- `fight-to-death` disables legacy health-triggered fleeing and low-health speed reduction while selected. Legacy and Gen2 NPCs that nevertheless enter a flee state are redirected to an attack state while a recent valid target exists.
- Snake hazards receive speed, health, and outgoing-damage aptitude rolls. Their engine controller has no flee/attack state machine, so behavior-state changes are reported as unsupported instead of being simulated.
- Existing ambient NPCs remain untouched after plugin load until a real player interaction or explicit admin inspection/reroll activates them.
- Telemetry is saved to `oxide/data/RandomAI_Telemetry.json` every five minutes, on server save/unload, and on request. A passive reroll is counted as a new aptitude-roll assignment (the persisted/CSV compatibility field remains named `spawns`) and future encounters are attributed to the new speed/health cell. Data remains aggregate-only—never player names, IDs, or raw encounter rows.
- Combat timing begins on the first effective damage, not when the NPC spawns. Inactivity closes a session as an escape, and later damage can begin another encounter for the same NPC.
- Recorded damage is capped at the victim's remaining health to prevent overkill from distorting results. Time-to-kill statistics include death encounters only; escapes, administrative removals, and reload-censored encounters are counted separately.
- Readiness counts only completed death or escape encounters involving a real player. NPC-only combat, administrative removals, and reload-censored sessions cannot make a family appear ready for tuning.
- CSV exports contain the same aggregate privacy shape as the telemetry JSON. They contain no player identity or raw encounter rows and are overwritten on each export.
- Upgrading telemetry data from schema 1 clears incompatible lifecycle measurements. Upgrading schema 2 data to schema 3 preserves its encounter aggregates while beginning the new speed-by-health performance cells fresh.
- The shipped ranges are compatibility defaults, not final balance recommendations. See [ROADMAP.md](ROADMAP.md) for the tuning plan.
