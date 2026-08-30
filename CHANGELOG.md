# Changelog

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
