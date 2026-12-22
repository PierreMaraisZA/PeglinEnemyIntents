using System;
using System.Collections.Generic;
using Battle.Enemies;
using PeglinEnemyIntents.Core;

namespace PeglinEnemyIntents
{
    /// <summary>
    /// For other mods (find it by simple type name in this plugin's assembly, GUID "PeglinEnemyIntents"). Intents are plain
    /// text specs, described on <see cref="IntentSpec"/>: "melee 12", "ranged 3x2", "charging 18 3", "buff 1",
    /// "debuff Blind:2", "summon", "special|Rings the bell.", parts joined with " + ". Every registration takes the
    /// caller's GUID; registering again replaces it; callbacks that throw are logged once and treated as no opinion.
    /// Main thread only. With nothing registered the mod behaves exactly as it does on its own.
    /// </summary>
    public static class IntentsApi
    {
        private static readonly GuidRegistry<Func<Enemy, string>> Providers =
            new GuidRegistry<Func<Enemy, string>>("intent provider", ModLog.Warn);

        private static readonly GuidRegistry<Func<bool>> VisibilityFilters =
            new GuidRegistry<Func<bool>>("intent visibility filter", ModLog.Warn);

        // Logged once per provider, so one returning ever-changing bad specs can't fill the log or this set.
        private static readonly HashSet<Func<Enemy, string>> LoggedBadProviders = new HashSet<Func<Enemy, string>>();

        public static int ApiVersion => 1;

        /// <summary>
        /// Supplies the intent for enemies you know better than the mod does (your own enemies, a custom boss).
        /// Return a spec, or null for no opinion. The first registered provider with an answer wins; an invalid spec is
        /// logged once and ignored. "none" hides that enemy's intent.
        /// </summary>
        public static void SetIntentProvider(string guid, Func<Enemy, string> provider) => Providers.Set(guid, provider);

        /// <summary>Return false to hide all intents and the incoming-damage badge (for example during your own cutscene).</summary>
        public static void SetVisibilityFilter(string guid, Func<bool> show) => VisibilityFilters.Set(guid, show);

        /// <summary>The intent shown for an enemy right now as a spec, or null if it has none on screen.</summary>
        public static string GetIntent(Enemy enemy)
        {
            Intent intent = IntentHud.CurrentIntent(enemy);
            return intent == null ? null : IntentSpec.Format(intent, type => IntentHud.StatusEnumName(type));
        }

        /// <summary>True while the intents are on screen.</summary>
        public static bool IntentsShown => IntentHud.Shown;

        public static void RemoveAll(string guid)
        {
            Providers.RemoveAll(guid);
            VisibilityFilters.RemoveAll(guid);
        }

        internal static bool AllowsIntents()
        {
            bool hidden = VisibilityFilters.Any(filter => !filter());
            return !hidden;
        }

        /// <summary>A provider's intent for this enemy, or null when none has an opinion.</summary>
        internal static Intent Provided(Enemy enemy)
        {
            if (Providers.Count == 0 || enemy == null)
            {
                return null;
            }
            Intent result = null;
            Providers.Any(provider =>
            {
                string spec = provider(enemy);
                if (spec == null)
                {
                    return false;
                }
                Intent parsed = IntentSpec.Parse(spec, GameReader.StatusType, out string error);
                if (parsed == null)
                {
                    if (LoggedBadProviders.Add(provider))
                    {
                        ModLog.Warn($"An intent provider gave '{spec}' for {enemy.name}, which can't be read ({error}); bad specs from it are ignored (only the first is logged).");
                    }
                    return false;
                }
                result = parsed;
                return true;
            });
            return result;
        }
    }
}
