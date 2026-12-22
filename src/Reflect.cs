using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace PeglinEnemyIntents
{
    /// <summary>
    /// Reads the game's private fields by name, cached per type. A field a game update renamed or removed reads as the
    /// fallback and is logged once, so one missing field degrades one detail instead of breaking every intent.
    /// </summary>
    internal static class Reflect
    {
        private static readonly Dictionary<(Type, string), FieldInfo> Fields = new Dictionary<(Type, string), FieldInfo>();
        private static readonly HashSet<string> Missing = new HashSet<string>();

        public static T Get<T>(object instance, string field, T fallback = default)
        {
            if (instance == null)
            {
                return fallback;
            }
            return Read(instance.GetType(), instance, field, fallback);
        }

        public static T GetStatic<T>(Type type, string field, T fallback = default) => Read(type, null, field, fallback);

        private static T Read<T>(Type type, object instance, string field, T fallback)
        {
            FieldInfo info = Find(type, field);
            if (info == null)
            {
                return fallback;
            }
            try
            {
                object value = info.GetValue(instance);
                return value is T typed ? typed : fallback;
            }
            catch (Exception e)
            {
                LogOnce($"{type.Name}.{field}", $"couldn't be read ({e.GetType().Name}: {e.Message})");
                return fallback;
            }
        }

        private static FieldInfo Find(Type type, string field)
        {
            if (Fields.TryGetValue((type, field), out FieldInfo cached))
            {
                return cached;
            }
            FieldInfo info = AccessTools.Field(type, field);
            Fields[(type, field)] = info;
            if (info == null)
            {
                LogOnce($"{type.Name}.{field}", "is missing in this version of Peglin; that detail is skipped");
            }
            return info;
        }

        private static void LogOnce(string key, string problem)
        {
            if (Missing.Add(key))
            {
                ModLog.Warn($"Game field {key} {problem}.");
            }
        }
    }
}
