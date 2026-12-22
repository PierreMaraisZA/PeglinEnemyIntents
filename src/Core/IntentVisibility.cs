using System;

namespace PeglinEnemyIntents.Core
{
    /// <summary>When the intent icons are on screen.</summary>
    public static class IntentVisibility
    {
        /// <summary>
        /// Battle states (BattleController.BattleState names) in which enemies are acting or the battle is ending.
        /// Like Slay the Spire, intents hide while enemies take their turn and come back once the player's turn
        /// starts. Any state not listed (aiming, the ball in play, bombs, reloading, spawning) shows them.
        /// </summary>
        private static readonly string[] HiddenStates =
        {
            "ATTACKING",
            "AWAITING_ENEMY_MOVEMENT",
            "AWAITING_STATUS_EFFECT_ANIMATIONS",
            "AWAITING_ENEMY_CLEANUP",
            "AWAITING_POST_BATTLE_CONTROLLER",
            "NAVIGATION",
            "NAVIGATION_COMPLETE",
        };

        public static bool StateShowsIntents(string battleState)
        {
            if (string.IsNullOrEmpty(battleState))
            {
                return false;
            }
            foreach (string hidden in HiddenStates)
            {
                if (string.Equals(hidden, battleState, StringComparison.Ordinal))
                {
                    return false;
                }
            }
            return true;
        }

        /// <param name="enabled">The player's Enabled setting (toggled by the hotkey).</param>
        /// <param name="inBattle">A battle is running and its enemies are known.</param>
        /// <param name="battleState">BattleController.CurrentBattleState as text.</param>
        /// <param name="enemiesActing">EnemyManager.EnemiesActing.</param>
        /// <param name="allowedByMods">No other mod has hidden intents through IntentsApi.</param>
        /// <param name="menuOpen">The pause menu or a window that hides the game's own battle UI (deck, map, tutorial) is open.</param>
        public static bool Show(bool enabled, bool inBattle, string battleState, bool enemiesActing, bool allowedByMods, bool menuOpen = false)
        {
            return enabled && inBattle && allowedByMods && !menuOpen && !enemiesActing && StateShowsIntents(battleState);
        }
    }
}
