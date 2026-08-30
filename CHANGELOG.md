# Changelog

## 1.13.0 — experimental Apex Evolution branch

- Added a configurable 7% Apex boss roll at first player interaction or explicit admin activation, without restoring startup scans, spawn hooks, or global sweeps.
- Added 20% compounding speed, health, and outgoing-damage growth for confirmed supported-animal, NPC, and human kills, capped at 2.00x the current aptitude base.
- Added uniform animal-only visual growth up to 1.50x, with original scale restoration on plugin unload; human NPC models are not scaled.
- Preserved earned boss growth across later aptitude rerolls and deferred telemetry roll-cell reassignment until active combat finishes.
- Expanded debug damage lines and `/npc.inspect` with Apex status, kill count, growth, and visual size.
- Migrated configuration to schema 7 with validated boss chance, per-kill growth, maximum growth, and maximum animal scale settings.

## 1.12.0 — 2026-08-30

- Replaced world-wide startup and spawn randomization with one-at-a-time activation when a real player exchanges damage with a supported NPC.
- Removed the global five-second aptitude sweep; later rerolls are evaluated only on eligible player interactions.
- Kept explicit admin inspection and reroll as intentional activation paths.
- Reduced idle-server work from hundreds of tracked ambient entities to only NPCs that players actually encounter.

## 1.11.1 — 2026-08-30

- Added chicken support through the existing `BaseNavigator` and legacy animal-brain adapters.
- Added the current `snake.entity` prefab with a dedicated `SnakeHazard.SlitherSpeed` adapter plus health and outgoing-damage aptitudes.
- Added conservative per-family defaults for chicken and snake, with `snake.entity` resolving to the readable `snake` configuration key.
- Kept tutorial chickens and non-entity snake assets excluded through exact supported-prefab matching.

## 1.11.0 — 2026-08-30

- Added configurable outgoing-damage multipliers to every NPC family and live damage diagnostics.
- Added staggered, probabilistic rerolls of speed, health, damage, and combat disposition, with health-percentage preservation and combat-safe numeric cooldowns.
- Added weighted neutral, flee, attack, and fight-to-the-death dispositions plus damage-driven combat decisions with a per-NPC cooldown.
- Added guarded legacy `AIState` and current Gen2 FSM adapters for flee, attack, and stop-flee transitions.
- Added fight-to-the-death handling that suppresses legacy low-health fleeing and redirects active flee states toward a recent valid target.
- Added `/npc.reroll` for an authorized, targeted out-of-combat reroll and expanded `/npc.inspect` with damage, disposition, adapter, and reroll count.
- Migrated configuration to schema 6 while preserving existing speed/health ranges and adding safe 0.8–1.2 damage defaults.
- Counted passive rerolls as new telemetry aptitude assignments while retaining the existing `spawns` persistence/CSV column for compatibility.

## 1.10.3 — 2026-08-30

- Expanded `DebugMode` with applied speed, current/max/original health, and sampled incoming/outgoing damage diagnostics.
- Added `npc.debug on|off|status` with persistent configuration updates and optional authorized-admin chat output.
- Added player-combat-only filtering and a validated per-NPC damage-message cooldown to prevent ambient combat log floods.
- Expanded `/npc.inspect` with applied speed, live health, and active encounter damage totals.

## 1.10.2 — 2026-08-30

- Added an offline PowerShell analyzer for exported summary and roll-cell CSV files.
- Added strict schema, numeric, lifecycle, subset, duplicate-cell, and summary/matrix validation.
- Added common/rare sample targets, Wilson 95% confidence intervals, cell-attribution coverage, and minimum cell-sample gating.
- Added deterministic regression tests covering complete, migrated-partial, invalid, and empty datasets.
- Clarified readiness output so player-involved NPC deaths and escapes cannot be mistaken for player deaths.

## 1.10.1 — 2026-08-30

- Added `npc.telemetry export` for deterministic, analysis-ready summary and speed-by-health matrix CSV files.
- Used invariant numeric formatting and stable prefab/cell ordering so exports can be compared across collection runs.
- Kept the CSV privacy shape aggregate-only, with no player identity or raw encounter rows.
- Added a staging collection protocol with explicit 200-sample common and 50-sample rare prefab targets.
- Corrected telemetry reset feedback so disabled collection is no longer described as active tracking.

## 1.10.0 — 2026-08-30

- Added per-prefab 0.1x speed-by-health performance cells that attribute outcomes, time-to-kill, and effective damage to the exact rolled multiplier buckets.
- Added player-combat encounter counters without storing player identity or raw encounter records.
- Added `npc.telemetry matrix <prefab>` for roll-cell inspection.
- Added `npc.telemetry readiness [prefab] [target]`, defaulting to 200 player-combat encounters per prefab.
- Excluded NPC-only combat, administrative removals, and reload-censored sessions from readiness progress.
- Migrated telemetry to data schema 3, preserving schema 2 aggregates while starting performance cells fresh.

## 1.9.1 — 2026-08-30

- Replaced NPC-lifetime telemetry with inactivity-bounded combat encounters that begin on first effective damage.
- Added escape/disengagement outcomes and support for multiple encounters per tracked NPC.
- Changed mean time-to-kill and duration histograms to use death encounters only.
- Added a validated `TelemetryEncounterTimeoutSeconds` setting (10–600 seconds, default 60) and migrated configuration to schema 4.
- Migrated aggregate data to schema 2 while preserving roll distributions and clearing incompatible lifecycle measurements.
- Kept administrative removals and plugin-reload interruptions separate from deaths, escapes, and time-to-kill.
- Excluded corpse entities from the broad Scientist2 compatibility rule.

## 1.9.0 — 2026-08-30

- Added disabled-by-default, anonymous aggregate balance telemetry.
- Added per-prefab roll and death-lifetime histograms, squared sums, outcome categories, and effective damage totals.
- Added five-minute, server-save, unload, and manual persistence to `RandomAI_Telemetry.json`.
- Added `npc.telemetry` status, summary, save, and confirmed-reset administration commands.
- Separated administrative and reload-censored samples from deaths and time-to-kill statistics.
- Capped recorded damage at remaining health so overkill cannot distort the dataset.
- Skipped already-dead combat entities during late-load processing.
- Migrated configuration to schema 3 with telemetry disabled by default.

## 1.8.0 — 2026-08-30

- Added current Scientist2, wolf2, tiger, panther, crocodile, and SimpleShark compatibility.
- Added explicit supported and excluded prefab policies.
- Added legacy-to-current configuration aliases.
- Added non-destructive configuration schema migration and range validation.
- Fixed dedicated-console command signatures and player-console permission checks.
- Added late-load application, stale-entry cleanup, and deferred spawn processing.
- Restored all supported movement fields and max health on unload.
- Preserved health percentage when applying, reloading, and unloading the plugin.
- Added versioned language keys for messages whose argument formats changed.
