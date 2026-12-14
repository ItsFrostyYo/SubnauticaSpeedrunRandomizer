using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ItsFrosti.SpeedrunRandomizer
{
    [HarmonyPatch(typeof(TimeCapsule), "Start")]
    internal static class DisableTimeCapsuleSpawnPatch
    {
        private static bool Prefix(TimeCapsule __instance)
        {
            UnityEngine.Object.Destroy(__instance.gameObject);
            return false;
        }
    }

    [HarmonyPatch(typeof(LootDistributionData), "Load")]
    internal static class RemoveTimeCapsulesFromSpawnTablesPatch
    {
        private static void Postfix(LootDistributionData __result)
        {
            if (__result == null || __result.srcDistribution == null || __result.dstDistribution == null ||
                UWE.WorldEntityDatabase.main == null) return;

            var capsuleIds = new HashSet<string>();
            foreach (string classId in __result.srcDistribution.Keys) {
                UWE.WorldEntityInfo info;
                if (UWE.WorldEntityDatabase.TryGetInfo(classId, out info) && info.techType == TechType.TimeCapsule)
                    capsuleIds.Add(classId);
            }
            foreach (string classId in capsuleIds) __result.srcDistribution.Remove(classId);
            foreach (LootDistributionData.DstData destination in __result.dstDistribution.Values)
                destination.prefabs.RemoveAll(prefab => capsuleIds.Contains(prefab.classId));
        }
    }

    [HarmonyPatch(typeof(RandomStart), "GetRandomStartPoint")]
    internal static class SpawnPatch
    {
        private static bool Prefix(ref Vector3 __result, out UnityRandomState __state)
        {
            __state = null;
            RunData run = RunManager.Current;
            if (run == null) return true;
            if (run.Spawn) { __result = SpawnRandomizer.Resolve(run); return false; }
            __state = new UnityRandomState(SeedRandom.Domain(run.Seed, "vanilla-lifepod-v1"));
            return true;
        }
        private static Exception Finalizer(Exception __exception, UnityRandomState __state)
        {
            if (__state != null) __state.Dispose();
            return __exception;
        }
    }
    [HarmonyPatch(typeof(CSVEntitySpawner), "GetPrefabForSlot")]
    internal static class EntityChoicePatch
    {
        private static void Prefix(IEntitySlot slot, ref bool filterKnown, out UnityRandomState __state)
        {
            __state = null;
            if (RunManager.Current == null) return;
            // Known-fragment filtering otherwise makes spawns depend on discovery order, even with a seed.
            if (RunManager.Current.GenerationVersion < 9) filterKnown = false;
            __state = new UnityRandomState(SlotKeys.Get(slot));
        }
        private static void Postfix(IEntitySlot slot, ref EntitySlot.Filler __result)
        {
            RunData run = RunManager.Current;
            if (run == null) return;
            if (run.Blueprints) BlueprintRandomizer.ReplaceFiller(slot, ref __result);
            __result.classId = LeviathanHabitats.Replace(run, __result.classId);
            UWE.WorldEntityInfo info;
            if (!string.IsNullOrEmpty(__result.classId) && run.ExtraMappings.Count > 0 && ExtraRandomizer.Natural((int)slot.GetBiomeType()) &&
                UWE.WorldEntityDatabase.TryGetInfo(__result.classId, out info) && ExtraRandomizer.UsesNativeSlot(run, info.techType))
                __result.classId = ExtraRandomizer.MapAuthored(__result.classId, SlotKeys.Get(slot));
        }
        private static Exception Finalizer(Exception __exception, UnityRandomState __state)
        {
            if (__state != null) __state.Dispose();
            return __exception;
        }
    }
    [HarmonyPatch(typeof(EntitySlotsPlaceholder), "Spawn")]
    internal static class PlaceholderPatch
    {
        private static void Prefix(EntitySlotsPlaceholder __instance, out UnityRandomState __state)
        {
            __state = null;
            if (RunManager.Current == null) return;
            SlotKeys.Register(__instance);
            __state = new UnityRandomState(SlotKeys.Component(__instance, "placeholder-offsets-v1"));
        }
        private static Exception Finalizer(Exception __exception, EntitySlotsPlaceholder __instance, UnityRandomState __state)
        {
            if (__state != null) { __state.Dispose(); SlotKeys.Remove(__instance); }
            return __exception;
        }
    }
    [HarmonyPatch(typeof(EntitySlot), "SpawnVirtualEntities")]
    internal static class LiveSlotPatch
    {
        private static void Prefix(EntitySlot __instance, out UnityRandomState __state)
        {
            __state = RunManager.Current == null ? null : new UnityRandomState(SlotKeys.Get(__instance));
        }
        private static Exception Finalizer(Exception __exception, UnityRandomState __state)
        {
            if (__state != null) __state.Dispose();
            return __exception;
        }
    }

    [HarmonyPatch(typeof(Poop), "Perform")]
    internal static class SeaTreaderOutcropPatch
    {
        private static void Prefix(Poop __instance)
        {
            RunData run = RunManager.Current;
            if (run == null || __instance.recourcePrefab == null) return;

            // Sea Treaders use the Poop action's resource prefab for their stepped-out
            // outcrop. The vanilla prefab is Shale; reuse the run's seeded outcrop
            // permutation so this source follows the same mapping as world outcrops.
            TechType replacement;
            if (!run.ExtraMappings.TryGetValue(TechType.ShaleChunk, out replacement) ||
                CraftData.GetTechType(__instance.recourcePrefab) != TechType.ShaleChunk) return;

            GameObject prefab = CraftData.GetPrefabForTechType(replacement, false);
            if (prefab != null) __instance.recourcePrefab = prefab;
        }
    }
}
