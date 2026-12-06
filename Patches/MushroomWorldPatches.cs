using System;
using System.IO;
using HarmonyLib;

namespace ItsFrosti.SpeedrunRandomizer
{
    [HarmonyPatch(typeof(CellManager), "LoadLegacyCellsFromStream")]
    internal static class LegacyMushroomWorldPatch
    {
        private static void Prefix(ref Stream stream, out Stream __state)
        {
            __state = null;
            RunData run = RunManager.Current;
            if (run == null || (!run.SwapMushrooms && run.Leviathans.Count == 0)) return;
            __state = stream;
            stream = MushroomSwap.SwapWorldBatch(run, stream);
        }

        private static Exception Finalizer(Stream __state, Exception __exception)
        {
            if (__state != null) __state.Dispose();
            return __exception;
        }
    }

    [HarmonyPatch(typeof(CellManager), "LoadCacheBatchCellsFromStream")]
    internal static class BakedMushroomWorldPatch
    {
        private static void Prefix(ref Stream stream, out Stream __state)
        {
            __state = null;
            RunData run = RunManager.Current;
            var file = stream as FileStream;
            if (run == null || (!run.SwapMushrooms && run.Leviathans.Count == 0) || file == null) return;
            // The game also reads saved player cells through this method. Only replace
            // IDs in the original shipped world, never in persisted player data.
            if (!MushroomSwap.IsShippedWorldFile(file.Name)) return;
            __state = MushroomSwap.SwapWorldBatch(run, stream);
            stream = __state;
        }

        private static Exception Finalizer(Stream __state, Exception __exception)
        {
            if (__state != null) __state.Dispose();
            return __exception;
        }
    }
}
