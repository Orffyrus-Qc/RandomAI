# Random AI

Applies randomized speed and health multipliers to Rust NPCs (scientists and animals) on spawn, with per-type configurable ranges, automatic reversal on unload, and admin commands to inspect/respawn/reload.

uMod listing: https://umod.org/plugins/0EKYme2KXv

## Features

- Randomizes movement speed and max health for scientist NPCs and animal NPCs on spawn
- Per-NPC-type multiplier ranges (default range plus tuned overrides for every scientist role and huntable animal)
- Horses, chickens, and snakes are never modified
- Reverts all modifications on plugin unload, restoring original speed and health
- Optional verbose debug logging
- All player-facing messages use the Lang API

## Permissions

This plugin uses the Oxide permission system.

- `randomai.npc.admin` - required for all commands below

## Commands

Chat commands use a `/` prefix. Console commands use the same names without `/`.

- `/npc.respawn` - kills all currently spawned, non-excluded NPCs so they respawn fresh with new random multipliers
- `/npc.reloadconfig` - reloads the configuration file; add `details` to also list every configured NPC type and its multiplier ranges
- `/npc.inspect` - chat only; look at an NPC within 10m to see its current speed/health multipliers and original values

## Configuration

```json
{
  "DebugMode": false,
  "LogLevel": "Warning",
  "NpcMultipliers": {
    "default": { "MinSpeedMultiplier": 0.8, "MaxSpeedMultiplier": 1.2, "MinHealthMultiplier": 0.8, "MaxHealthMultiplier": 1.2 },
    "scientistnpc_heavy": { "MinSpeedMultiplier": 0.6, "MaxSpeedMultiplier": 1.2, "MinHealthMultiplier": 0.9, "MaxHealthMultiplier": 1.4 },
    "wolf": { "MinSpeedMultiplier": 0.8, "MaxSpeedMultiplier": 2.2, "MinHealthMultiplier": 0.8, "MaxHealthMultiplier": 1.3 }
  }
}
```

- `DebugMode` - enable verbose console logging
- `LogLevel` - `Verbose`, `Warning`, or `Error`
- `NpcMultipliers` - per-prefab min/max speed and health multiplier ranges. Any NPC type not listed falls back to `default`. Every scientist role and huntable animal ships with a tuned default range out of the box.

## Notes

- Multipliers are rolled once per NPC on spawn and are not re-rolled while the NPC is alive.
