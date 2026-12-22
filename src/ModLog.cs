namespace PeglinEnemyIntents
{
    internal static class ModLog
    {
        public static void Info(string message)
        {
            if (Plugin.EnableLogging == null || Plugin.EnableLogging.Value)
            {
                Plugin.Log?.LogInfo(message);
            }
        }

        public static void Warn(string message) => Plugin.Log?.LogWarning(message);

        public static void Error(string message) => Plugin.Log?.LogError(message);
    }
}
