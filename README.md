# Random AI

Applies randomized speed and health multipliers to supported Rust scientist and animal NPCs. Random AI handles both legacy and current Gen2 movement controllers, keeps health percentage stable across reloads, restores tracked values on unload, and provides permission-protected administration commands.

uMod listing: https://umod.org/plugins/0EKYme2KXv

## Features

- Supports legacy `BaseNavigator`, current `RustNavMeshAgent`, and `SimpleShark` movement
- Recognizes current ScientistNPC, Scientist2, tunnel-dweller, underwater-dweller, and huntable-animal prefab names
- Explicitly excludes horses, chickens, snakes, tutorial NPCs, zombies, corpses, test NPCs, and Frankenstein pets
- Reverts tracked speed and max-health changes on unload while preserving each NPC's health percentage
- Migrates existing configuration by adding missing keys without replacing valid custom ranges
- Validates finite, positive ranges and rejects excessive speed (over 5x) or health (over 10x) values
- Provides opt-in aggregate balance telemetry, including exact 0.1x speed-by-health performance cells, without storing player identities or raw encounter logs
- Optional verbose debug logging
- All player-facing messages use the Lang API

## Permissions

This plugin uses the Oxide permission system.

- `randomai.npc.admin` - required for all commands below

## Commands

Chat commands use a `/` prefix. Console commands use the same names without `/`.

- `/npc.respawn` - removes all currently spawned supported NPCs; population spawners may replace them with newly randomized instances
- `/npc.reloadconfig` - reloads the configuration file; add `details` to also list every configured NPC type and its multiplier ranges
- `/npc.inspect` - chat only; look at an NPC within 10m to see its current speed/health multipliers and original values
- `/npc.telemetry status` - show whether collection is enabled, the inactivity timeout, and aggregate encounter counts
- `/npc.telemetry summary [prefab]` - show the ten largest prefab summaries or one exact prefab
- `/npc.telemetry matrix <prefab>` - show the busiest speed-by-health roll cells for one exact prefab
- `/npc.telemetry readiness [prefab] [target]` - compare player-combat samples with a target (default 200)
- `/npc.telemetry save` - immediately persist the aggregate dataset
- `/npc.telemetry reset confirm` - clear the aggregate dataset and begin fresh encounter tracking

## Configuration

```json
{
  "ConfigVersion": 4,
  "DebugMode": false,
  "LogLevel": "Warning",
  "TelemetryEnabled": false,
  "TelemetryEncounterTimeoutSeconds": 60.0,
  "NpcMultipliers": {
    "default": { "MinSpeedMultiplier": 0.8, "MaxSpeedMultiplier": 1.2, "MinHealthMultiplier": 0.8, "MaxHealthMultiplier": 1.2 },
    "scientistnpc_heavy": { "MinSpeedMultiplier": 0.6, "MaxSpeedMultiplier": 1.2, "MinHealthMultiplier": 0.9, "MaxHealthMultiplier": 1.4 },
    "wolf": { "MinSpeedMultiplier": 0.8, "MaxSpeedMultiplier": 2.2, "MinHealthMultiplier": 0.8, "MaxHealthMultiplier": 1.3 }
  }
}
```

- `DebugMode` - enable verbose console logging
- `LogLevel` - `Verbose`, `Warning`, or `Error`
- `TelemetryEnabled` - opt in to anonymous aggregate balance measurements; disabled by default
- `TelemetryEncounterTimeoutSeconds` - close an inactive combat encounter as an escape after 10–600 seconds; defaults to 60
- `NpcMultipliers` - per-prefab min/max speed and health multiplier ranges. Supported NPCs without a more specific entry fall back through compatibility aliases and then `default`.

Compatibility aliases keep older configurations useful: `wolf2` uses `wolf`, `simpleshark` uses `shark`, current tunnel and underwater dwellers use their legacy scientist keys, and current Gen2 scientists use `scientist2` unless a more specific entry exists.

## Notes

- Multipliers are rolled once per NPC on spawn and are not re-rolled while the NPC is alive.
- Existing NPCs are modified when the plugin is loaded after server startup.
- Telemetry is saved to `oxide/data/RandomAI_Telemetry.json` every five minutes, on server save/unload, and on request. It contains per-prefab totals and aggregate speed-by-health cells only—never player names, IDs, or raw encounter rows.
- Combat timing begins on the first effective damage, not when the NPC spawns. Inactivity closes a session as an escape, and later damage can begin another encounter for the same NPC.
- Recorded damage is capped at the victim's remaining health to prevent overkill from distorting results. Time-to-kill statistics include death encounters only; escapes, administrative removals, and reload-censored encounters are counted separately.
- Readiness counts only completed death or escape encounters involving a real player. NPC-only combat, administrative removals, and reload-censored sessions cannot make a family appear ready for tuning.
- Upgrading telemetry data from schema 1 clears incompatible lifecycle measurements. Upgrading schema 2 data to schema 3 preserves its encounter aggregates while beginning the new speed-by-health performance cells fresh.
- The shipped ranges are compatibility defaults, not final balance recommendations. See [ROADMAP.md](ROADMAP.md) for the tuning plan.
