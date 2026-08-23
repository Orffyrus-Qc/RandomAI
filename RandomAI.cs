using System;
using System.Collections.Generic;
using System.Linq;
using Oxide.Core;
using Oxide.Core.Plugins;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("Random AI", "Orffyrus", "1.7.14")]
    [Description("Applies random speed and health multipliers to all listed NPCs (scientists and animals, including polar bears, excluding horses, chickens, and snakes) with specific configurable ranges per type, with reversal on unload and a command to respawn listed NPCs.")]
    public class RandomAI : RustPlugin
    {
        private ConfigData configData;
        private Dictionary<NetworkableId, NpcModifiers> npcModifiers = new Dictionary<NetworkableId, NpcModifiers>();
        private readonly string[] excludedPrefabs = new[] { "horse", "chicken", "snake" };

        public class NpcModifiers
        {
            public float SpeedMultiplier { get; set; } = 1.0f;
            public float HealthMultiplier { get; set; } = 1.0f;
            public float OriginalSpeed { get; set; }
            public float OriginalMaxHealth { get; set; }
        }

        public class NpcSettings
        {
            public float MinSpeedMultiplier { get; set; } = 0.5f;
            public float MaxSpeedMultiplier { get; set; } = 2.0f;
            public float MinHealthMultiplier { get; set; } = 0.8f;
            public float MaxHealthMultiplier { get; set; } = 1.2f;
        }

        public class ConfigData
        {
            public bool DebugMode { get; set; } = false;
            public string LogLevel { get; set; } = "Warning"; // Options: Verbose, Warning, Error
            public Dictionary<string, NpcSettings> NpcMultipliers { get; set; } = new Dictionary<string, NpcSettings>
            {
                ["default"] = new NpcSettings
                {
                    MinSpeedMultiplier = 0.8f,
                    MaxSpeedMultiplier = 1.2f,
                    MinHealthMultiplier = 0.8f,
                    MaxHealthMultiplier = 1.2f
                },
                ["scientistnpc_peacekeeper"] = new NpcSettings { MinSpeedMultiplier = 0.7f, MaxSpeedMultiplier = 1.3f, MinHealthMultiplier = 0.8f, MaxHealthMultiplier = 1.1f },
                ["scientistnpc_heavy"] = new NpcSettings { MinSpeedMultiplier = 0.6f, MaxSpeedMultiplier = 1.2f, MinHealthMultiplier = 0.9f, MaxHealthMultiplier = 1.4f },
                ["scientistnpc_cargo"] = new NpcSettings { MinSpeedMultiplier = 0.7f, MaxSpeedMultiplier = 1.4f, MinHealthMultiplier = 0.8f, MaxHealthMultiplier = 1.2f },
                ["scientistnpc_tunnel"] = new NpcSettings { MinSpeedMultiplier = 0.7f, MaxSpeedMultiplier = 1.3f, MinHealthMultiplier = 0.8f, MaxHealthMultiplier = 1.2f },
                ["scientistnpc_underwater"] = new NpcSettings { MinSpeedMultiplier = 0.6f, MaxSpeedMultiplier = 1.2f, MinHealthMultiplier = 0.9f, MaxHealthMultiplier = 1.3f },
                ["scientistnpc_excavator"] = new NpcSettings { MinSpeedMultiplier = 0.7f, MaxSpeedMultiplier = 1.3f, MinHealthMultiplier = 0.8f, MaxHealthMultiplier = 1.2f },
                ["scientistnpc_patrol"] = new NpcSettings { MinSpeedMultiplier = 0.8f, MaxSpeedMultiplier = 1.5f, MinHealthMultiplier = 0.8f, MaxHealthMultiplier = 1.2f },
                ["scientistnpc_military_base"] = new NpcSettings { MinSpeedMultiplier = 0.7f, MaxSpeedMultiplier = 1.4f, MinHealthMultiplier = 0.9f, MaxHealthMultiplier = 1.3f },
                ["boar"] = new NpcSettings { MinSpeedMultiplier = 0.6f, MaxSpeedMultiplier = 1.4f, MinHealthMultiplier = 0.7f, MaxHealthMultiplier = 1.3f },
                ["bear"] = new NpcSettings { MinSpeedMultiplier = 0.4f, MaxSpeedMultiplier = 1.2f, MinHealthMultiplier = 0.9f, MaxHealthMultiplier = 1.4f },
                ["polarbear"] = new NpcSettings { MinSpeedMultiplier = 0.4f, MaxSpeedMultiplier = 1.2f, MinHealthMultiplier = 0.9f, MaxHealthMultiplier = 1.5f },
                ["wolf"] = new NpcSettings { MinSpeedMultiplier = 0.8f, MaxSpeedMultiplier = 2.2f, MinHealthMultiplier = 0.8f, MaxHealthMultiplier = 1.3f },
                ["stag"] = new NpcSettings { MinSpeedMultiplier = 0.7f, MaxSpeedMultiplier = 1.6f, MinHealthMultiplier = 0.7f, MaxHealthMultiplier = 1.2f },
                ["shark"] = new NpcSettings { MinSpeedMultiplier = 0.6f, MaxSpeedMultiplier = 2.0f, MinHealthMultiplier = 0.9f, MaxHealthMultiplier = 1.4f },
                ["crocodile"] = new NpcSettings { MinSpeedMultiplier = 0.5f, MaxSpeedMultiplier = 1.8f, MinHealthMultiplier = 0.9f, MaxHealthMultiplier = 1.5f },
                ["panther"] = new NpcSettings { MinSpeedMultiplier = 0.7f, MaxSpeedMultiplier = 2.5f, MinHealthMultiplier = 0.8f, MaxHealthMultiplier = 1.3f },
                ["tiger"] = new NpcSettings { MinSpeedMultiplier = 0.7f, MaxSpeedMultiplier = 2.6f, MinHealthMultiplier = 0.8f, MaxHealthMultiplier = 1.4f }
            };

            public Dictionary<string, object> ToDictionary()
            {
                return new Dictionary<string, object>
                {
                    ["DebugMode"] = DebugMode,
                    ["LogLevel"] = LogLevel,
                    ["NpcMultipliers"] = NpcMultipliers
                };
            }
        }

        protected override void LoadDefaultConfig()
        {
            PrintWarning("Creating new configuration file for RandomAI...");
            configData = new ConfigData();
            Config.WriteObject(configData, true);
        }

        protected override void LoadDefaultMessages()
        {
            lang.RegisterMessages(new Dictionary<string, string>
            {
                ["NoPermission"] = "You do not have permission to use this command.",
                ["PlayerOnly"] = "This command can only be used in-game by a player.",
                ["RespawnSuccess"] = "Respawned {0} NPCs. New instances will spawn with random multipliers.",
                ["RespawnFailed"] = "Failed to respawn NPCs: {0}",
                ["ConfigReloaded"] = "RandomAI config reloaded!",
                ["ConfigReloadedDetailsHeader"] = "\nLoaded NPC Types:\n",
                ["ConfigReloadedDetailsLine"] = "- {0}: Speed [{1:F2}-{2:F2}], Health [{3:F2}-{4:F2}]\n",
                ["ReloadConfigFailed"] = "Failed to reload config: {0}",
                ["NpcInspectInfo"] = "NPC {0} (ID: {1})\nSpeed: {2:F2}x (Original: {3:F2})\nHealth: {4:F2}x (Original Max: {5:F2})",
                ["NpcNotFound"] = "No NPC found or no modifiers applied.",
                ["NoNpcInRange"] = "No NPC found within 10 units.",
                ["InspectFailed"] = "Failed to inspect NPC: {0}"
            }, this);
        }

        private string Msg(string key, string userId, params object[] args)
        {
            var message = lang.GetMessage(key, this, userId);
            return args.Length > 0 ? string.Format(message, args) : message;
        }

        private void Reply(BasePlayer player, string key, params object[] args)
        {
            string message = Msg(key, player?.UserIDString, args);
            if (player != null)
            {
                SendReply(player, message);
            }
            else
            {
                Puts(message);
            }
        }

        private void Init()
        {
            try
            {
                configData = Config.ReadObject<ConfigData>();
                if (configData == null || !ValidateConfig())
                {
                    LoadDefaultConfig();
                }
                permission.RegisterPermission("randomai.npc.admin", this);
                Log("Plugin initialized successfully.", "Verbose");
            }
            catch (Exception ex)
            {
                PrintError($"Failed to initialize plugin: {ex.Message}");
            }
        }

        private bool ValidateConfig()
        {
            bool isValid = true;
            foreach (var pair in configData.NpcMultipliers)
            {
                var settings = pair.Value;
                if (settings.MinSpeedMultiplier < 0 || settings.MaxSpeedMultiplier < settings.MinSpeedMultiplier)
                {
                    PrintWarning($"Invalid speed multipliers for {pair.Key}: Min={settings.MinSpeedMultiplier}, Max={settings.MaxSpeedMultiplier}");
                    isValid = false;
                }
                if (settings.MinHealthMultiplier < 0 || settings.MaxHealthMultiplier < settings.MinHealthMultiplier)
                {
                    PrintWarning($"Invalid health multipliers for {pair.Key}: Min={settings.MinHealthMultiplier}, Max={settings.MaxHealthMultiplier}");
                    isValid = false;
                }
            }
            return isValid;
        }

        private bool IsExcluded(string prefabName)
        {
            return excludedPrefabs.Any(excluded => prefabName.IndexOf(excluded, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private void Log(string message, string level = "Warning")
        {
            if (configData != null && configData.DebugMode && (configData.LogLevel == "Verbose" || configData.LogLevel == level))
            {
                Puts($"[{level}] {message}");
            }
        }

        private void OnEntitySpawned(BaseEntity entity)
        {
            if (entity == null || entity.net == null) return;

            if (!(entity is BaseNpc)) return;

            string prefabName = entity.ShortPrefabName.ToLower();
            string npcType = prefabName;

            // Check for excluded NPCs (horses, chickens, snakes)
            if (IsExcluded(prefabName))
            {
                Log($"NPC {entity.ShortPrefabName} (ID: {entity.net.ID}) is excluded; no modifiers applied.", "Verbose");
                return;
            }

            // Determine if NPC is a scientist or animal
            bool isScientist = prefabName.Contains("scientistnpc");
            bool isAnimal = entity is BaseAnimalNPC;

            if (!isScientist && !isAnimal)
            {
                Log($"NPC {entity.ShortPrefabName} (ID: {entity.net.ID}) is neither a scientist nor an animal; no modifiers applied.", "Warning");
                return;
            }

            // Check if NPC has a specific config entry
            if (!configData.NpcMultipliers.ContainsKey(npcType))
            {
                npcType = "default";
                Log($"NPC {entity.ShortPrefabName} (ID: {entity.net.ID}) not found in config; using default settings.", "Warning");
            }
            else
            {
                Log($"NPC {entity.ShortPrefabName} (ID: {entity.net.ID}) using specific config for {npcType}.", "Verbose");
            }

            if (configData.NpcMultipliers.TryGetValue(npcType, out var settings))
            {
                var modifiers = new NpcModifiers
                {
                    SpeedMultiplier = UnityEngine.Random.Range(settings.MinSpeedMultiplier, settings.MaxSpeedMultiplier),
                    HealthMultiplier = UnityEngine.Random.Range(settings.MinHealthMultiplier, settings.MaxHealthMultiplier)
                };

                var navigator = entity.GetComponent<BaseNavigator>();
                if (navigator != null)
                {
                    modifiers.OriginalSpeed = navigator.Speed;
                    navigator.Speed *= modifiers.SpeedMultiplier;
                }
                else
                {
                    Log($"NPC {entity.ShortPrefabName} (Type: {npcType}, ID: {entity.net.ID}) has no BaseNavigator component; speed not modified.", "Warning");
                }

                if (entity is BaseCombatEntity combatEntity)
                {
                    modifiers.OriginalMaxHealth = combatEntity._maxHealth;
                    combatEntity._maxHealth *= modifiers.HealthMultiplier;
                    combatEntity._health = combatEntity._maxHealth;
                    Log($"NPC {entity.ShortPrefabName} (Type: {npcType}, ID: {entity.net.ID}) health set to: {combatEntity._health:F2}", "Verbose");
                }

                npcModifiers[entity.net.ID] = modifiers;

                Log($"NPC {entity.ShortPrefabName} (Type: {npcType}, ID: {entity.net.ID}) assigned speed: {modifiers.SpeedMultiplier:F2}, health: {modifiers.HealthMultiplier:F2}", "Verbose");
            }
        }

        private void OnEntityKill(BaseCombatEntity entity)
        {
            if (entity != null && npcModifiers.ContainsKey(entity.net.ID))
            {
                npcModifiers.Remove(entity.net.ID);
                Log($"NPC {entity.ShortPrefabName} (ID: {entity.net.ID}) killed; removed from modifiers.", "Verbose");
            }
        }

        private void Unload()
        {
            foreach (var pair in npcModifiers.ToList())
            {
                var entity = BaseNetworkable.serverEntities.Find(pair.Key) as BaseEntity;
                if (entity == null || entity.IsDestroyed)
                {
                    npcModifiers.Remove(pair.Key);
                    continue;
                }

                var modifiers = pair.Value;

                var navigator = entity.GetComponent<BaseNavigator>();
                if (navigator != null)
                {
                    navigator.Speed = modifiers.OriginalSpeed;
                    Log($"Restored speed for NPC {entity.ShortPrefabName} (ID: {pair.Key}) to {modifiers.OriginalSpeed:F2}", "Verbose");
                }

                if (entity is BaseCombatEntity combatEntity)
                {
                    combatEntity._maxHealth = modifiers.OriginalMaxHealth;
                    combatEntity._health = Mathf.Min(combatEntity._health, modifiers.OriginalMaxHealth);
                    Log($"Restored health for NPC {entity.ShortPrefabName} (ID: {pair.Key}) to max {modifiers.OriginalMaxHealth:F2}, current {combatEntity._health:F2}", "Verbose");
                }

                npcModifiers.Remove(pair.Key);
            }

            Log("RandomAI unloaded, all NPC modifiers restored.", "Verbose");
        }

        private void OnServerSave()
        {
            var staleIds = npcModifiers.Keys.Where(id => BaseNetworkable.serverEntities.Find(id) == null).ToList();
            foreach (var id in staleIds)
            {
                npcModifiers.Remove(id);
            }
            if (configData.DebugMode && staleIds.Count > 0)
            {
                Log($"Cleaned up {staleIds.Count} stale NPC entries.", "Verbose");
            }
        }

        [ChatCommand("npc.respawn"), ConsoleCommand("npc.respawn"), Permission("randomai.npc.admin")]
        private void RespawnCommand(BasePlayer player, string command, string[] args)
        {
            if (!permission.UserHasPermission(player?.UserIDString ?? "server_console", "randomai.npc.admin"))
            {
                Reply(player, "NoPermission");
                return;
            }

            int respawnCount = 0;
            try
            {
                foreach (var entity in BaseNetworkable.serverEntities.OfType<BaseNpc>().ToList())
                {
                    if (entity == null || entity.IsDestroyed) continue;

                    string prefabName = entity.ShortPrefabName.ToLower();

                    // Skip excluded NPCs
                    if (IsExcluded(prefabName))
                    {
                        Log($"NPC {entity.ShortPrefabName} (ID: {entity.net.ID}) is excluded; not respawned.", "Verbose");
                        continue;
                    }

                    // Check if NPC is in NpcMultipliers (or would use default settings)
                    string npcType = configData.NpcMultipliers.ContainsKey(prefabName) ? prefabName : "default";
                    if (!configData.NpcMultipliers.ContainsKey(npcType))
                    {
                        Log($"NPC {entity.ShortPrefabName} (ID: {entity.net.ID}) not in config and no default settings; not respawned.", "Warning");
                        continue;
                    }

                    // Kill the NPC to trigger respawn
                    entity.Kill();
                    respawnCount++;
                    Log($"Killed NPC {entity.ShortPrefabName} (ID: {entity.net.ID}) for respawn.", "Verbose");
                }

                Reply(player, "RespawnSuccess", respawnCount);
            }
            catch (Exception ex)
            {
                Reply(player, "RespawnFailed", ex.Message);
                Log($"RespawnCommand error: {ex}", "Error");
            }
        }

        [ChatCommand("npc.reloadconfig"), ConsoleCommand("npc.reloadconfig"), Permission("randomai.npc.admin")]
        private void ReloadConfigCommand(BasePlayer player, string command, string[] args)
        {
            if (!permission.UserHasPermission(player?.UserIDString ?? "server_console", "randomai.npc.admin"))
            {
                Reply(player, "NoPermission");
                return;
            }

            try
            {
                configData = Config.ReadObject<ConfigData>();
                if (configData == null || !ValidateConfig())
                {
                    LoadDefaultConfig();
                }
                else
                {
                    Config.WriteObject(configData, true);
                }

                string message = Msg("ConfigReloaded", player?.UserIDString);
                if (args.Length > 0 && args[0].ToLower() == "details")
                {
                    message += Msg("ConfigReloadedDetailsHeader", player?.UserIDString);
                    foreach (var pair in configData.NpcMultipliers)
                    {
                        message += Msg("ConfigReloadedDetailsLine", player?.UserIDString,
                            pair.Key, pair.Value.MinSpeedMultiplier, pair.Value.MaxSpeedMultiplier,
                            pair.Value.MinHealthMultiplier, pair.Value.MaxHealthMultiplier);
                    }
                }

                if (player != null)
                {
                    SendReply(player, message);
                }
                else
                {
                    Puts(message);
                }
                Log("ReloadConfigCommand executed successfully.", "Verbose");
            }
            catch (Exception ex)
            {
                Reply(player, "ReloadConfigFailed", ex.Message);
                Log($"ReloadConfigCommand error: {ex}", "Error");
            }
        }

        [ChatCommand("npc.inspect"), Permission("randomai.npc.admin")]
        private void InspectNpcCommand(BasePlayer player, string command, string[] args)
        {
            if (player == null)
            {
                Puts(Msg("PlayerOnly", null));
                return;
            }

            if (!permission.UserHasPermission(player.UserIDString, "randomai.npc.admin"))
            {
                Reply(player, "NoPermission");
                return;
            }

            try
            {
                if (Physics.Raycast(player.eyes.HeadRay(), out var hit, 10f))
                {
                    var entity = hit.GetEntity() as BaseNpc;
                    if (entity != null && npcModifiers.TryGetValue(entity.net.ID, out var modifiers))
                    {
                        Reply(player, "NpcInspectInfo", entity.ShortPrefabName, entity.net.ID,
                            modifiers.SpeedMultiplier, modifiers.OriginalSpeed,
                            modifiers.HealthMultiplier, modifiers.OriginalMaxHealth);
                        Log($"InspectNpcCommand: Inspected NPC {entity.ShortPrefabName} (ID: {entity.net.ID})", "Verbose");
                        return;
                    }
                    Reply(player, "NpcNotFound");
                }
                else
                {
                    Reply(player, "NoNpcInRange");
                }
                Log("InspectNpcCommand: No NPC hit by raycast.", "Verbose");
            }
            catch (Exception ex)
            {
                Reply(player, "InspectFailed", ex.Message);
                Log($"InspectNpcCommand error: {ex}", "Error");
            }
        }
    }
}
