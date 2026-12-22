using System;
using System.Collections.Generic;

namespace PeglinEnemyIntents.Core
{
    /// <summary>What the coming enemy turn does to Peglin, for the badge by the health bar.</summary>
    public struct IncomingSummary
    {
        /// <summary>All damage from attacks landing this turn, before Ballwark.</summary>
        public long Total;

        /// <summary>How much of it Peglin's Ballwark soaks up.</summary>
        public long Blocked;

        /// <summary>Total minus Blocked: the HP Peglin loses if every hit lands.</summary>
        public long HpLoss;

        /// <summary>Part of the total taken from max HP instead.</summary>
        public long MaxHpLoss;

        /// <summary>At least one attack may miss (Blind), so this is the most it can be.</summary>
        public bool MayMiss;

        /// <summary>An attack this turn kills Peglin outright (the demon wall's bite).</summary>
        public bool Lethal;

        public int Attackers;

        public bool Any => Total > 0;
    }

    public static class IncomingDamage
    {
        /// <summary>
        /// Adds up every attack landing on the coming turn (charging attacks still to come are left out) and applies
        /// Ballwark the way PlayerHealthController.Damage does: each blockable hit uses up Ballwark until it runs out;
        /// unblockable and max-HP hits skip it. Relics that change damage on the fly (dodges, halving, preventing the
        /// first hit) aren't counted, and the badge's tooltip says so.
        /// </summary>
        public static IncomingSummary Sum(IEnumerable<Intent> intents, float ballwark)
        {
            var summary = new IncomingSummary();
            if (intents == null)
            {
                return summary;
            }
            long armour = Math.Max(0, IntentText.Whole(ballwark));
            foreach (Intent intent in intents)
            {
                if (intent == null)
                {
                    continue;
                }
                bool attacked = false;
                foreach (IntentPart part in intent.Parts)
                {
                    if (!LandsThisTurn(part))
                    {
                        continue;
                    }
                    long perHit = IntentText.Whole(part.Amount);
                    if (perHit <= 0)
                    {
                        continue;
                    }
                    attacked = true;
                    long damage = perHit * Math.Max(1, part.Hits);
                    summary.Total += damage;
                    if (intent.DamagesMaxHp)
                    {
                        summary.MaxHpLoss += damage;
                        continue;
                    }
                    long blocked = intent.Unblockable ? 0 : Math.Min(armour, damage);
                    armour -= blocked;
                    summary.Blocked += blocked;
                    summary.HpLoss += damage - blocked;
                }
                if (attacked)
                {
                    summary.Attackers++;
                    summary.Lethal |= intent.Lethal;
                    if (intent.MissChance > 0f)
                    {
                        summary.MayMiss = true;
                    }
                }
            }
            return summary;
        }

        /// <summary>An attack, or a charged attack due on the coming turn (a provider's "charging 12 1").</summary>
        private static bool LandsThisTurn(IntentPart part)
        {
            if (part.IsAttack)
            {
                return true;
            }
            return part.Kind == IntentKind.Charging && part.Turns <= 1
                && (part.ChargedKind == IntentKind.Melee || part.ChargedKind == IntentKind.Ranged);
        }

        public static string Describe(IncomingSummary summary)
        {
            if (!summary.Any)
            {
                return "No attacks this turn.";
            }
            var lines = new List<string> { $"{summary.Total} damage this turn." };
            if (summary.Lethal)
            {
                lines.Add("One of these attacks kills you outright.");
            }
            if (summary.Blocked > 0)
            {
                lines.Add($"Ballwark blocks {summary.Blocked}, so you lose {summary.HpLoss} HP.");
            }
            else if (summary.HpLoss > 0)
            {
                lines.Add($"You lose {summary.HpLoss} HP.");
            }
            if (summary.MaxHpLoss > 0)
            {
                lines.Add($"{summary.MaxHpLoss} of it comes off your max HP.");
            }
            if (summary.MayMiss)
            {
                lines.Add("Blinded enemies may miss.");
            }
            lines.Add("Dodges and damage relics aren't counted.");
            return string.Join("\n", lines);
        }
    }
}
