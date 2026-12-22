using System;
using System.Collections.Generic;
using Battle;
using Battle.Enemies;
using Battle.StatusEffects;
using PeglinEnemyIntents.Core;

namespace PeglinEnemyIntents
{
    /// <summary>
    /// With LogPredictions on, writes each enemy's predicted intent to the BepInEx log as the enemies' turn starts,
    /// then what they actually did, so a wrong prediction can be found from a log instead of a description.
    /// </summary>
    internal static class PredictionLog
    {
        private static bool _subscribed;

        private static bool On => Plugin.LogPredictions != null && Plugin.LogPredictions.Value;

        public static void Subscribe()
        {
            if (_subscribed)
            {
                return;
            }
            _subscribed = true;
            Enemy.OnEnemyAttack = (Enemy.EnemyAttacked)Delegate.Combine(Enemy.OnEnemyAttack, new Enemy.EnemyAttacked(Attacked));
            Enemy.OnAllEnemiesBuffed = (Enemy.BuffAllEnemies)Delegate.Combine(Enemy.OnAllEnemiesBuffed, new Enemy.BuffAllEnemies(Buffed));
            Enemy.OnEnemiesHealed = (Enemy.HealEnemies)Delegate.Combine(Enemy.OnEnemiesHealed, new Enemy.HealEnemies(Healed));
            EnemyManager.OnEnemyMoved = (EnemyManager.EnemyMoved)Delegate.Combine(EnemyManager.OnEnemyMoved, new EnemyManager.EnemyMoved(Moved));
            PlayerStatusEffectController.ExternalStatusEffectsAdditionRequest = (PlayerStatusEffectController.AddStatusEffects)Delegate.Combine(
                PlayerStatusEffectController.ExternalStatusEffectsAdditionRequest, new PlayerStatusEffectController.AddStatusEffects(Debuffed));
        }

        /// <summary>The handlers sit in the game's own delegates (before its damage and status handlers), so nothing may escape them.</summary>
        private static void Safe(Action log)
        {
            try
            {
                log();
            }
            catch (Exception)
            {
                // A log line isn't worth breaking the enemies' turn for.
            }
        }

        public static void Predictions(IReadOnlyDictionary<int, Enemy> enemies, IReadOnlyDictionary<int, Intent> intents, Func<int, string> statusName, IncomingSummary incoming)
        {
            if (!On)
            {
                return;
            }
            Plugin.Log.LogInfo($"[Predict] Enemy turn starting ({intents.Count} enemies). Incoming {incoming.Total}, blocked {incoming.Blocked}, HP loss {incoming.HpLoss}.");
            foreach (KeyValuePair<int, Intent> entry in intents)
            {
                enemies.TryGetValue(entry.Key, out Enemy enemy);
                string name = enemy != null ? enemy.name : entry.Key.ToString();
                Plugin.Log.LogInfo($"[Predict]   {name}: {IntentSpec.Format(entry.Value, statusName)}");
            }
        }

        private static void Attacked(float damage, bool melee, Enemy enemy, PlayerHealthController.DamageSource source, bool forceMaxHPDamage)
        {
            if (On)
            {
                Safe(() => Plugin.Log.LogInfo($"[Actual]   {(enemy != null ? enemy.name : "?")}: {(melee ? "melee" : "ranged")} {damage}{(forceMaxHPDamage ? " (max HP)" : "")}"));
            }
        }

        private static void Buffed(int amount)
        {
            if (On)
            {
                Safe(() => Plugin.Log.LogInfo($"[Actual]   an enemy buffed all enemies +{amount}"));
            }
        }

        private static void Healed(float amount)
        {
            if (On)
            {
                Safe(() => Plugin.Log.LogInfo($"[Actual]   an enemy healed enemies for {amount}"));
            }
        }

        private static void Moved(int from, int to, Enemy enemy)
        {
            if (On)
            {
                Safe(() => Plugin.Log.LogInfo($"[Actual]   {(enemy != null ? enemy.name : "?")}: move {from} -> {to}"));
            }
        }

        private static void Debuffed(StatusEffect[] statuses, StatusEffectSource source)
        {
            if (!On || statuses == null)
            {
                return;
            }
            Safe(() =>
            {
                var parts = new List<string>();
                foreach (StatusEffect status in statuses)
                {
                    if (status != null)
                    {
                        parts.Add($"{status.EffectType}:{status.Intensity}");
                    }
                }
                Plugin.Log.LogInfo($"[Actual]   Peglin gets {string.Join(" ", parts)} (from {source})");
            });
        }
    }
}
