using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace ItsFrosti.SpeedrunRandomizer
{
    // Same native F1 biome-label hook as SubnauticaSpeedrunningMod/UI/SeedDebugInfo.cs.
    [HarmonyPatch(typeof(TerrainDebugGUI), "OnGUI")]
    internal static class SeedDebugInfo
    {
        internal static string AppendSeed(string biomeFormat)
        {
            RunData run = RunManager.Current;
            return biomeFormat + "\nRandomizer seed: " + EscapeFormatValue(run == null ? "N/A" : run.Seed);
        }
        internal static string EscapeFormatValue(string value)
        {
            // This is inserted into a String.Format template. Text seeds may contain braces.
            return value.Replace("{", "{{").Replace("}", "}}");
        }
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            int matches = 0;
            foreach (CodeInstruction instruction in instructions)
            {
                yield return instruction;
                string literal = instruction.operand as string;
                if (instruction.opcode != OpCodes.Ldstr || literal == null ||
                    !literal.StartsWith("LD biome:", StringComparison.Ordinal) || literal.IndexOf("Player biome:", StringComparison.Ordinal) < 0) continue;
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SeedDebugInfo), "AppendSeed"));
                matches++;
            }
            if (matches != 1) throw new InvalidOperationException("Expected one native F1 biome label; found " + matches + ".");
        }
    }
}
