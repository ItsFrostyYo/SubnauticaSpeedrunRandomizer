using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using UWE;
using Object = UnityEngine.Object;
using UnityEngine;

namespace ItsFrosti.SpeedrunRandomizer
{
    [HarmonyPatch(typeof(CSVEntitySpawner), "GetPrefabForSlot")]
    internal static class NativeFragmentReweighting
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var field = AccessTools.Field(typeof(WorldEntityInfo), "techType");
            int found = 0;
            foreach (CodeInstruction instruction in instructions) {
                if (instruction.opcode == OpCodes.Ldfld && Equals(instruction.operand, field)) {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(NativeFragmentReweighting), "EffectiveTechType");
                    found++;
                }
                yield return instruction;
            }
            if (found != 1) throw new InvalidOperationException("Expected one native fragment weighting lookup.");
        }

        internal static TechType EffectiveTechType(WorldEntityInfo info)
        {
            RunData run = RunManager.Current;
            if (run == null || run.GenerationVersion < 9 || !run.Blueprints) return info.techType;
            return NativeFragmentHabitats.EffectiveFamily(run, info);
        }
    }

    [HarmonyPatch(typeof(BlueprintHandTarget), "Start")]
    internal static class DataboxPatch
    {
        private static void Prefix(BlueprintHandTarget __instance)
        {
            TechType mapped = BlueprintRandomizer.MapDatabox(__instance.unlockTechType);
            if (mapped == __instance.unlockTechType) return;
            __instance.unlockTechType = mapped;
            // Native Start builds both normal and already-unlocked tooltips from the new blueprint.
            __instance.primaryTooltip = null;
            __instance.secondaryTooltip = null;
        }
    }

    [HarmonyPatch(typeof(DataboxSpawner), "Start")]
    internal static class DataboxSpawnerPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var contains = AccessTools.Method(typeof(KnownTech), "Contains", new[] { typeof(TechType) });
            int found = 0;
            foreach (CodeInstruction instruction in instructions) {
                if (instruction.Calls(contains)) {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(DataboxSpawnerPatch), "ContainsAssignedBlueprint");
                    found++;
                }
                yield return instruction;
            }
            if (found != 1) throw new InvalidOperationException("Expected one native databox eligibility check.");
        }

        internal static bool ContainsAssignedBlueprint(TechType original)
        {
            return KnownTech.Contains(BlueprintRandomizer.MapDatabox(original));
        }
    }

    [HarmonyPatch(typeof(TechFragment), "GetRandomTech")]
    internal static class GenericFragmentPatch
    {
        private static void Prefix(TechFragment __instance, out UnityRandomState __state)
        {
            __state = RunManager.Current == null ? null : new UnityRandomState(SlotKeys.Component(__instance, "tech-fragment-v1"));
        }
        private static void Postfix(ref TechType __result)
        {
            RunData run = RunManager.Current;
            if (run != null && run.GenerationVersion >= 9) {
                GameObject source = CraftData.GetPrefabForTechType(__result, false);
                if (source == null) return;
                PrefabIdentifier id = source.GetComponent<PrefabIdentifier>();
                if (id == null) return;
                string replacement = NativeFragmentHabitats.Replace(run, id.ClassId, 0);
                if (replacement == id.ClassId) return;
                TechType target = NativeFragmentHabitats.Family(replacement, WorldEntityDatabase.main.infos);
                if (CraftData.GetPrefabForTechType(target, false) != null) __result = target;
                return;
            }
            __result = BlueprintRandomizer.MapFragment(__result);
        }
        private static System.Exception Finalizer(System.Exception __exception, UnityRandomState __state)
        {
            if (__state != null) __state.Dispose();
            return __exception;
        }
    }
}
