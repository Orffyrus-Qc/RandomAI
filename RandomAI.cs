using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Random AI", "Orffyrus", "1.10.2")]
    [Description("Applies configurable speed and health variation to supported Rust scientist and animal NPCs, including current Gen2 AI controllers.")]
    public class RandomAI : RustPlugin
    {
        private const string AdminPermission = "randomai.npc.admin";
        private const int CurrentConfigVersion = 4;
        private const int CurrentTelemetryDataVersion = 3;
        private const string TelemetryDataFileName = "RandomAI_Telemetry";
        private const string TelemetrySummaryCsvFileName = "RandomAI_Telemetry_Summary.csv";
        private const string TelemetryMatrixCsvFileName = "RandomAI_Telemetry_Matrix.csv";
        private const float TelemetrySaveIntervalSeconds = 300f;
        private const float TelemetrySweepIntervalSeconds = 5f;
        private const float DefaultTelemetryEncounterTimeoutSeconds = 60f;
        private const float MaxAllowedSpeedMultiplier = 5f;
        private const float MaxAllowedHealthMultiplier = 10f;

        private static readonly string[] Gen2SpeedFields =
        {
            "sneakSpeed",
            "walkSpeed",
            "jogSpeed",
            "runSpeed",
            "sprintSpeed",
            "fullSprintSpeed",
            "swimSpeed",
            "swimSprintSpeed"
        };

        private static readonly string[] SharkSpeedFields =
        {
            "minSpeed",
            "maxSpeed",
            "currentSpeed"
        };

        private static readonly HashSet<string> SupportedAnimals = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "bear",
            "polarbear",
            "boar",
            "stag",
            "wolf",
            "wolf2",
            "tiger",
            "panther",
            "crocodile",
            "shark",
            "simpleshark"
        };

        private static readonly string[] ExcludedNameFragments =
        {
            "horse",
            "chicken",
            "snake",
            "tutorial",
            "zombie",
            "corpse",
            "bottest",
            "npcplayertest",
            "frankenstein"
        };

        private ConfigData configData;
        private readonly Dictionary<NetworkableId, NpcModifiers> npcModifiers = new Dictionary<NetworkableId, NpcModifiers>();
        private readonly Dictionary<NetworkableId, TelemetryEncounter> activeTelemetry = new Dictionary<NetworkableId, TelemetryEncounter>();
        private readonly HashSet<NetworkableId> administrativeRemovals = new HashSet<NetworkableId>();
        private TelemetryData telemetryData;

        public class NpcModifiers
        {
            public float SpeedMultiplier { get; set; } = 1f;
            public float HealthMultiplier { get; set; } = 1f;
            public float OriginalMaxHealth { get; set; }
            public float OriginalPrimarySpeed { get; set; }
            public string SpeedAdapter { get; set; } = "none";
            public Dictionary<string, float> OriginalSpeedValues { get; set; } = new Dictionary<string, float>();
        }

        public class NpcSettings
        {
            public float MinSpeedMultiplier { get; set; } = 0.8f;
            public float MaxSpeedMultiplier { get; set; } = 1.2f;
            public float MinHealthMultiplier { get; set; } = 0.8f;
            public float MaxHealthMultiplier { get; set; } = 1.2f;
        }

        public class ConfigData
        {
            public int ConfigVersion { get; set; } = CurrentConfigVersion;
            public bool DebugMode { get; set; }
            public string LogLevel { get; set; } = "Warning";
            public bool TelemetryEnabled { get; set; }
            public float TelemetryEncounterTimeoutSeconds { get; set; } = DefaultTelemetryEncounterTimeoutSeconds;
            public Dictionary<string, NpcSettings> NpcMultipliers { get; set; } = new Dictionary<string, NpcSettings>();
        }

        public class TelemetryData
        {
            public int DataVersion { get; set; } = CurrentTelemetryDataVersion;
            public string StartedUtc { get; set; } = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            public string LastSavedUtc { get; set; }
            public Dictionary<string, TelemetryAggregate> Npcs { get; set; } = new Dictionary<string, TelemetryAggregate>();
        }

        public class TelemetryAggregate
        {
            public long Spawns { get; set; }
            public long CompletedSamples { get; set; }
            public long PlayerCombatEncounters { get; set; }
            public long PlayerInvolvedDeaths { get; set; }
            public long PlayerInvolvedEscapes { get; set; }
            public long Deaths { get; set; }
            public long TimedDeaths { get; set; }
            public long PlayerKills { get; set; }
            public long NpcKills { get; set; }
            public long EnvironmentalDeaths { get; set; }
            public long EscapedEncounters { get; set; }
            public long AdministrativeRemovals { get; set; }
            public long CensoredSamples { get; set; }
            public double TotalTimeToKillSeconds { get; set; }
            public double TotalDamageReceived { get; set; }
            public double TotalDamageDealt { get; set; }
            public double SumSpeedMultiplier { get; set; }
            public double SumSpeedMultiplierSquared { get; set; }
            public double SumHealthMultiplier { get; set; }
            public double SumHealthMultiplierSquared { get; set; }
            public Dictionary<string, long> SpeedBuckets { get; set; } = new Dictionary<string, long>();
            public Dictionary<string, long> HealthBuckets { get; set; } = new Dictionary<string, long>();
            public Dictionary<string, long> TimeToKillBuckets { get; set; } = new Dictionary<string, long>();
            public Dictionary<string, TelemetryPerformanceCell> PerformanceCells { get; set; } = new Dictionary<string, TelemetryPerformanceCell>();
        }

        public class TelemetryPerformanceCell
        {
            public string SpeedBucket { get; set; }
            public string HealthBucket { get; set; }
            public long Spawns { get; set; }
            public long CompletedEncounters { get; set; }
            public long PlayerCombatEncounters { get; set; }
            public long PlayerInvolvedDeaths { get; set; }
            public long PlayerInvolvedEscapes { get; set; }
            public long Deaths { get; set; }
            public long PlayerKills { get; set; }
            public long NpcKills { get; set; }
            public long EnvironmentalDeaths { get; set; }
            public long EscapedEncounters { get; set; }
            public long AdministrativeRemovals { get; set; }
            public long CensoredSamples { get; set; }
            public long TimedDeaths { get; set; }
            public double TotalTimeToKillSeconds { get; set; }
            public double TotalDamageReceived { get; set; }
            public double TotalDamageDealt { get; set; }
        }

        private class TelemetryEncounter
        {
            public string PrefabName { get; set; }
            public string SpeedBucket { get; set; }
            public string HealthBucket { get; set; }
            public bool InCombat { get; set; }
            public bool PlayerInvolved { get; set; }
            public float CombatStartedAt { get; set; }
            public float LastCombatAt { get; set; }
            public double DamageReceived { get; set; }
            public double DamageDealt { get; set; }
        }

        protected override void LoadDefaultConfig()
        {
            PrintWarning("Creating a new configuration file for RandomAI...");
            configData = CreateDefaultConfig();
            Config.WriteObject(configData, true);
        }

        protected override void LoadDefaultMessages()
        {
            lang.RegisterMessages(new Dictionary<string, string>
            {
                ["NoPermission"] = "You do not have permission to use this command.",
                ["PlayerOnly"] = "This command can only be used in-game by a player.",
                ["RespawnSuccessV2"] = "Removed {0} supported NPCs. Population spawners may replace them with new randomized instances.",
                ["RespawnFailed"] = "Failed to remove supported NPCs: {0}",
                ["ConfigReloaded"] = "RandomAI config reloaded!",
                ["ConfigReloadedDetailsHeader"] = "\nLoaded NPC Types:\n",
                ["ConfigReloadedDetailsLine"] = "- {0}: Speed [{1:F2}-{2:F2}], Health [{3:F2}-{4:F2}]\n",
                ["ReloadConfigFailed"] = "Failed to reload config: {0}",
                ["NpcInspectInfoV2"] = "NPC {0} (ID: {1})\nSpeed: {2:F2}x via {3} (Original reference: {4:F2})\nHealth: {5:F2}x (Original Max: {6:F2})",
                ["NpcNotFound"] = "No NPC found or no modifiers applied.",
                ["NoNpcInRange"] = "No NPC found within 10 units.",
                ["InspectFailed"] = "Failed to inspect NPC: {0}",
                ["TelemetryStatusV2"] = "Telemetry is {0} ({1:F0}s inactivity timeout). Tracked NPCs: {2}; active encounters: {3}; prefab groups: {4}; recorded spawns: {5}; completed encounters: {6}.",
                ["TelemetrySummaryHeaderV2"] = "RandomAI encounter telemetry summary ({0} prefab groups):",
                ["TelemetrySummaryLineV3"] = "{0}: spawns {1}, encounters {2}, player-combat {3}, deaths {4} (player {5}, NPC {6}, environment {7}), escaped {8}, admin/censored {9}/{10}, mean TTK {11:F1}s, mean speed {12:F2}x, mean health {13:F2}x, damage in/out {14:F1}/{15:F1}",
                ["TelemetryNoDataV1"] = "No telemetry data is available for '{0}'.",
                ["TelemetrySavedV1"] = "RandomAI telemetry saved.",
                ["TelemetryResetPromptV1"] = "Use 'npc.telemetry reset confirm' to clear all aggregate telemetry data.",
                ["TelemetryResetEnabledV1"] = "RandomAI aggregate telemetry was reset; active supported NPCs now begin fresh encounter tracking.",
                ["TelemetryResetDisabledV1"] = "RandomAI aggregate telemetry was reset; encounter tracking remains disabled.",
                ["TelemetryUsageV3"] = "Usage: npc.telemetry [status|summary [prefab]|matrix <prefab>|readiness [prefab] [target]|export|save|reset confirm]",
                ["TelemetryMatrixUsageV1"] = "Usage: npc.telemetry matrix <prefab>",
                ["TelemetryMatrixHeaderV1"] = "RandomAI speed x health matrix for {0} ({1} cells; showing {2}):",
                ["TelemetryMatrixLineV1"] = "speed {0}x / health {1}x: spawns {2}, encounters {3}, player-combat {4}, deaths {5} (P/N/E {6}/{7}/{8}), escaped {9}, admin/censored {10}/{11}, mean TTK {12:F1}s, damage in/out {13:F1}/{14:F1}",
                ["TelemetryMatrixNoDataV1"] = "No speed x health performance cells are available for '{0}'.",
                ["TelemetryReadinessHeaderV1"] = "RandomAI tuning readiness (target {0} player-combat encounters per prefab):",
                ["TelemetryReadinessLineV2"] = "{0}: player-combat {1}/{2} ({3:F0}%), NPC deaths with player involvement {4}, NPC escapes with player involvement {5}, populated roll cells {6}.",
                ["TelemetryReadinessTargetV1"] = "Readiness target must be an integer from 1 to 100000.",
                ["TelemetryExportedV1"] = "RandomAI telemetry exported to oxide/data/{0} and oxide/data/{1}.",
                ["TelemetryExportFailedV1"] = "Could not export RandomAI telemetry: {0}",
                ["TelemetryConfigStateV2"] = "Telemetry collection: {0} ({1:F0}s inactivity timeout)."
            }, this);
        }

        private void Init()
        {
            LoadConfigData(true);
            LoadTelemetryData();
            permission.RegisterPermission(AdminPermission, this);
            timer.Every(TelemetrySaveIntervalSeconds, () =>
            {
                if (configData != null && configData.TelemetryEnabled)
                {
                    SaveTelemetryData();
                }
            });
            timer.Every(TelemetrySweepIntervalSeconds, FinalizeInactiveTelemetryEncounters);
            Log("Plugin initialized successfully.", "Verbose");
        }

        private void OnServerInitialized()
        {
            timer.Once(0.25f, () =>
            {
                foreach (BaseEntity entity in BaseNetworkable.serverEntities.OfType<BaseEntity>().ToList())
                {
                    TryApplyModifiers(entity);
                }
            });
        }

        private void OnEntitySpawned(BaseEntity entity)
        {
            if (entity == null || entity.net == null)
            {
                return;
            }

            timer.Once(0.1f, () => TryApplyModifiers(entity));
        }

        private void OnEntityKill(BaseCombatEntity entity)
        {
            if (entity == null || entity.net == null)
            {
                return;
            }

            NetworkableId id = entity.net.ID;
            bool administrative = administrativeRemovals.Remove(id);
            if (activeTelemetry.ContainsKey(id))
            {
                EndTelemetryTracking(id, administrative ? "administrative" : "censored", null);
            }

            if (npcModifiers.Remove(id))
            {
                Log($"NPC {entity.ShortPrefabName} (ID: {entity.net.ID}) killed; removed from modifier tracking.", "Verbose");
            }
        }

        private void OnEntityDeath(BaseCombatEntity entity, HitInfo info)
        {
            if (entity == null || entity.net == null)
            {
                return;
            }

            NetworkableId id = entity.net.ID;
            bool administrative = administrativeRemovals.Remove(id);
            EndTelemetryTracking(id, administrative ? "administrative" : "death", info);
        }

        private void OnEntityTakeDamage(BaseCombatEntity entity, HitInfo info)
        {
            if (configData == null || !configData.TelemetryEnabled || info == null)
            {
                return;
            }

            float damage = info.damageTypes.Total();
            if (!IsFinitePositive(damage))
            {
                return;
            }

            float effectiveDamage = entity == null
                ? damage
                : Mathf.Min(damage, Mathf.Max(0f, entity.Health()));
            if (!IsFinitePositive(effectiveDamage))
            {
                return;
            }

            BaseEntity attacker = info.Initiator as BaseEntity;
            BasePlayer attackingPlayer = attacker as BasePlayer;
            bool attackerIsPlayer = attackingPlayer != null && !attackingPlayer.IsNpc;

            TelemetryEncounter victimEncounter;
            if (entity != null && entity.net != null && activeTelemetry.TryGetValue(entity.net.ID, out victimEncounter))
            {
                MarkTelemetryCombat(victimEncounter);
                victimEncounter.PlayerInvolved |= attackerIsPlayer;
                victimEncounter.DamageReceived += effectiveDamage;
            }

            BasePlayer victimPlayer = entity as BasePlayer;
            bool victimIsPlayer = victimPlayer != null && !victimPlayer.IsNpc;
            TelemetryEncounter attackerEncounter;
            if (attacker != null && attacker.net != null && activeTelemetry.TryGetValue(attacker.net.ID, out attackerEncounter))
            {
                MarkTelemetryCombat(attackerEncounter);
                attackerEncounter.PlayerInvolved |= victimIsPlayer;
                attackerEncounter.DamageDealt += effectiveDamage;
            }
        }

        private void OnServerSave()
        {
            List<NetworkableId> staleIds = npcModifiers.Keys
                .Where(id => BaseNetworkable.serverEntities.Find(id) == null)
                .ToList();

            foreach (NetworkableId id in staleIds)
            {
                npcModifiers.Remove(id);
            }

            if (staleIds.Count > 0)
            {
                Log($"Cleaned up {staleIds.Count} stale NPC entries.", "Verbose");
            }

            if (configData != null && configData.TelemetryEnabled)
            {
                SaveTelemetryData();
            }
        }

        private void Unload()
        {
            foreach (NetworkableId id in activeTelemetry.Keys.ToList())
            {
                EndTelemetryTracking(id, "censored", null);
            }
            SaveTelemetryData();

            foreach (KeyValuePair<NetworkableId, NpcModifiers> pair in npcModifiers.ToList())
            {
                BaseEntity entity = BaseNetworkable.serverEntities.Find(pair.Key) as BaseEntity;
                if (entity == null || entity.IsDestroyed)
                {
                    npcModifiers.Remove(pair.Key);
                    continue;
                }

                RestoreSpeed(entity, pair.Value);

                BaseCombatEntity combatEntity = entity as BaseCombatEntity;
                if (combatEntity != null && pair.Value.OriginalMaxHealth > 0f)
                {
                    float modifiedMaxHealth = combatEntity._maxHealth;
                    float healthRatio = modifiedMaxHealth > 0f
                        ? Mathf.Clamp01(combatEntity.Health() / modifiedMaxHealth)
                        : 1f;
                    combatEntity.SetMaxHealth(pair.Value.OriginalMaxHealth);
                    combatEntity.SetHealth(pair.Value.OriginalMaxHealth * healthRatio);
                    combatEntity.SendNetworkUpdate();
                    Log($"Restored health for NPC {entity.ShortPrefabName} (ID: {pair.Key}) to max {pair.Value.OriginalMaxHealth:F2}.", "Verbose");
                }

                npcModifiers.Remove(pair.Key);
            }

            Log("RandomAI unloaded; all tracked NPC modifiers were restored.", "Verbose");
        }

        private void TryApplyModifiers(BaseEntity entity)
        {
            if (entity == null || entity.IsDestroyed || entity.net == null || configData == null)
            {
                return;
            }

            if (npcModifiers.ContainsKey(entity.net.ID))
            {
                return;
            }

            string shortName = NormalizePrefabName(entity.ShortPrefabName);
            if (!IsSupportedTarget(shortName))
            {
                return;
            }

            BaseCombatEntity combatEntity = entity as BaseCombatEntity;
            if (combatEntity == null)
            {
                Log($"Supported prefab {shortName} is not a BaseCombatEntity; no modifiers applied.", "Warning");
                return;
            }

            if (combatEntity.IsDead())
            {
                return;
            }

            NpcSettings settings;
            string configKey;
            if (!TryResolveSettings(shortName, out settings, out configKey))
            {
                Log($"No usable configuration was found for supported NPC {shortName}.", "Warning");
                return;
            }

            var modifiers = new NpcModifiers
            {
                SpeedMultiplier = UnityEngine.Random.Range(settings.MinSpeedMultiplier, settings.MaxSpeedMultiplier),
                HealthMultiplier = UnityEngine.Random.Range(settings.MinHealthMultiplier, settings.MaxHealthMultiplier),
                OriginalMaxHealth = combatEntity._maxHealth
            };

            bool speedApplied = TryApplySpeed(entity, modifiers);
            if (!speedApplied)
            {
                modifiers.SpeedMultiplier = 1f;
                Log($"NPC {shortName} (ID: {entity.net.ID}) has no supported speed controller; health only was modified.", "Warning");
            }

            float originalHealthRatio = modifiers.OriginalMaxHealth > 0f
                ? Mathf.Clamp01(combatEntity.Health() / modifiers.OriginalMaxHealth)
                : 1f;
            float newMaxHealth = modifiers.OriginalMaxHealth * modifiers.HealthMultiplier;
            combatEntity.SetMaxHealth(newMaxHealth);
            combatEntity.SetHealth(newMaxHealth * originalHealthRatio);
            combatEntity.SendNetworkUpdate();

            npcModifiers[entity.net.ID] = modifiers;
            StartTelemetry(entity, modifiers);

            Log($"NPC {shortName} (config: {configKey}, ID: {entity.net.ID}) assigned speed {modifiers.SpeedMultiplier:F2} via {modifiers.SpeedAdapter}, health {modifiers.HealthMultiplier:F2}.", "Verbose");
        }

        private bool TryApplySpeed(BaseEntity entity, NpcModifiers modifiers)
        {
            BaseNavigator navigator = entity.GetComponent<BaseNavigator>();
            if (navigator != null && IsFinitePositive(navigator.Speed))
            {
                modifiers.SpeedAdapter = "BaseNavigator";
                modifiers.OriginalPrimarySpeed = navigator.Speed;
                modifiers.OriginalSpeedValues["Speed"] = navigator.Speed;
                navigator.Speed *= modifiers.SpeedMultiplier;
                return true;
            }

            Component gen2Agent = FindComponentByTypeName(entity, "RustNavMeshAgent");
            if (gen2Agent != null && CaptureAndScaleFields(gen2Agent, Gen2SpeedFields, modifiers))
            {
                modifiers.SpeedAdapter = "RustNavMeshAgent";
                modifiers.OriginalPrimarySpeed = GetPrimarySpeed(modifiers.OriginalSpeedValues, "runSpeed", "jogSpeed", "walkSpeed");
                return true;
            }

            if (string.Equals(entity.GetType().Name, "SimpleShark", StringComparison.OrdinalIgnoreCase)
                && CaptureAndScaleFields(entity, SharkSpeedFields, modifiers))
            {
                modifiers.SpeedAdapter = "SimpleShark";
                modifiers.OriginalPrimarySpeed = GetPrimarySpeed(modifiers.OriginalSpeedValues, "maxSpeed", "minSpeed", "currentSpeed");
                return true;
            }

            return false;
        }

        private void RestoreSpeed(BaseEntity entity, NpcModifiers modifiers)
        {
            if (modifiers.SpeedAdapter == "none")
            {
                return;
            }

            if (modifiers.SpeedAdapter == "BaseNavigator")
            {
                BaseNavigator navigator = entity.GetComponent<BaseNavigator>();
                float originalSpeed;
                if (navigator != null && modifiers.OriginalSpeedValues.TryGetValue("Speed", out originalSpeed))
                {
                    navigator.Speed = originalSpeed;
                }

                return;
            }

            object component = modifiers.SpeedAdapter == "SimpleShark"
                ? entity
                : FindComponentByTypeName(entity, modifiers.SpeedAdapter);

            if (component == null)
            {
                Log($"Could not restore {modifiers.SpeedAdapter} speed fields for {entity.ShortPrefabName}.", "Warning");
                return;
            }

            Type componentType = component.GetType();
            foreach (KeyValuePair<string, float> pair in modifiers.OriginalSpeedValues)
            {
                FieldInfo field = componentType.GetField(pair.Key, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field != null && field.FieldType == typeof(float))
                {
                    field.SetValue(component, pair.Value);
                }
            }
        }

        private bool CaptureAndScaleFields(object component, IEnumerable<string> fieldNames, NpcModifiers modifiers)
        {
            Type componentType = component.GetType();
            int scaledFields = 0;

            foreach (string fieldName in fieldNames)
            {
                FieldInfo field = componentType.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field == null || field.FieldType != typeof(float))
                {
                    continue;
                }

                float originalValue = (float)field.GetValue(component);
                if (!IsFinitePositive(originalValue))
                {
                    continue;
                }

                modifiers.OriginalSpeedValues[fieldName] = originalValue;
                field.SetValue(component, originalValue * modifiers.SpeedMultiplier);
                scaledFields++;
            }

            return scaledFields > 0;
        }

        private Component FindComponentByTypeName(BaseEntity entity, string typeName)
        {
            return entity.GetComponents<Component>()
                .FirstOrDefault(component => component != null
                    && string.Equals(component.GetType().Name, typeName, StringComparison.OrdinalIgnoreCase));
        }

        private float GetPrimarySpeed(Dictionary<string, float> values, params string[] preferredFields)
        {
            foreach (string fieldName in preferredFields)
            {
                float value;
                if (values.TryGetValue(fieldName, out value))
                {
                    return value;
                }
            }

            return values.Count > 0 ? values.First().Value : 0f;
        }

        private void LoadTelemetryData()
        {
            try
            {
                telemetryData = Oxide.Core.Interface.Oxide.DataFileSystem.ReadObject<TelemetryData>(TelemetryDataFileName);
            }
            catch (Exception ex)
            {
                PrintError($"Could not read aggregate telemetry; starting a new in-memory dataset: {ex.Message}");
                telemetryData = CreateTelemetryData();
            }

            NormalizeTelemetryData();
        }

        private TelemetryData CreateTelemetryData()
        {
            return new TelemetryData
            {
                DataVersion = CurrentTelemetryDataVersion,
                StartedUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                Npcs = new Dictionary<string, TelemetryAggregate>()
            };
        }

        private void NormalizeTelemetryData()
        {
            if (telemetryData == null)
            {
                telemetryData = CreateTelemetryData();
            }

            int previousVersion = telemetryData.DataVersion;
            telemetryData.DataVersion = CurrentTelemetryDataVersion;
            if (string.IsNullOrWhiteSpace(telemetryData.StartedUtc))
            {
                telemetryData.StartedUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            }

            if (telemetryData.Npcs == null)
            {
                telemetryData.Npcs = new Dictionary<string, TelemetryAggregate>();
            }

            foreach (string key in telemetryData.Npcs.Keys.ToList())
            {
                if (string.IsNullOrWhiteSpace(key) || telemetryData.Npcs[key] == null)
                {
                    telemetryData.Npcs.Remove(key);
                    continue;
                }

                TelemetryAggregate aggregate = telemetryData.Npcs[key];
                if (previousVersion < 2)
                {
                    MigrateTelemetryAggregateToV2(aggregate);
                }

                EnsureTelemetryCollections(aggregate);
            }

            if (previousVersion > 0 && previousVersion < CurrentTelemetryDataVersion)
            {
                if (previousVersion < 2)
                {
                    PrintWarning("Migrated telemetry to schema v3. Legacy lifecycle measurements were cleared; speed x health performance cells begin fresh.");
                }
                else
                {
                    PrintWarning("Migrated telemetry to schema v3. Existing aggregate encounter data was preserved; speed x health performance cells begin fresh.");
                }
                SaveTelemetryData();
            }
        }

        private void MigrateTelemetryAggregateToV2(TelemetryAggregate aggregate)
        {
            aggregate.CompletedSamples = 0;
            aggregate.PlayerCombatEncounters = 0;
            aggregate.PlayerInvolvedDeaths = 0;
            aggregate.PlayerInvolvedEscapes = 0;
            aggregate.Deaths = 0;
            aggregate.TimedDeaths = 0;
            aggregate.PlayerKills = 0;
            aggregate.NpcKills = 0;
            aggregate.EnvironmentalDeaths = 0;
            aggregate.EscapedEncounters = 0;
            aggregate.AdministrativeRemovals = 0;
            aggregate.CensoredSamples = 0;
            aggregate.TotalTimeToKillSeconds = 0d;
            aggregate.TotalDamageReceived = 0d;
            aggregate.TotalDamageDealt = 0d;
            aggregate.TimeToKillBuckets = new Dictionary<string, long>();
        }

        private void EnsureTelemetryCollections(TelemetryAggregate aggregate)
        {
            if (aggregate.SpeedBuckets == null)
            {
                aggregate.SpeedBuckets = new Dictionary<string, long>();
            }

            if (aggregate.HealthBuckets == null)
            {
                aggregate.HealthBuckets = new Dictionary<string, long>();
            }

            if (aggregate.TimeToKillBuckets == null)
            {
                aggregate.TimeToKillBuckets = new Dictionary<string, long>();
            }

            if (aggregate.PerformanceCells == null)
            {
                aggregate.PerformanceCells = new Dictionary<string, TelemetryPerformanceCell>();
            }

            foreach (string key in aggregate.PerformanceCells.Keys.ToList())
            {
                if (string.IsNullOrWhiteSpace(key) || aggregate.PerformanceCells[key] == null)
                {
                    aggregate.PerformanceCells.Remove(key);
                }
            }
        }

        private TelemetryAggregate GetTelemetryAggregate(string prefabName)
        {
            NormalizeTelemetryData();
            TelemetryAggregate aggregate;
            if (!telemetryData.Npcs.TryGetValue(prefabName, out aggregate) || aggregate == null)
            {
                aggregate = new TelemetryAggregate();
                telemetryData.Npcs[prefabName] = aggregate;
            }

            EnsureTelemetryCollections(aggregate);
            return aggregate;
        }

        private TelemetryPerformanceCell GetTelemetryPerformanceCell(
            TelemetryAggregate aggregate,
            string speedBucket,
            string healthBucket)
        {
            EnsureTelemetryCollections(aggregate);
            string key = $"{speedBucket}|{healthBucket}";
            TelemetryPerformanceCell cell;
            if (!aggregate.PerformanceCells.TryGetValue(key, out cell) || cell == null)
            {
                cell = new TelemetryPerformanceCell
                {
                    SpeedBucket = speedBucket,
                    HealthBucket = healthBucket
                };
                aggregate.PerformanceCells[key] = cell;
            }

            return cell;
        }

        private void StartTelemetry(BaseEntity entity, NpcModifiers modifiers)
        {
            if (configData == null || !configData.TelemetryEnabled || entity == null || entity.net == null
                || modifiers == null || activeTelemetry.ContainsKey(entity.net.ID))
            {
                return;
            }

            string prefabName = NormalizePrefabName(entity.ShortPrefabName);
            TelemetryAggregate aggregate = GetTelemetryAggregate(prefabName);
            string speedBucket = GetMultiplierBucket(modifiers.SpeedMultiplier);
            string healthBucket = GetMultiplierBucket(modifiers.HealthMultiplier);
            aggregate.Spawns++;
            aggregate.SumSpeedMultiplier += modifiers.SpeedMultiplier;
            aggregate.SumSpeedMultiplierSquared += modifiers.SpeedMultiplier * modifiers.SpeedMultiplier;
            aggregate.SumHealthMultiplier += modifiers.HealthMultiplier;
            aggregate.SumHealthMultiplierSquared += modifiers.HealthMultiplier * modifiers.HealthMultiplier;
            IncrementBucket(aggregate.SpeedBuckets, speedBucket);
            IncrementBucket(aggregate.HealthBuckets, healthBucket);

            TelemetryPerformanceCell cell = GetTelemetryPerformanceCell(aggregate, speedBucket, healthBucket);
            cell.Spawns++;

            activeTelemetry[entity.net.ID] = new TelemetryEncounter
            {
                PrefabName = prefabName,
                SpeedBucket = speedBucket,
                HealthBucket = healthBucket
            };
        }

        private void StartTelemetryForTrackedEntities()
        {
            foreach (KeyValuePair<NetworkableId, NpcModifiers> pair in npcModifiers.ToList())
            {
                BaseEntity entity = BaseNetworkable.serverEntities.Find(pair.Key) as BaseEntity;
                if (entity != null && !entity.IsDestroyed)
                {
                    StartTelemetry(entity, pair.Value);
                }
            }
        }

        private void MarkTelemetryCombat(TelemetryEncounter encounter)
        {
            float now = Time.realtimeSinceStartup;
            if (!encounter.InCombat)
            {
                encounter.InCombat = true;
                encounter.CombatStartedAt = now;
                encounter.DamageReceived = 0d;
                encounter.DamageDealt = 0d;
            }

            encounter.LastCombatAt = now;
        }

        private void FinalizeInactiveTelemetryEncounters()
        {
            if (configData == null || !configData.TelemetryEnabled)
            {
                return;
            }

            float now = Time.realtimeSinceStartup;
            float timeout = configData.TelemetryEncounterTimeoutSeconds;
            foreach (TelemetryEncounter encounter in activeTelemetry.Values.ToList())
            {
                if (encounter.InCombat && now - encounter.LastCombatAt >= timeout)
                {
                    FinalizeTelemetrySession(encounter, "escaped", null);
                }
            }
        }

        private void EndTelemetryTracking(NetworkableId id, string outcome, HitInfo hitInfo)
        {
            TelemetryEncounter encounter;
            if (!activeTelemetry.TryGetValue(id, out encounter))
            {
                return;
            }

            if (encounter.InCombat)
            {
                FinalizeTelemetrySession(encounter, outcome, hitInfo);
            }

            activeTelemetry.Remove(id);
        }

        private void FinalizeTelemetrySession(TelemetryEncounter encounter, string outcome, HitInfo hitInfo)
        {
            TelemetryAggregate aggregate = GetTelemetryAggregate(encounter.PrefabName);
            TelemetryPerformanceCell cell = GetTelemetryPerformanceCell(
                aggregate,
                encounter.SpeedBucket,
                encounter.HealthBucket);
            float duration = Mathf.Max(0f, Time.realtimeSinceStartup - encounter.CombatStartedAt);
            aggregate.CompletedSamples++;
            aggregate.TotalDamageReceived += encounter.DamageReceived;
            aggregate.TotalDamageDealt += encounter.DamageDealt;
            cell.CompletedEncounters++;
            cell.TotalDamageReceived += encounter.DamageReceived;
            cell.TotalDamageDealt += encounter.DamageDealt;

            if (encounter.PlayerInvolved && (outcome == "death" || outcome == "escaped"))
            {
                aggregate.PlayerCombatEncounters++;
                cell.PlayerCombatEncounters++;
                if (outcome == "death")
                {
                    aggregate.PlayerInvolvedDeaths++;
                    cell.PlayerInvolvedDeaths++;
                }
                else
                {
                    aggregate.PlayerInvolvedEscapes++;
                    cell.PlayerInvolvedEscapes++;
                }
            }

            if (outcome == "administrative")
            {
                aggregate.AdministrativeRemovals++;
                cell.AdministrativeRemovals++;
            }
            else if (outcome == "escaped")
            {
                aggregate.EscapedEncounters++;
                cell.EscapedEncounters++;
            }
            else if (outcome != "death")
            {
                aggregate.CensoredSamples++;
                cell.CensoredSamples++;
            }
            else
            {
                aggregate.Deaths++;
                aggregate.TimedDeaths++;
                aggregate.TotalTimeToKillSeconds += duration;
                IncrementBucket(aggregate.TimeToKillBuckets, GetTimeToKillBucket(duration));
                cell.Deaths++;
                cell.TimedDeaths++;
                cell.TotalTimeToKillSeconds += duration;
                BaseEntity attacker = hitInfo == null ? null : hitInfo.Initiator as BaseEntity;
                BasePlayer player = attacker as BasePlayer;
                if (player != null && !player.IsNpc)
                {
                    aggregate.PlayerKills++;
                    cell.PlayerKills++;
                }
                else if (attacker != null && attacker.net != null && activeTelemetry.ContainsKey(attacker.net.ID))
                {
                    aggregate.NpcKills++;
                    cell.NpcKills++;
                }
                else
                {
                    aggregate.EnvironmentalDeaths++;
                    cell.EnvironmentalDeaths++;
                }
            }

            encounter.InCombat = false;
            encounter.PlayerInvolved = false;
            encounter.CombatStartedAt = 0f;
            encounter.LastCombatAt = 0f;
            encounter.DamageReceived = 0d;
            encounter.DamageDealt = 0d;
        }

        private void IncrementBucket(Dictionary<string, long> buckets, string key)
        {
            long count;
            buckets.TryGetValue(key, out count);
            buckets[key] = count + 1;
        }

        private string GetMultiplierBucket(float multiplier)
        {
            const float bucketSize = 0.1f;
            int index = Mathf.FloorToInt(multiplier / bucketSize);
            float lower = index * bucketSize;
            float upper = lower + bucketSize;
            return $"{lower.ToString("0.0", CultureInfo.InvariantCulture)}-{upper.ToString("0.0", CultureInfo.InvariantCulture)}";
        }

        private string GetTimeToKillBucket(float seconds)
        {
            if (seconds < 15f) return "<15s";
            if (seconds < 30f) return "15-30s";
            if (seconds < 60f) return "30-60s";
            if (seconds < 120f) return "60-120s";
            if (seconds < 300f) return "120-300s";
            if (seconds < 600f) return "300-600s";
            return "600s+";
        }

        private void SaveTelemetryData()
        {
            if (telemetryData == null)
            {
                return;
            }

            try
            {
                telemetryData.LastSavedUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
                Oxide.Core.Interface.Oxide.DataFileSystem.WriteObject(TelemetryDataFileName, telemetryData);
            }
            catch (Exception ex)
            {
                PrintError($"Could not save aggregate telemetry: {ex.Message}");
            }
        }

        private void ExportTelemetryCsv()
        {
            StringBuilder summaryCsv = new StringBuilder();
            summaryCsv.AppendLine("prefab,spawns,completed_encounters,player_combat_encounters,player_involved_deaths,player_involved_escapes,deaths,player_kills,npc_kills,environmental_deaths,escaped_encounters,administrative_removals,censored_samples,mean_ttk_seconds,mean_speed_multiplier,mean_health_multiplier,total_damage_received,total_damage_dealt,populated_roll_cells");

            StringBuilder matrixCsv = new StringBuilder();
            matrixCsv.AppendLine("prefab,speed_bucket,health_bucket,spawns,completed_encounters,player_combat_encounters,player_involved_deaths,player_involved_escapes,deaths,player_kills,npc_kills,environmental_deaths,escaped_encounters,administrative_removals,censored_samples,mean_ttk_seconds,total_damage_received,total_damage_dealt");

            foreach (KeyValuePair<string, TelemetryAggregate> pair in telemetryData.Npcs
                .Where(value => value.Value != null)
                .OrderBy(value => value.Key, StringComparer.OrdinalIgnoreCase))
            {
                TelemetryAggregate aggregate = pair.Value;
                EnsureTelemetryCollections(aggregate);
                double meanTimeToKill = aggregate.TimedDeaths > 0
                    ? aggregate.TotalTimeToKillSeconds / aggregate.TimedDeaths
                    : 0d;
                double meanSpeed = aggregate.Spawns > 0
                    ? aggregate.SumSpeedMultiplier / aggregate.Spawns
                    : 0d;
                double meanHealth = aggregate.Spawns > 0
                    ? aggregate.SumHealthMultiplier / aggregate.Spawns
                    : 0d;
                int populatedCells = aggregate.PerformanceCells.Values.Count(value => value != null && value.Spawns > 0);
                summaryCsv.AppendLine(string.Join(",", new[]
                {
                    EscapeCsv(pair.Key),
                    FormatCsv(aggregate.Spawns),
                    FormatCsv(aggregate.CompletedSamples),
                    FormatCsv(aggregate.PlayerCombatEncounters),
                    FormatCsv(aggregate.PlayerInvolvedDeaths),
                    FormatCsv(aggregate.PlayerInvolvedEscapes),
                    FormatCsv(aggregate.Deaths),
                    FormatCsv(aggregate.PlayerKills),
                    FormatCsv(aggregate.NpcKills),
                    FormatCsv(aggregate.EnvironmentalDeaths),
                    FormatCsv(aggregate.EscapedEncounters),
                    FormatCsv(aggregate.AdministrativeRemovals),
                    FormatCsv(aggregate.CensoredSamples),
                    FormatCsv(meanTimeToKill),
                    FormatCsv(meanSpeed),
                    FormatCsv(meanHealth),
                    FormatCsv(aggregate.TotalDamageReceived),
                    FormatCsv(aggregate.TotalDamageDealt),
                    FormatCsv(populatedCells)
                }));

                foreach (TelemetryPerformanceCell cell in aggregate.PerformanceCells.Values
                    .Where(value => value != null && value.Spawns > 0)
                    .OrderBy(value => value.SpeedBucket, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(value => value.HealthBucket, StringComparer.OrdinalIgnoreCase))
                {
                    double cellMeanTimeToKill = cell.TimedDeaths > 0
                        ? cell.TotalTimeToKillSeconds / cell.TimedDeaths
                        : 0d;
                    matrixCsv.AppendLine(string.Join(",", new[]
                    {
                        EscapeCsv(pair.Key),
                        EscapeCsv(cell.SpeedBucket),
                        EscapeCsv(cell.HealthBucket),
                        FormatCsv(cell.Spawns),
                        FormatCsv(cell.CompletedEncounters),
                        FormatCsv(cell.PlayerCombatEncounters),
                        FormatCsv(cell.PlayerInvolvedDeaths),
                        FormatCsv(cell.PlayerInvolvedEscapes),
                        FormatCsv(cell.Deaths),
                        FormatCsv(cell.PlayerKills),
                        FormatCsv(cell.NpcKills),
                        FormatCsv(cell.EnvironmentalDeaths),
                        FormatCsv(cell.EscapedEncounters),
                        FormatCsv(cell.AdministrativeRemovals),
                        FormatCsv(cell.CensoredSamples),
                        FormatCsv(cellMeanTimeToKill),
                        FormatCsv(cell.TotalDamageReceived),
                        FormatCsv(cell.TotalDamageDealt)
                    }));
                }
            }

            string dataDirectory = Oxide.Core.Interface.Oxide.DataDirectory;
            Directory.CreateDirectory(dataDirectory);
            UTF8Encoding utf8WithoutBom = new UTF8Encoding(false);
            File.WriteAllText(Path.Combine(dataDirectory, TelemetrySummaryCsvFileName), summaryCsv.ToString(), utf8WithoutBom);
            File.WriteAllText(Path.Combine(dataDirectory, TelemetryMatrixCsvFileName), matrixCsv.ToString(), utf8WithoutBom);
        }

        private string FormatCsv(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private string FormatCsv(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private string EscapeCsv(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            if (value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0)
            {
                return value;
            }

            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private void SynchronizeTelemetryAfterConfigReload(bool wasEnabled)
        {
            if (!wasEnabled && configData.TelemetryEnabled)
            {
                StartTelemetryForTrackedEntities();
                return;
            }

            if (wasEnabled && !configData.TelemetryEnabled)
            {
                foreach (NetworkableId id in activeTelemetry.Keys.ToList())
                {
                    EndTelemetryTracking(id, "censored", null);
                }
                SaveTelemetryData();
            }
        }

        private bool IsSupportedTarget(string shortName)
        {
            if (string.IsNullOrEmpty(shortName)
                || ExcludedNameFragments.Any(fragment => shortName.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return false;
            }

            if (SupportedAnimals.Contains(shortName))
            {
                return true;
            }

            return shortName.StartsWith("scientistnpc_", StringComparison.OrdinalIgnoreCase)
                || shortName.Equals("scientist2", StringComparison.OrdinalIgnoreCase)
                || shortName.StartsWith("scientist2.", StringComparison.OrdinalIgnoreCase)
                || shortName.Equals("npc_tunneldweller", StringComparison.OrdinalIgnoreCase)
                || shortName.Equals("npc_tunneldwellerspawned", StringComparison.OrdinalIgnoreCase)
                || shortName.Equals("npc_underwaterdweller", StringComparison.OrdinalIgnoreCase);
        }

        private bool TryResolveSettings(string shortName, out NpcSettings settings, out string configKey)
        {
            settings = null;
            configKey = null;

            if (configData.NpcMultipliers == null)
            {
                return false;
            }

            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string candidate in GetConfigKeys(shortName))
            {
                if (!visited.Add(candidate))
                {
                    continue;
                }

                NpcSettings candidateSettings;
                if (configData.NpcMultipliers.TryGetValue(candidate, out candidateSettings) && candidateSettings != null)
                {
                    settings = candidateSettings;
                    configKey = candidate;
                    return true;
                }
            }

            return false;
        }

        private IEnumerable<string> GetConfigKeys(string shortName)
        {
            yield return shortName;

            if (shortName.Equals("wolf2", StringComparison.OrdinalIgnoreCase))
            {
                yield return "wolf";
            }
            else if (shortName.Equals("simpleshark", StringComparison.OrdinalIgnoreCase))
            {
                yield return "shark";
            }
            else if (shortName.Equals("npc_tunneldweller", StringComparison.OrdinalIgnoreCase)
                     || shortName.Equals("npc_tunneldwellerspawned", StringComparison.OrdinalIgnoreCase))
            {
                yield return "scientistnpc_tunnel";
            }
            else if (shortName.Equals("npc_underwaterdweller", StringComparison.OrdinalIgnoreCase))
            {
                yield return "scientistnpc_underwater";
            }
            else if (shortName.Equals("scientist2.heavy", StringComparison.OrdinalIgnoreCase))
            {
                yield return "scientistnpc_heavy";
            }
            else if (shortName.StartsWith("scientist2", StringComparison.OrdinalIgnoreCase))
            {
                yield return "scientist2";
            }
            else if (shortName.StartsWith("scientistnpc_cargo", StringComparison.OrdinalIgnoreCase))
            {
                yield return "scientistnpc_cargo";
            }
            else if (shortName.StartsWith("scientistnpc_patrol", StringComparison.OrdinalIgnoreCase))
            {
                yield return "scientistnpc_patrol";
            }
            else if (shortName.Equals("scientistnpc_bradley_heavy", StringComparison.OrdinalIgnoreCase))
            {
                yield return "scientistnpc_heavy";
            }
            else if (shortName.StartsWith("scientistnpc_bradley", StringComparison.OrdinalIgnoreCase)
                     || shortName.StartsWith("scientistnpc_full", StringComparison.OrdinalIgnoreCase)
                     || shortName.Equals("scientistnpc_oilrig", StringComparison.OrdinalIgnoreCase))
            {
                yield return "scientistnpc_military_base";
            }

            if (shortName.StartsWith("scientistnpc_", StringComparison.OrdinalIgnoreCase))
            {
                yield return "scientistnpc";
            }

            yield return "default";
        }

        private string NormalizePrefabName(string prefabName)
        {
            return string.IsNullOrEmpty(prefabName) ? string.Empty : prefabName.ToLowerInvariant();
        }

        private bool LoadConfigData(bool saveIfChanged)
        {
            bool changed = false;

            try
            {
                configData = Config.ReadObject<ConfigData>();
            }
            catch (Exception ex)
            {
                PrintError($"Could not read RandomAI config; using safe defaults: {ex.Message}");
                configData = CreateDefaultConfig();
                changed = true;
            }

            if (configData == null)
            {
                configData = CreateDefaultConfig();
                changed = true;
            }

            if (configData.NpcMultipliers == null)
            {
                configData.NpcMultipliers = new Dictionary<string, NpcSettings>();
                changed = true;
            }

            ConfigData defaults = CreateDefaultConfig();
            foreach (KeyValuePair<string, NpcSettings> pair in defaults.NpcMultipliers)
            {
                if (!configData.NpcMultipliers.ContainsKey(pair.Key))
                {
                    configData.NpcMultipliers[pair.Key] = CloneSettings(pair.Value);
                    changed = true;
                }
            }

            foreach (KeyValuePair<string, NpcSettings> pair in configData.NpcMultipliers.ToList())
            {
                if (!string.IsNullOrWhiteSpace(pair.Key) && IsValidSettings(pair.Value))
                {
                    continue;
                }

                NpcSettings defaultSettings;
                if (!string.IsNullOrWhiteSpace(pair.Key) && defaults.NpcMultipliers.TryGetValue(pair.Key, out defaultSettings))
                {
                    configData.NpcMultipliers[pair.Key] = CloneSettings(defaultSettings);
                    PrintWarning($"Invalid settings for {pair.Key}; only that entry was reset to defaults.");
                }
                else
                {
                    configData.NpcMultipliers.Remove(pair.Key);
                    PrintWarning($"Removed invalid custom NPC settings entry '{pair.Key}'.");
                }

                changed = true;
            }

            string normalizedLogLevel = NormalizeLogLevel(configData.LogLevel);
            if (!string.Equals(configData.LogLevel, normalizedLogLevel, StringComparison.Ordinal))
            {
                configData.LogLevel = normalizedLogLevel;
                changed = true;
            }

            if (!IsFinitePositive(configData.TelemetryEncounterTimeoutSeconds)
                || configData.TelemetryEncounterTimeoutSeconds < 10f
                || configData.TelemetryEncounterTimeoutSeconds > 600f)
            {
                configData.TelemetryEncounterTimeoutSeconds = DefaultTelemetryEncounterTimeoutSeconds;
                PrintWarning("TelemetryEncounterTimeoutSeconds must be between 10 and 600 seconds; reset to 60 seconds.");
                changed = true;
            }

            if (configData.ConfigVersion != CurrentConfigVersion)
            {
                configData.ConfigVersion = CurrentConfigVersion;
                changed = true;
            }

            if (saveIfChanged && changed)
            {
                Config.WriteObject(configData, true);
            }

            return true;
        }

        private ConfigData CreateDefaultConfig()
        {
            return new ConfigData
            {
                ConfigVersion = CurrentConfigVersion,
                DebugMode = false,
                LogLevel = "Warning",
                TelemetryEnabled = false,
                TelemetryEncounterTimeoutSeconds = DefaultTelemetryEncounterTimeoutSeconds,
                NpcMultipliers = new Dictionary<string, NpcSettings>
                {
                    ["default"] = Settings(0.8f, 1.2f, 0.8f, 1.2f),
                    ["scientistnpc"] = Settings(0.85f, 1.15f, 0.85f, 1.15f),
                    ["scientist2"] = Settings(0.85f, 1.15f, 0.85f, 1.15f),
                    ["scientistnpc_peacekeeper"] = Settings(0.7f, 1.3f, 0.8f, 1.1f),
                    ["scientistnpc_heavy"] = Settings(0.6f, 1.2f, 0.9f, 1.4f),
                    ["scientistnpc_cargo"] = Settings(0.7f, 1.4f, 0.8f, 1.2f),
                    ["scientistnpc_tunnel"] = Settings(0.7f, 1.3f, 0.8f, 1.2f),
                    ["scientistnpc_underwater"] = Settings(0.6f, 1.2f, 0.9f, 1.3f),
                    ["scientistnpc_excavator"] = Settings(0.7f, 1.3f, 0.8f, 1.2f),
                    ["scientistnpc_patrol"] = Settings(0.8f, 1.5f, 0.8f, 1.2f),
                    ["scientistnpc_military_base"] = Settings(0.7f, 1.4f, 0.9f, 1.3f),
                    ["boar"] = Settings(0.6f, 1.4f, 0.7f, 1.3f),
                    ["bear"] = Settings(0.4f, 1.2f, 0.9f, 1.4f),
                    ["polarbear"] = Settings(0.4f, 1.2f, 0.9f, 1.5f),
                    ["wolf"] = Settings(0.8f, 2.2f, 0.8f, 1.3f),
                    ["stag"] = Settings(0.7f, 1.6f, 0.7f, 1.2f),
                    ["shark"] = Settings(0.6f, 2.0f, 0.9f, 1.4f),
                    ["crocodile"] = Settings(0.5f, 1.8f, 0.9f, 1.5f),
                    ["panther"] = Settings(0.7f, 2.5f, 0.8f, 1.3f),
                    ["tiger"] = Settings(0.7f, 2.6f, 0.8f, 1.4f)
                }
            };
        }

        private NpcSettings Settings(float minSpeed, float maxSpeed, float minHealth, float maxHealth)
        {
            return new NpcSettings
            {
                MinSpeedMultiplier = minSpeed,
                MaxSpeedMultiplier = maxSpeed,
                MinHealthMultiplier = minHealth,
                MaxHealthMultiplier = maxHealth
            };
        }

        private NpcSettings CloneSettings(NpcSettings settings)
        {
            return Settings(
                settings.MinSpeedMultiplier,
                settings.MaxSpeedMultiplier,
                settings.MinHealthMultiplier,
                settings.MaxHealthMultiplier);
        }

        private bool IsValidSettings(NpcSettings settings)
        {
            return settings != null
                && IsFinitePositive(settings.MinSpeedMultiplier)
                && IsFinitePositive(settings.MaxSpeedMultiplier)
                && IsFinitePositive(settings.MinHealthMultiplier)
                && IsFinitePositive(settings.MaxHealthMultiplier)
                && settings.MaxSpeedMultiplier >= settings.MinSpeedMultiplier
                && settings.MaxHealthMultiplier >= settings.MinHealthMultiplier
                && settings.MaxSpeedMultiplier <= MaxAllowedSpeedMultiplier
                && settings.MaxHealthMultiplier <= MaxAllowedHealthMultiplier;
        }

        private bool IsFinitePositive(float value)
        {
            return value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private string NormalizeLogLevel(string level)
        {
            if (string.Equals(level, "Verbose", StringComparison.OrdinalIgnoreCase))
            {
                return "Verbose";
            }

            if (string.Equals(level, "Error", StringComparison.OrdinalIgnoreCase))
            {
                return "Error";
            }

            return "Warning";
        }

        private string Msg(string key, string userId, params object[] args)
        {
            string message = lang.GetMessage(key, this, userId);
            return args.Length > 0 ? string.Format(message, args) : message;
        }

        private void Reply(BasePlayer player, string key, params object[] args)
        {
            string message = Msg(key, player == null ? null : player.UserIDString, args);
            if (player == null)
            {
                Puts(message);
            }
            else
            {
                SendReply(player, message);
            }
        }

        private bool HasCommandPermission(BasePlayer player)
        {
            return player == null || permission.UserHasPermission(player.UserIDString, AdminPermission);
        }

        private string[] GetConsoleArgs(ConsoleSystem.Arg arg)
        {
            if (arg == null || arg.Args == null)
            {
                return new string[0];
            }

            return arg.Args.Select(value => value.ToString()).ToArray();
        }

        [ChatCommand("npc.respawn"), Permission(AdminPermission)]
        private void RespawnChatCommand(BasePlayer player, string command, string[] args)
        {
            ExecuteRespawnCommand(player);
        }

        [ConsoleCommand("npc.respawn")]
        private void RespawnConsoleCommand(ConsoleSystem.Arg arg)
        {
            ExecuteRespawnCommand(arg == null ? null : arg.Player());
        }

        private void ExecuteRespawnCommand(BasePlayer player)
        {
            if (!HasCommandPermission(player))
            {
                Reply(player, "NoPermission");
                return;
            }

            int respawnCount = 0;
            try
            {
                foreach (BaseEntity entity in BaseNetworkable.serverEntities.OfType<BaseEntity>().ToList())
                {
                    if (entity == null || entity.IsDestroyed || !IsSupportedTarget(NormalizePrefabName(entity.ShortPrefabName)))
                    {
                        continue;
                    }

                    if (entity.net != null)
                    {
                        administrativeRemovals.Add(entity.net.ID);
                    }
                    entity.Kill();
                    respawnCount++;
                }

                Reply(player, "RespawnSuccessV2", respawnCount);
            }
            catch (Exception ex)
            {
                Reply(player, "RespawnFailed", ex.Message);
                Log($"Respawn command error: {ex}", "Error");
            }
        }

        [ChatCommand("npc.reloadconfig"), Permission(AdminPermission)]
        private void ReloadConfigChatCommand(BasePlayer player, string command, string[] args)
        {
            ExecuteReloadConfigCommand(player, args);
        }

        [ConsoleCommand("npc.reloadconfig")]
        private void ReloadConfigConsoleCommand(ConsoleSystem.Arg arg)
        {
            ExecuteReloadConfigCommand(arg == null ? null : arg.Player(), GetConsoleArgs(arg));
        }

        private void ExecuteReloadConfigCommand(BasePlayer player, string[] args)
        {
            if (!HasCommandPermission(player))
            {
                Reply(player, "NoPermission");
                return;
            }

            try
            {
                bool telemetryWasEnabled = configData != null && configData.TelemetryEnabled;
                LoadConfigData(true);
                SynchronizeTelemetryAfterConfigReload(telemetryWasEnabled);

                string message = Msg("ConfigReloaded", player == null ? null : player.UserIDString);
                message += "\n" + Msg(
                    "TelemetryConfigStateV2",
                    player == null ? null : player.UserIDString,
                    configData.TelemetryEnabled ? "enabled" : "disabled",
                    configData.TelemetryEncounterTimeoutSeconds);
                if (args.Length > 0 && string.Equals(args[0], "details", StringComparison.OrdinalIgnoreCase))
                {
                    message += Msg("ConfigReloadedDetailsHeader", player == null ? null : player.UserIDString);
                    foreach (KeyValuePair<string, NpcSettings> pair in configData.NpcMultipliers.OrderBy(pair => pair.Key))
                    {
                        message += Msg(
                            "ConfigReloadedDetailsLine",
                            player == null ? null : player.UserIDString,
                            pair.Key,
                            pair.Value.MinSpeedMultiplier,
                            pair.Value.MaxSpeedMultiplier,
                            pair.Value.MinHealthMultiplier,
                            pair.Value.MaxHealthMultiplier);
                    }
                }

                if (player == null)
                {
                    Puts(message);
                }
                else
                {
                    SendReply(player, message);
                }
            }
            catch (Exception ex)
            {
                Reply(player, "ReloadConfigFailed", ex.Message);
                Log($"Reload config command error: {ex}", "Error");
            }
        }

        [ChatCommand("npc.telemetry"), Permission(AdminPermission)]
        private void TelemetryChatCommand(BasePlayer player, string command, string[] args)
        {
            ExecuteTelemetryCommand(player, args);
        }

        [ConsoleCommand("npc.telemetry")]
        private void TelemetryConsoleCommand(ConsoleSystem.Arg arg)
        {
            ExecuteTelemetryCommand(arg == null ? null : arg.Player(), GetConsoleArgs(arg));
        }

        private void ExecuteTelemetryCommand(BasePlayer player, string[] args)
        {
            if (!HasCommandPermission(player))
            {
                Reply(player, "NoPermission");
                return;
            }

            string action = args.Length == 0 ? "status" : args[0].ToLowerInvariant();
            if (action == "status")
            {
                long spawns = telemetryData.Npcs.Values.Sum(value => value == null ? 0L : value.Spawns);
                long completed = telemetryData.Npcs.Values.Sum(value => value == null ? 0L : value.CompletedSamples);
                Reply(
                    player,
                    "TelemetryStatusV2",
                    configData.TelemetryEnabled ? "enabled" : "disabled",
                    configData.TelemetryEncounterTimeoutSeconds,
                    activeTelemetry.Count,
                    activeTelemetry.Values.Count(value => value.InCombat),
                    telemetryData.Npcs.Count,
                    spawns,
                    completed);
                return;
            }

            if (action == "save")
            {
                SaveTelemetryData();
                Reply(player, "TelemetrySavedV1");
                return;
            }

            if (action == "export")
            {
                try
                {
                    SaveTelemetryData();
                    ExportTelemetryCsv();
                    Reply(player, "TelemetryExportedV1", TelemetrySummaryCsvFileName, TelemetryMatrixCsvFileName);
                }
                catch (Exception ex)
                {
                    Reply(player, "TelemetryExportFailedV1", ex.Message);
                    Log($"Telemetry CSV export error: {ex}", "Error");
                }

                return;
            }

            if (action == "reset")
            {
                if (args.Length < 2 || !string.Equals(args[1], "confirm", StringComparison.OrdinalIgnoreCase))
                {
                    Reply(player, "TelemetryResetPromptV1");
                    return;
                }

                telemetryData = CreateTelemetryData();
                activeTelemetry.Clear();
                if (configData.TelemetryEnabled)
                {
                    StartTelemetryForTrackedEntities();
                }
                SaveTelemetryData();
                Reply(player, configData.TelemetryEnabled ? "TelemetryResetEnabledV1" : "TelemetryResetDisabledV1");
                return;
            }

            if (action == "matrix")
            {
                ExecuteTelemetryMatrixCommand(player, args);
                return;
            }

            if (action == "readiness")
            {
                ExecuteTelemetryReadinessCommand(player, args);
                return;
            }

            if (action != "summary")
            {
                Reply(player, "TelemetryUsageV3");
                return;
            }

            IEnumerable<KeyValuePair<string, TelemetryAggregate>> rows = telemetryData.Npcs
                .Where(pair => pair.Value != null);
            string requestedPrefab = args.Length > 1 ? NormalizePrefabName(args[1]) : null;
            if (!string.IsNullOrEmpty(requestedPrefab))
            {
                rows = rows.Where(pair => string.Equals(pair.Key, requestedPrefab, StringComparison.OrdinalIgnoreCase));
            }

            List<KeyValuePair<string, TelemetryAggregate>> selectedRows = rows
                .OrderByDescending(pair => pair.Value.CompletedSamples)
                .ThenByDescending(pair => pair.Value.Spawns)
                .Take(string.IsNullOrEmpty(requestedPrefab) ? 10 : 1)
                .ToList();

            if (selectedRows.Count == 0)
            {
                Reply(player, "TelemetryNoDataV1", requestedPrefab ?? "any prefab");
                return;
            }

            string userId = player == null ? null : player.UserIDString;
            string summary = Msg("TelemetrySummaryHeaderV2", userId, telemetryData.Npcs.Count);
            foreach (KeyValuePair<string, TelemetryAggregate> pair in selectedRows)
            {
                TelemetryAggregate aggregate = pair.Value;
                double meanTimeToKill = aggregate.TimedDeaths > 0
                    ? aggregate.TotalTimeToKillSeconds / aggregate.TimedDeaths
                    : 0d;
                double meanSpeed = aggregate.Spawns > 0 ? aggregate.SumSpeedMultiplier / aggregate.Spawns : 0d;
                double meanHealth = aggregate.Spawns > 0 ? aggregate.SumHealthMultiplier / aggregate.Spawns : 0d;
                summary += "\n" + Msg(
                    "TelemetrySummaryLineV3",
                    userId,
                    pair.Key,
                    aggregate.Spawns,
                    aggregate.CompletedSamples,
                    aggregate.PlayerCombatEncounters,
                    aggregate.Deaths,
                    aggregate.PlayerKills,
                    aggregate.NpcKills,
                    aggregate.EnvironmentalDeaths,
                    aggregate.EscapedEncounters,
                    aggregate.AdministrativeRemovals,
                    aggregate.CensoredSamples,
                    meanTimeToKill,
                    meanSpeed,
                    meanHealth,
                    aggregate.TotalDamageReceived,
                    aggregate.TotalDamageDealt);
            }

            ReplyText(player, summary);
        }

        private void ExecuteTelemetryMatrixCommand(BasePlayer player, string[] args)
        {
            if (args.Length < 2)
            {
                Reply(player, "TelemetryMatrixUsageV1");
                return;
            }

            string prefabName = NormalizePrefabName(args[1]);
            TelemetryAggregate aggregate;
            if (string.IsNullOrEmpty(prefabName)
                || !telemetryData.Npcs.TryGetValue(prefabName, out aggregate)
                || aggregate == null)
            {
                Reply(player, "TelemetryMatrixNoDataV1", prefabName);
                return;
            }

            EnsureTelemetryCollections(aggregate);
            List<TelemetryPerformanceCell> cells = aggregate.PerformanceCells.Values
                .Where(value => value != null && value.Spawns > 0)
                .OrderByDescending(value => value.CompletedEncounters)
                .ThenByDescending(value => value.Spawns)
                .ThenBy(value => value.SpeedBucket)
                .ThenBy(value => value.HealthBucket)
                .Take(12)
                .ToList();
            if (cells.Count == 0)
            {
                Reply(player, "TelemetryMatrixNoDataV1", prefabName);
                return;
            }

            string userId = player == null ? null : player.UserIDString;
            string summary = Msg(
                "TelemetryMatrixHeaderV1",
                userId,
                prefabName,
                aggregate.PerformanceCells.Count,
                cells.Count);
            foreach (TelemetryPerformanceCell cell in cells)
            {
                double meanTimeToKill = cell.TimedDeaths > 0
                    ? cell.TotalTimeToKillSeconds / cell.TimedDeaths
                    : 0d;
                summary += "\n" + Msg(
                    "TelemetryMatrixLineV1",
                    userId,
                    cell.SpeedBucket,
                    cell.HealthBucket,
                    cell.Spawns,
                    cell.CompletedEncounters,
                    cell.PlayerCombatEncounters,
                    cell.Deaths,
                    cell.PlayerKills,
                    cell.NpcKills,
                    cell.EnvironmentalDeaths,
                    cell.EscapedEncounters,
                    cell.AdministrativeRemovals,
                    cell.CensoredSamples,
                    meanTimeToKill,
                    cell.TotalDamageReceived,
                    cell.TotalDamageDealt);
            }

            ReplyText(player, summary);
        }

        private void ExecuteTelemetryReadinessCommand(BasePlayer player, string[] args)
        {
            const int defaultTarget = 200;
            string requestedPrefab = null;
            int target = defaultTarget;
            int parsedTarget;
            if (args.Length > 1)
            {
                if (int.TryParse(args[1], out parsedTarget))
                {
                    target = parsedTarget;
                }
                else
                {
                    requestedPrefab = NormalizePrefabName(args[1]);
                }
            }

            if (args.Length > 2 && !int.TryParse(args[2], out target))
            {
                Reply(player, "TelemetryReadinessTargetV1");
                return;
            }

            if (target < 1 || target > 100000)
            {
                Reply(player, "TelemetryReadinessTargetV1");
                return;
            }

            IEnumerable<KeyValuePair<string, TelemetryAggregate>> rows = telemetryData.Npcs
                .Where(pair => pair.Value != null);
            if (!string.IsNullOrEmpty(requestedPrefab))
            {
                rows = rows.Where(pair => string.Equals(pair.Key, requestedPrefab, StringComparison.OrdinalIgnoreCase));
            }

            List<KeyValuePair<string, TelemetryAggregate>> selectedRows = rows
                .OrderByDescending(pair => pair.Value.PlayerCombatEncounters)
                .ThenByDescending(pair => pair.Value.Spawns)
                .Take(string.IsNullOrEmpty(requestedPrefab) ? 10 : 1)
                .ToList();
            if (selectedRows.Count == 0)
            {
                Reply(player, "TelemetryNoDataV1", requestedPrefab ?? "any prefab");
                return;
            }

            string userId = player == null ? null : player.UserIDString;
            string summary = Msg("TelemetryReadinessHeaderV1", userId, target);
            foreach (KeyValuePair<string, TelemetryAggregate> pair in selectedRows)
            {
                TelemetryAggregate aggregate = pair.Value;
                EnsureTelemetryCollections(aggregate);
                int populatedCells = aggregate.PerformanceCells.Values.Count(value =>
                    value != null && value.PlayerCombatEncounters > 0);
                double percent = Math.Min(100d, aggregate.PlayerCombatEncounters * 100d / target);
                summary += "\n" + Msg(
                    "TelemetryReadinessLineV2",
                    userId,
                    pair.Key,
                    aggregate.PlayerCombatEncounters,
                    target,
                    percent,
                    aggregate.PlayerInvolvedDeaths,
                    aggregate.PlayerInvolvedEscapes,
                    populatedCells);
            }

            ReplyText(player, summary);
        }

        private void ReplyText(BasePlayer player, string message)
        {
            if (player == null)
            {
                Puts(message);
            }
            else
            {
                SendReply(player, message);
            }
        }

        [ChatCommand("npc.inspect"), Permission(AdminPermission)]
        private void InspectNpcCommand(BasePlayer player, string command, string[] args)
        {
            if (player == null)
            {
                Puts(Msg("PlayerOnly", null));
                return;
            }

            if (!HasCommandPermission(player))
            {
                Reply(player, "NoPermission");
                return;
            }

            try
            {
                RaycastHit hit;
                if (Physics.Raycast(player.eyes.HeadRay(), out hit, 10f))
                {
                    BaseEntity entity = hit.GetEntity() as BaseEntity;
                    NpcModifiers modifiers;
                    if (entity != null && entity.net != null && npcModifiers.TryGetValue(entity.net.ID, out modifiers))
                    {
                        Reply(
                            player,
                            "NpcInspectInfoV2",
                            entity.ShortPrefabName,
                            entity.net.ID,
                            modifiers.SpeedMultiplier,
                            modifiers.SpeedAdapter,
                            modifiers.OriginalPrimarySpeed,
                            modifiers.HealthMultiplier,
                            modifiers.OriginalMaxHealth);
                        return;
                    }

                    Reply(player, "NpcNotFound");
                }
                else
                {
                    Reply(player, "NoNpcInRange");
                }
            }
            catch (Exception ex)
            {
                Reply(player, "InspectFailed", ex.Message);
                Log($"Inspect command error: {ex}", "Error");
            }
        }

        private void Log(string message, string level)
        {
            string normalizedLevel = NormalizeLogLevel(level);
            int configuredRank = LogRank(configData == null ? "Warning" : configData.LogLevel);
            int messageRank = LogRank(normalizedLevel);

            if (messageRank < configuredRank || (normalizedLevel == "Verbose" && (configData == null || !configData.DebugMode)))
            {
                return;
            }

            if (normalizedLevel == "Error")
            {
                PrintError(message);
            }
            else if (normalizedLevel == "Warning")
            {
                PrintWarning(message);
            }
            else
            {
                Puts($"[Verbose] {message}");
            }
        }

        private int LogRank(string level)
        {
            if (string.Equals(level, "Error", StringComparison.OrdinalIgnoreCase))
            {
                return 2;
            }

            if (string.Equals(level, "Warning", StringComparison.OrdinalIgnoreCase))
            {
                return 1;
            }

            return 0;
        }
    }
}
