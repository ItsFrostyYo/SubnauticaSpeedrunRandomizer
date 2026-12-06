using System;
using HarmonyLib;

namespace ItsFrosti.SpeedrunRandomizer
{
    [HarmonyPatch(typeof(PrefabPlaceholder), "Spawn")]
    internal static class AuthoredHabitatPatch
    {
        private static void Prefix(PrefabPlaceholder __instance, bool preview, out string __state)
        {
            __state = null;
            if (preview || string.IsNullOrEmpty(__instance.prefabClassId) || RunManager.Current == null) return;
            string original = __instance.prefabClassId;
            ulong key = SlotKeys.Component(__instance, "authored-habitats-v5");
            RunData run = RunManager.Current;
            string replacement = run.Blueprints && run.GenerationVersion >= 6 ? NativeFragmentHabitats.Replace(run, original, key) : original;
            if (replacement == original) replacement = ExtraRandomizer.MapAuthored(original, key);
            if (replacement == original) replacement = LeviathanHabitats.Replace(run, original);
            if (replacement == original) return;
            __state = original;
            __instance.prefabClassId = replacement;
        }

        private static Exception Finalizer(PrefabPlaceholder __instance, string __state, Exception __exception)
        {
            if (__state != null) __instance.prefabClassId = __state;
            return __exception;
        }
    }
}
