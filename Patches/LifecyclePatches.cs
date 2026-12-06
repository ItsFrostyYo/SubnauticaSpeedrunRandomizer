using HarmonyLib;
using UnityEngine;

namespace ItsFrosti.SpeedrunRandomizer
{
    [HarmonyPatch(typeof(uGUI_MainMenu), "StartNewGame")]
    internal static class ValidateSeedPatch
    {
        private static void Prefix()
        {
            if (string.IsNullOrEmpty(PluginSettings.Seed)) PluginSettings.SetSeedType(SeedType.Random);
        }
    }
    [HarmonyPatch(typeof(Utils), "SetSavegameDir")]
    internal static class NewSavePatch
    {
        private static void Postfix()
        {
            if (!Utils.GetContinueMode()) RunManager.Bind();
        }
    }
    [HarmonyPatch(typeof(SaveLoadManager), "InitializeNewGame")]
    internal static class BindSavePatch
    {
        private static void Prefix() { RunManager.Bind(); }
    }
    [HarmonyPatch(typeof(SaveLoadManager), "SaveToTemporaryStorageAsync", new[] { typeof(Texture2D) })]
    internal static class SaveRunPatch
    {
        private static void Prefix() { RunManager.Save(); }
    }
    [HarmonyPatch(typeof(SceneCleaner), "Open")]
    internal static class LeaveSavePatch
    {
        private static void Prefix() { RunManager.Reset(); }
    }
    [HarmonyPatch(typeof(CraftData), "Get")]
    internal static class RecipePatch
    {
        private static void Postfix(TechType techType, ref ITechData __result)
        {
            RunData run = RunManager.Current; RecipeData recipe;
            if (run == null) return;
            if (run.Recipes && run.RecipeMap.TryGetValue(techType, out recipe)) __result = recipe;
            else __result = MushroomSwap.Recipe(run, __result);
        }
    }
}
