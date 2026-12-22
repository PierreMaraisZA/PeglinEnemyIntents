using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PeglinEnemyIntents.Core
{
    /// <summary>
    /// The plain-text form of an intent that other mods use through IntentsApi, so they need no types from this mod.
    /// <para>
    /// Parts are joined with " + ", the first is the main icon. Each part is a kind and its numbers:
    /// <c>melee 12</c>, <c>ranged 3x2</c>, <c>charging 18 3</c> (damage, turns until it lands, optional
    /// <c>ranged</c>; <c>charging 3</c> alone has no damage), <c>move 1</c>, <c>buff 2</c>, <c>heal 30</c>,
    /// <c>debuff Blind:2 Poison</c> (status names or numbers, optional intensity), <c>summon</c>, <c>special</c>,
    /// <c>stunned</c>, <c>unknown</c>, <c>none</c>. Text after a "|" in a part replaces its tooltip line, except for
    /// <c>melee</c> and <c>ranged</c>, whose line always gives the damage; a label can't contain " + ".
    /// Kinds are case-insensitive; an unknown kind or a bad number makes the whole spec invalid.
    /// </para>
    /// </summary>
    public static class IntentSpec
    {
        private static readonly Dictionary<string, IntentKind> Kinds = new Dictionary<string, IntentKind>(StringComparer.OrdinalIgnoreCase)
        {
            { "none", IntentKind.None },
            { "melee", IntentKind.Melee },
            { "ranged", IntentKind.Ranged },
            { "charging", IntentKind.Charging },
            { "move", IntentKind.Move },
            { "buff", IntentKind.Buff },
            { "heal", IntentKind.Heal },
            { "debuff", IntentKind.Debuff },
            { "summon", IntentKind.Summon },
            { "special", IntentKind.Special },
            { "stunned", IntentKind.Stunned },
            { "unknown", IntentKind.Unknown },
        };

        /// <summary>
        /// Reads a spec. Returns null for null, empty or invalid text (with the reason in <paramref name="error"/>).
        /// <paramref name="statusType"/> turns a status name into its StatusEffectType value (null if unknown).
        /// </summary>
        public static Intent Parse(string spec, Func<string, int?> statusType, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(spec))
            {
                error = "empty";
                return null;
            }
            Intent intent = null;
            foreach (string rawPart in spec.Split(new[] { " + " }, StringSplitOptions.None))
            {
                IntentPart part = ParsePart(rawPart, statusType, out error);
                if (part == null)
                {
                    return null;
                }
                if (intent == null)
                {
                    intent = new Intent(part);
                }
                else
                {
                    intent.Extras.Add(part);
                }
            }
            return intent;
        }

        private static IntentPart ParsePart(string raw, Func<string, int?> statusType, out string error)
        {
            error = null;
            string label = "";
            int bar = raw.IndexOf('|');
            if (bar >= 0)
            {
                label = raw.Substring(bar + 1).Trim();
                raw = raw.Substring(0, bar);
            }
            string[] words = raw.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
            {
                error = "a part has no kind";
                return null;
            }
            if (!Kinds.TryGetValue(words[0], out IntentKind kind))
            {
                error = $"unknown kind '{words[0]}'";
                return null;
            }
            var part = new IntentPart { Kind = kind, Label = label };
            switch (kind)
            {
                case IntentKind.Melee:
                case IntentKind.Ranged:
                    if (words.Length != 2 || !TryDamage(words[1], out float damage, out int hits))
                    {
                        error = $"'{raw.Trim()}' needs one damage value like 12 or 3x2";
                        return null;
                    }
                    part.Amount = damage;
                    part.Hits = hits;
                    return part;
                case IntentKind.Charging:
                    return ParseCharging(part, words, raw, out error);
                case IntentKind.Move:
                case IntentKind.Buff:
                case IntentKind.Heal:
                    if (words.Length > 2)
                    {
                        error = $"'{raw.Trim()}' takes at most one number";
                        return null;
                    }
                    if (words.Length == 2)
                    {
                        if (!TryNumber(words[1], out float amount))
                        {
                            error = $"'{words[1]}' isn't a number";
                            return null;
                        }
                        part.Amount = amount;
                    }
                    else if (kind == IntentKind.Move)
                    {
                        part.Amount = 1;
                    }
                    return part;
                case IntentKind.Debuff:
                    for (int i = 1; i < words.Length; i++)
                    {
                        StatusApplication status = ParseStatus(words[i], statusType, out error);
                        if (status == null)
                        {
                            return null;
                        }
                        part.Statuses.Add(status);
                    }
                    return part;
                default:
                    if (words.Length > 1)
                    {
                        error = $"'{words[0]}' takes no numbers";
                        return null;
                    }
                    return part;
            }
        }

        private static IntentPart ParseCharging(IntentPart part, string[] words, string raw, out string error)
        {
            error = null;
            part.ChargedKind = IntentKind.None;
            var numbers = new List<string>();
            for (int i = 1; i < words.Length; i++)
            {
                if (string.Equals(words[i], "ranged", StringComparison.OrdinalIgnoreCase))
                {
                    part.ChargedKind = IntentKind.Ranged;
                }
                else if (string.Equals(words[i], "melee", StringComparison.OrdinalIgnoreCase))
                {
                    part.ChargedKind = IntentKind.Melee;
                }
                else
                {
                    numbers.Add(words[i]);
                }
            }
            if (numbers.Count == 1)
            {
                if (!int.TryParse(numbers[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int turns) || turns < 1)
                {
                    error = $"'{numbers[0]}' isn't a number of turns (1 or more)";
                    return null;
                }
                part.Turns = turns;
                return part;
            }
            if (numbers.Count == 2)
            {
                if (!TryDamage(numbers[0], out float damage, out int hits))
                {
                    error = $"'{numbers[0]}' isn't a damage value like 12 or 3x2";
                    return null;
                }
                if (!int.TryParse(numbers[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int turns) || turns < 1)
                {
                    error = $"'{numbers[1]}' isn't a number of turns (1 or more)";
                    return null;
                }
                part.Amount = damage;
                part.Hits = hits;
                part.Turns = turns;
                if (part.ChargedKind == IntentKind.None)
                {
                    part.ChargedKind = IntentKind.Melee;
                }
                return part;
            }
            error = $"'{raw.Trim()}' needs 'charging <turns>' or 'charging <damage> <turns>'";
            return null;
        }

        private static StatusApplication ParseStatus(string word, Func<string, int?> statusType, out string error)
        {
            error = null;
            string name = word;
            int intensity = 1;
            int colon = word.IndexOf(':');
            if (colon >= 0)
            {
                name = word.Substring(0, colon);
                if (!int.TryParse(word.Substring(colon + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out intensity) || intensity < 0)
                {
                    error = $"'{word}' has a bad intensity";
                    return null;
                }
            }
            int type;
            if (int.TryParse(name, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number))
            {
                type = number;
            }
            else
            {
                int? resolved = null;
                try
                {
                    resolved = statusType?.Invoke(name);
                }
                catch (Exception)
                {
                    resolved = null;
                }
                if (resolved == null)
                {
                    error = $"unknown status '{name}'";
                    return null;
                }
                type = resolved.Value;
            }
            return new StatusApplication(type, intensity);
        }

        /// <summary>More hits than this is a mistake in the spec.</summary>
        private const int MaxHits = 999;

        private static bool TryDamage(string word, out float damage, out int hits)
        {
            hits = 1;
            int x = word.IndexOfAny(new[] { 'x', 'X', '×' });
            string damageText = x >= 0 ? word.Substring(0, x) : word;
            if (!TryNumber(damageText, out damage))
            {
                return false;
            }
            if (x >= 0)
            {
                if (!int.TryParse(word.Substring(x + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out hits) || hits < 1 || hits > MaxHits)
                {
                    return false;
                }
            }
            return true;
        }

        private static bool TryNumber(string word, out float value)
        {
            bool ok = float.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
            return ok && !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0f;
        }

        /// <summary>Writes an intent as a spec. Status types are written as numbers unless <paramref name="statusName"/> names them.</summary>
        public static string Format(Intent intent, Func<int, string> statusName = null)
        {
            if (intent == null)
            {
                return "none";
            }
            var parts = new List<string>();
            foreach (IntentPart part in intent.Parts)
            {
                parts.Add(FormatPart(part, statusName));
            }
            return string.Join(" + ", parts);
        }

        private static string FormatPart(IntentPart part, Func<int, string> statusName)
        {
            var text = new StringBuilder(part.Kind.ToString().ToLowerInvariant());
            switch (part.Kind)
            {
                case IntentKind.Melee:
                case IntentKind.Ranged:
                    text.Append(' ').Append(Damage(part));
                    break;
                case IntentKind.Charging:
                    if (part.ChargedKind == IntentKind.Melee || part.ChargedKind == IntentKind.Ranged)
                    {
                        text.Append(' ').Append(Damage(part));
                    }
                    text.Append(' ').Append(part.Turns.ToString(CultureInfo.InvariantCulture));
                    if (part.ChargedKind == IntentKind.Ranged)
                    {
                        text.Append(" ranged");
                    }
                    break;
                case IntentKind.Move:
                case IntentKind.Buff:
                case IntentKind.Heal:
                    if (part.Amount > 0)
                    {
                        text.Append(' ').Append(Number(part.Amount));
                    }
                    break;
                case IntentKind.Debuff:
                    foreach (StatusApplication status in part.Statuses)
                    {
                        string name = null;
                        try
                        {
                            name = statusName?.Invoke(status.Type);
                        }
                        catch (Exception)
                        {
                            name = null;
                        }
                        if (string.IsNullOrEmpty(name) || name.IndexOfAny(new[] { ' ', ':', '|', '+' }) >= 0)
                        {
                            name = status.Type.ToString(CultureInfo.InvariantCulture);
                        }
                        text.Append(' ').Append(name).Append(':').Append(status.Intensity.ToString(CultureInfo.InvariantCulture));
                    }
                    break;
            }
            // A label can't hold " + ": Parse would read it as the next part.
            if (!string.IsNullOrEmpty(part.Label) && part.Label.IndexOf(" + ", StringComparison.Ordinal) < 0)
            {
                text.Append('|').Append(part.Label);
            }
            return text.ToString();
        }

        private static string Damage(IntentPart part)
        {
            string damage = Number(part.Amount);
            return part.Hits > 1 ? damage + "x" + part.Hits.ToString(CultureInfo.InvariantCulture) : damage;
        }

        private static string Number(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
