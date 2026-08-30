# Random AI roadmap

The plugin now has a current-Rust compatibility foundation. The next work should be driven by measured encounters rather than widening ranges by feel.

## Milestone 1 — compatibility and safety (completed in 1.8.0)

- Support legacy, Gen2, and SimpleShark movement controllers.
- Replace the legacy `BaseNpc` gate with an explicit supported-prefab policy.
- Map current prefab names to existing configuration keys.
- Separate chat and console command handlers and enforce permissions for player-console calls.
- Preserve custom configuration during schema migration and validate multiplier ranges.
- Apply to existing NPCs on late load, clean stale tracking, restore values on unload, and preserve health percentage.
- Verify compile, load, persistence, exclusions, commands, and unload restoration on a current dedicated server.

## Milestone 2 — measured balance tuning (in progress)

- Completed in 1.9.0: opt-in aggregate telemetry for prefab, rolled multipliers, effective damage dealt/taken, killer category, and outcomes. No player identity or raw encounter records are stored.
- Completed in 1.9.1: inactivity-bounded combat sessions, escape rate, combat-start time-to-kill, repeated encounters per NPC, and separate admin/reload interruptions.
- Completed in 1.9.1: multiplier and time-to-kill histograms, periodic persistence, summaries, confirmed-reset tooling, and schema migration for incompatible lifecycle measurements.
- Completed in 1.10.0: exact speed-by-health roll attribution, player-combat-only sample counts, matrix inspection, readiness targets, and privacy-preserving telemetry schema 3 migration.
- Completed in 1.10.1: deterministic aggregate and roll-cell CSV exports plus a reproducible staging collection protocol.
- Completed in 1.10.2: an offline validator/analyzer with uncertainty intervals, migration-aware matrix coverage, readiness gating, deterministic regression tests, and unambiguous outcome labels.
- Completed in 1.10.3: bounded live diagnostics for applied speed, live health, sampled damage, admin chat output, and richer targeted inspection.
- Completed in 1.11.0: evolving speed/health/damage aptitudes, weighted combat dispositions, legacy and Gen2 state switching, low-health fight-to-the-death behavior, and targeted manual rerolls.
- Completed in 1.11.1: explicit chicken support and a dedicated current-snake hazard movement adapter, with conservative family defaults.
- Completed in 1.12.0: interaction-driven, one-at-a-time NPC activation and reroll evaluation with no ambient-world startup scan or aptitude sweep.
- Enable telemetry on a staging server and collect at least 200 player-combat encounters per common NPC family and 50 per rare/boss family. Use `/npc.telemetry readiness 200` for common families and `/npc.telemetry readiness <prefab> 50` for rare families.
- Define target difficulty bands for wildlife, ordinary scientists, heavy scientists, and aquatic threats.
- Recenter the legacy ranges using median time-to-kill, escape rate, and damage received; review the aggressive wolf/panther/tiger speed caps first.
- Publish the dataset summary and rationale before changing defaults.

Exit criterion: no family has an unexplained extreme tail, and its median encounter metrics stay inside its target band.

## Experimental branch — Apex Evolution (1.13.0)

- Implement the interaction-driven 7% Apex roll with no ambient activation work.
- Grow tracked bosses by 20% after confirmed supported-animal, NPC, or human kills, with a 2.00x cap.
- Grow animal models uniformly with earned power, capped at 1.50x; leave human NPC scale unchanged.
- Expose Apex status, kills, growth, size, and damage through bounded debug output and targeted inspection.
- Verify source invariants, current-server compilation, load/unload restoration, kill attribution, growth caps, and animal collision/navigation behavior on staging.

Exit criterion: Apex growth remains bounded and attributable, model scaling causes no observed navigation/collision regressions, and idle server work stays equivalent to 1.12.0.

## Milestone 3 — better randomization

- Completed in 1.11.0: probabilistic lifetime rerolls with staggered scheduling and combat-safe numeric changes.
- Completed in 1.11.0: weighted neutral/flee/attack/fight-to-the-death dispositions that remain compatible with range-only configurations.
- Replace independent uniform rolls with configurable distributions or named presets.
- Add an optional encounter-budget mode that prevents speed and health from both rolling at their maximum.
- Add weighted archetypes such as agile/fragile, standard, and slow/tank.
- Provide per-family hard caps and a migration path that keeps existing range-only configs valid.

Exit criterion: generated NPCs are varied but bounded, explainable through `/npc.inspect`, and backward compatible.

## Milestone 4 — release engineering

- Extract classification, alias resolution, validation, and roll selection into testable helpers.
- Add automated tests for configuration migration, exclusions, aliases, bounds, and deterministic seeded rolls.
- Add a current-prefab smoke test to the release checklist and rerun it after Rust protocol updates.
- Document upgrade and rollback procedures, then publish a release candidate before updating the public listing.

Exit criterion: a clean server install and a 1.7.x upgrade both pass the automated and live smoke-test matrices.
