using HarmonyLib;

namespace PeglinEnemyIntents
{
    /// <summary>Logs predictions at the exact moment the enemies start acting, after Peglin's attack has landed.</summary>
    [HarmonyPatch(typeof(EnemyManager), nameof(EnemyManager.TakeTurns))]
    internal static class TakeTurnsPatch
    {
        private static void Prefix(EnemyManager __instance) => IntentHud.OnEnemyTurnStarting(__instance);
    }
}
