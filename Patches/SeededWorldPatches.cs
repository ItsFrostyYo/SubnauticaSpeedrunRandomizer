using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ItsFrosti.SpeedrunRandomizer
{
    // One-shot generation and resource rolls use isolated location-based streams, following Set Seed's flow.
    // Deliberately excludes coroutine bodies and ongoing creature AI: scoping just coroutine creation does not seed it.
    [HarmonyPatch]
    internal static class SeededWorldPatches
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            string[,] targets = {
                { "SpawnRandom", "Start" }, { "SpawnRandomChild", "Start" }, { "RandomModel", "Start" },
                { "SpawnStoredLoot", "SpawnRandomStoredItems" }, { "BreakableResource", "BreakIntoResources" },
                { "CrashedShipExploder", "SetExplodeTime" }, { "ScaleVariance", "Start" }
            };
            for (int i = 0; i < targets.GetLength(0); i++)
            {
                Type type = AccessTools.TypeByName(targets[i, 0]);
                MethodInfo method = AccessTools.Method(type, targets[i, 1]);
                if (method == null || method.ReturnType != typeof(void))
                    throw new MissingMethodException("Expected build-247 generation method: " + targets[i, 0] + "." + targets[i, 1]);
                yield return method;
            }
        }
        private static void Prefix(Component __instance, MethodBase __originalMethod, out UnityRandomState __state)
        {
            __state = RunManager.Current == null ? null : new UnityRandomState(SlotKeys.Component(__instance,
                "world-v1/" + __originalMethod.DeclaringType.FullName + "/" + __originalMethod.Name));
        }
        private static Exception Finalizer(Exception __exception, UnityRandomState __state)
        {
            if (__state != null) __state.Dispose();
            return __exception;
        }
    }
}
