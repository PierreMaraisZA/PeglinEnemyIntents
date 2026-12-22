using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

namespace PeglinEnemyIntents
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        // BepInEx names the config file after the GUID, so this gives BepInEx/config/PeglinEnemyIntents.cfg.
        public const string Guid = "PeglinEnemyIntents";
        public const string Name = "PeglinEnemyIntents";
        public const string Version = "1.0.0";

        /// <summary>The Peglin version this mod was built and tested against (Unity's Application.version).</summary>
        public const string SupportedGameVersion = "2.0.20";

        internal static ManualLogSource Log;

        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<KeyboardShortcut> ToggleKey;
        internal static ConfigEntry<bool> ShowMoveIntents;
        internal static ConfigEntry<bool> ShowIncoming;
        internal static ConfigEntry<bool> Bob;
        internal static ConfigEntry<float> Scale;
        internal static ConfigEntry<float> OffsetX;
        internal static ConfigEntry<float> OffsetY;
        internal static ConfigEntry<bool> EnableLogging;
        internal static ConfigEntry<bool> LogPredictions;

        private void Awake()
        {
            Log = Logger;

            Enabled = Config.Bind("General", "Enabled", true,
                "Show each enemy's next move above its head during your turn.");
            ToggleKey = Config.Bind("General", "ToggleKey", new KeyboardShortcut(KeyCode.F10),
                "Turn the intents on and off in game.");
            ShowMoveIntents = Config.Bind("General", "ShowMoveIntents", true,
                "Show a faded icon over enemies that will only walk forward.");
            ShowIncoming = Config.Bind("General", "ShowIncoming", true,
                "Show the total damage coming at Peglin this turn, and how much Ballwark blocks, above Peglin.");
            Bob = Config.Bind("Look", "Bob", true,
                "Let the intent icons bob gently up and down.");
            Scale = Config.Bind("Look", "Scale", 1f,
                new ConfigDescription("Size of the intent icons and the incoming badge.", new AcceptableValueRange<float>(0.5f, 2f)));
            OffsetX = Config.Bind("Look", "OffsetX", 0f,
                new ConfigDescription("Move the intents left (negative) or right (positive), in pixels at 1920x1080.", new AcceptableValueRange<float>(-500f, 500f)));
            OffsetY = Config.Bind("Look", "OffsetY", 0f,
                new ConfigDescription("Move the intents down (negative) or up (positive), in pixels at 1920x1080.", new AcceptableValueRange<float>(-500f, 500f)));
            EnableLogging = Config.Bind("Logging", "EnableLogging", true,
                "Write informational messages (icons found, where the intents are drawn) to the BepInEx log.");
            LogPredictions = Config.Bind("Logging", "LogPredictions", false,
                "Write every enemy's predicted move to the BepInEx log as the enemies' turn starts, then what they actually did. Useful for reporting a wrong prediction.");

            CheckGameVersion();
            new HarmonyLib.Harmony(Guid).PatchAll();
            IntentHud.Ensure();
            Log.LogInfo($"{Name} {Version} loaded.");
        }

        /// <summary>Warns when Peglin isn't the version this mod was built for: it reads private battle fields.</summary>
        private void CheckGameVersion()
        {
            string gameVersion = Application.version;
            if (string.Equals(gameVersion, SupportedGameVersion, StringComparison.Ordinal))
            {
                return;
            }
            Log.LogWarning($"{Name} {Version} was built for Peglin v{SupportedGameVersion}, but this is Peglin v{gameVersion}. " +
                "Intents may be wrong or missing until the mod is updated for this game version.");
        }
    }
}
