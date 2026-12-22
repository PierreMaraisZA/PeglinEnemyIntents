using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PeglinEnemyIntents.Core
{
    /// <summary>The number beside an intent icon: a big part and an optional smaller suffix ("18" + " in 3").</summary>
    public struct IntentNumber
    {
        public IntentNumber(string main, string suffix)
        {
            Main = main ?? "";
            Suffix = suffix ?? "";
        }

        public string Main { get; }

        public string Suffix { get; }

        public bool IsEmpty => Main.Length == 0 && Suffix.Length == 0;
    }

    /// <summary>Icon choice, numbers and tooltip text for intents. Plain strings, so they can be tested.</summary>
    public static class IntentText
    {
        /// <summary>Total damage at which the attack icon steps up a size (sworb, double-edged sworb, worbhammer, eviscorbate).</summary>
        public static readonly int[] AttackTierSteps = { 10, 20, 30 };

        /// <summary>Damage as shown: rounded to a whole number, never below 0.</summary>
        public static int Whole(float value)
        {
            if (float.IsNaN(value) || value <= 0f)
            {
                return 0;
            }
            if (value >= int.MaxValue)
            {
                return int.MaxValue;
            }
            return (int)Math.Round(value, MidpointRounding.AwayFromZero);
        }

        public static string Format(float value) => Whole(value).ToString(CultureInfo.InvariantCulture);

        /// <summary>Attack size from 1 to 4, by total damage across all hits.</summary>
        public static int AttackTier(float damagePerHit, int hits)
        {
            long total = (long)Whole(damagePerHit) * Math.Max(1, hits);
            int tier = 1;
            foreach (int step in AttackTierSteps)
            {
                if (total >= step)
                {
                    tier++;
                }
            }
            return tier;
        }

        /// <summary>
        /// The icon for a part, as a key the plugin maps to a sprite: "melee1".."melee4", "ranged", "charging", "move",
        /// "buff", "heal", "debuff" (or "status:N" for a debuff that puts status N on Peglin), "summon", "special",
        /// "stunned", "unknown", or "" for nothing.
        /// </summary>
        public static string IconKey(IntentPart part)
        {
            if (part == null)
            {
                return "";
            }
            switch (part.Kind)
            {
                case IntentKind.Melee:
                    return "melee" + AttackTier(part.Amount, part.Hits).ToString(CultureInfo.InvariantCulture);
                case IntentKind.Ranged:
                    return "ranged";
                case IntentKind.Charging:
                    return "charging";
                case IntentKind.Move:
                    return "move";
                case IntentKind.Buff:
                    return "buff";
                case IntentKind.Heal:
                    return "heal";
                case IntentKind.Debuff:
                    return part.Statuses.Count > 0 ? "status:" + part.Statuses[0].Type.ToString(CultureInfo.InvariantCulture) : "debuff";
                case IntentKind.Summon:
                    return "summon";
                case IntentKind.Special:
                    return "special";
                case IntentKind.Stunned:
                    return "stunned";
                case IntentKind.Unknown:
                    return "unknown";
                default:
                    return "";
            }
        }

        /// <summary>The number beside a part's icon.</summary>
        public static IntentNumber Number(IntentPart part)
        {
            if (part == null)
            {
                return new IntentNumber("", "");
            }
            switch (part.Kind)
            {
                case IntentKind.Melee:
                case IntentKind.Ranged:
                    return new IntentNumber(Format(part.Amount), part.Hits > 1 ? "×" + part.Hits.ToString(CultureInfo.InvariantCulture) : "");
                case IntentKind.Charging:
                    string turns = " in " + part.Turns.ToString(CultureInfo.InvariantCulture);
                    if (part.ChargedKind == IntentKind.Melee || part.ChargedKind == IntentKind.Ranged)
                    {
                        string hits = part.Hits > 1 ? "×" + part.Hits.ToString(CultureInfo.InvariantCulture) : "";
                        return new IntentNumber(Format(part.Amount), hits + turns);
                    }
                    return new IntentNumber("", turns.TrimStart());
                case IntentKind.Buff:
                    return part.Amount > 0 ? new IntentNumber("+" + Format(part.Amount), "") : new IntentNumber("", "");
                case IntentKind.Heal:
                    return part.Amount > 0 ? new IntentNumber(Format(part.Amount), "") : new IntentNumber("", "");
                case IntentKind.Debuff:
                    if (part.Statuses.Count == 1 && part.Statuses[0].Intensity > 1)
                    {
                        return new IntentNumber(part.Statuses[0].Intensity.ToString(CultureInfo.InvariantCulture), "");
                    }
                    return new IntentNumber("", "");
                default:
                    return new IntentNumber("", "");
            }
        }

        /// <summary>
        /// Tooltip body: one sentence per part, then any Blind, Ballwark or max-HP notes.
        /// <paramref name="statusName"/> turns a StatusEffectType value into its in-game name.
        /// </summary>
        public static string Describe(Intent intent, Func<int, string> statusName)
        {
            if (intent == null)
            {
                return "";
            }
            var lines = new List<string>();
            foreach (IntentPart part in intent.Parts)
            {
                string line = DescribePart(part, statusName);
                if (line.Length > 0 && !lines.Contains(line))
                {
                    lines.Add(line);
                }
            }
            if (intent.Lethal)
            {
                lines.Clear();
                lines.Add("Swallows you whole: you die, whatever your HP and Ballwark.");
            }
            else if (HasDamage(intent))
            {
                if (intent.MissChance > 0f)
                {
                    int percent = Math.Max(1, Math.Min(100, (int)Math.Round(intent.MissChance * 100f, MidpointRounding.AwayFromZero)));
                    lines.Add($"Blind: {percent}% chance to miss.");
                }
                if (intent.DamagesMaxHp)
                {
                    lines.Add("Takes it from your max HP.");
                }
                else if (intent.Unblockable)
                {
                    lines.Add("Ignores Ballwark.");
                }
            }
            return string.Join("\n", lines);
        }

        private static bool HasDamage(Intent intent)
        {
            foreach (IntentPart part in intent.Parts)
            {
                if (part.IsAttack || (part.Kind == IntentKind.Charging && (part.ChargedKind == IntentKind.Melee || part.ChargedKind == IntentKind.Ranged)))
                {
                    return true;
                }
            }
            return false;
        }

        public static string DescribePart(IntentPart part, Func<int, string> statusName)
        {
            if (part == null)
            {
                return "";
            }
            if (!string.IsNullOrEmpty(part.Label) && part.Kind != IntentKind.Melee && part.Kind != IntentKind.Ranged)
            {
                return part.Label;
            }
            switch (part.Kind)
            {
                case IntentKind.Melee:
                    return Hits("Attacks", part.Amount, part.Hits);
                case IntentKind.Ranged:
                    return Hits("Shoots", part.Amount, part.Hits);
                case IntentKind.Charging:
                    string when = part.Turns <= 1 ? "this turn" : $"in {part.Turns} turns";
                    if (part.ChargedKind == IntentKind.Melee || part.ChargedKind == IntentKind.Ranged)
                    {
                        string verb = part.ChargedKind == IntentKind.Melee ? "attacks" : "shoots";
                        string damage = part.Hits > 1
                            ? $"{part.Hits} times for {Format(part.Amount)} damage each"
                            : $"for {Format(part.Amount)} damage";
                        return $"Charging up. Then {verb} {damage} {when}.";
                    }
                    return $"Charging up. Acts {when}.";
                case IntentKind.Move:
                    int slots = Whole(part.Amount);
                    return slots > 1 ? $"Moves forward {slots} spaces." : "Moves forward.";
                case IntentKind.Buff:
                    return part.Amount > 0 ? $"Gives all enemies +{Format(part.Amount)} Strength." : "Buffs all enemies.";
                case IntentKind.Heal:
                    return part.Amount > 0 ? $"Heals damaged enemies for {Format(part.Amount)} HP." : "Heals damaged enemies.";
                case IntentKind.Debuff:
                    return DescribeDebuff(part, statusName);
                case IntentKind.Summon:
                    return "Summons more enemies.";
                case IntentKind.Special:
                    return "Does something special.";
                case IntentKind.Stunned:
                    return "Stunned. Skips its turn.";
                case IntentKind.Unknown:
                    return "Its next move can't be predicted.";
                default:
                    return "";
            }
        }

        private static string Hits(string verb, float damage, int hits)
        {
            if (hits > 1)
            {
                string times = hits == 2 ? "twice" : $"{hits} times";
                long total = (long)Whole(damage) * hits;
                return $"{verb} {times} for {Format(damage)} damage each ({total} total).";
            }
            return $"{verb} for {Format(damage)} damage.";
        }

        private static string DescribeDebuff(IntentPart part, Func<int, string> statusName)
        {
            if (part.Statuses.Count == 0)
            {
                return "Debuffs you.";
            }
            var names = new List<string>();
            int unnamed = 0;
            foreach (StatusApplication status in part.Statuses)
            {
                string name = SafeName(statusName, status.Type);
                if (name == null)
                {
                    unnamed++;
                }
                else
                {
                    names.Add(status.Intensity > 0 ? $"{status.Intensity.ToString(CultureInfo.InvariantCulture)} {name}" : name);
                }
            }
            if (names.Count == 0)
            {
                return "Debuffs you.";
            }
            // Statuses without a name are summed up once, rather than as "1 a debuff" each.
            if (unnamed > 0)
            {
                names.Add(unnamed > 1 ? "other debuffs" : "another debuff");
            }
            return "Gives you " + JoinAnd(names) + ".";
        }

        private static string SafeName(Func<int, string> statusName, int type)
        {
            string name = null;
            try
            {
                name = statusName?.Invoke(type);
            }
            catch (Exception)
            {
                name = null;
            }
            return string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        }

        public static string JoinAnd(IList<string> items)
        {
            if (items == null || items.Count == 0)
            {
                return "";
            }
            if (items.Count == 1)
            {
                return items[0];
            }
            var text = new StringBuilder();
            for (int i = 0; i < items.Count; i++)
            {
                if (i > 0)
                {
                    text.Append(i == items.Count - 1 ? " and " : ", ");
                }
                text.Append(items[i]);
            }
            return text.ToString();
        }
    }
}
