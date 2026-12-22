using System;
using System.Collections.Generic;
using UnityEngine;

namespace PeglinEnemyIntents
{
    /// <summary>
    /// The intent icons are the game's own orb sprites, found by name among the sprites Peglin has loaded (every orb
    /// prefab is loaded at start-up). Nothing is shipped with the mod. A sprite a game update renames falls back to
    /// the unknown icon, then to no icon, rather than breaking.
    /// </summary>
    internal sealed class OrbIcons
    {
        /// <summary>Icon key (from IntentText.IconKey) to sprite names, best first.</summary>
        private static readonly Dictionary<string, string[]> Names = new Dictionary<string, string[]>
        {
            { "melee1", new[] { "sworb 0", "sworb" } },
            { "melee2", new[] { "double_edged_sworb 0", "double_edged_sworb" } },
            { "melee3", new[] { "worbhammer 0", "worbhammer" } },
            { "melee4", new[] { "eviscorbate", "eviscorbate 0" } },
            { "ranged", new[] { "signal_boostorb 0", "signal_boostorb", "go_for_the_icircle 0" } },
            { "charging", new[] { "lightning_orb 0", "lightning_orb" } },
            { "move", new[] { "best_foot_forwarb", "best_foot_forwarb 0" } },
            { "buff", new[] { "swoltorb", "swoltorb 0" } },
            { "heal", new[] { "doctorb 0", "doctorb" } },
            { "debuff", new[] { "toil_and_trouball", "toil_and_trouball 0" } },
            { "ballwark", new[] { "shield7 0", "shield7" } },
            { "summon", new[] { "necorbmancer", "necorbmancer 0" } },
            { "special", new[] { "Summonorb", "Summonorb 0" } },
            { "stunned", new[] { "ohmygorb 0", "ohmygorb" } },
            { "unknown", new[] { "mirrorb", "mirrorb 0" } },
        };

        private readonly Dictionary<string, Sprite> _byKey = new Dictionary<string, Sprite>();
        private readonly Func<int, Sprite> _statusIcon;
        private bool _loaded;
        private float _nextTry;
        private int _tries;

        /// <summary>Searches before settling for what was found (a game update may rename orbs; searching is slow).</summary>
        private const int MaxTries = 12;

        public OrbIcons(Func<int, Sprite> statusIcon)
        {
            _statusIcon = statusIcon;
        }

        /// <summary>The sprite for an icon key, or null if the game has none for it.</summary>
        public Sprite Get(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return null;
            }
            if (key.StartsWith("status:", StringComparison.Ordinal))
            {
                if (int.TryParse(key.Substring(7), out int type))
                {
                    Sprite status = SafeStatus(type);
                    if (status != null)
                    {
                        return status;
                    }
                }
                key = "debuff";
            }
            EnsureLoaded();
            if (_byKey.TryGetValue(key, out Sprite sprite) && sprite != null)
            {
                return sprite;
            }
            return _byKey.TryGetValue("unknown", out Sprite unknown) ? unknown : null;
        }

        private Sprite SafeStatus(int type)
        {
            try
            {
                return _statusIcon?.Invoke(type);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private void EnsureLoaded()
        {
            if (_loaded || Time.unscaledTime < _nextTry)
            {
                return;
            }
            // Search once; if orbs aren't loaded yet (very early in a session), try again a few seconds later.
            _nextTry = Time.unscaledTime + 5f;
            var wanted = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string[]> entry in Names)
            {
                foreach (string name in entry.Value)
                {
                    if (!wanted.ContainsKey(name))
                    {
                        wanted[name] = entry.Key;
                    }
                }
            }
            var found = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            foreach (Sprite sprite in Resources.FindObjectsOfTypeAll<Sprite>())
            {
                if (sprite != null && wanted.ContainsKey(sprite.name) && !found.ContainsKey(sprite.name))
                {
                    found[sprite.name] = sprite;
                }
            }
            var missing = new List<string>();
            foreach (KeyValuePair<string, string[]> entry in Names)
            {
                Sprite best = null;
                foreach (string name in entry.Value)
                {
                    if (found.TryGetValue(name, out best))
                    {
                        break;
                    }
                }
                if (best != null)
                {
                    _byKey[entry.Key] = best;
                }
                else
                {
                    missing.Add(entry.Key);
                }
            }
            // Loaded once most icons are there; until then retry (orbs load during the title screen), but only for about a
            // minute: after that, missing icons fall back to the unknown icon rather than rescanning every few seconds.
            _tries++;
            _loaded = missing.Count < Names.Count / 2 || _tries >= MaxTries;
            if (_loaded)
            {
                if (missing.Count > 0)
                {
                    ModLog.Warn($"No game sprite found for the {string.Join(", ", missing)} intent icon(s); they use the unknown icon instead.");
                }
                else
                {
                    ModLog.Info("Found every intent icon among the game's orb sprites.");
                }
            }
        }
    }
}
