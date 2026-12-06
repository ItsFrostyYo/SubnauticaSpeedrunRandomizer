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
        private static void Postfix(TechType techType, bool skipWarnings, ref ITechData __result)
        {
            RunData run = RunManager.Current; RecipeData recipe;
            if (run == null) return;
            if (run.Recipes && run.RecipeMap.TryGetValue(techType, out recipe)) __result = recipe;
            else __result = MushroomSwap.Recipe(run, __result);
        }
    }

    [HarmonyPatch(typeof(Constructable), "Start")]
    internal static class ConstructableRecipePatch
    {
        private static readonly System.Reflection.FieldInfo resourceMap =
            HarmonyLib.AccessTools.Field(typeof(Constructable), "resourceMap");
        private static readonly System.Reflection.MethodInfo initializeResourceMap =
            HarmonyLib.AccessTools.Method(typeof(Constructable), "InitResourceMap");

        private static void Postfix(Constructable __instance)
        {
            RunData run = RunManager.Current;
            if (run == null || !run.Recipes || __instance.constructed) return;
            resourceMap.SetValue(__instance, null);
            initializeResourceMap.Invoke(__instance, null);
        }
    }

    [HarmonyPatch(typeof(Constructable), "Deconstruct")]
    internal static class ConstructableRefundRecipePatch
    {
        private static readonly System.Reflection.FieldInfo resourceMap =
            HarmonyLib.AccessTools.Field(typeof(Constructable), "resourceMap");
        private static readonly System.Reflection.MethodInfo initializeResourceMap =
            HarmonyLib.AccessTools.Method(typeof(Constructable), "InitResourceMap");

        private static void Prefix(Constructable __instance)
        {
            RunData run = RunManager.Current;
            if (run == null || !run.Recipes || !run.RecipeMap.ContainsKey(__instance.techType)) return;

            // BaseDeconstructable creates a fresh refund ghost, assigns its techType only
            // after the prefab has initialized, then starts deconstruction. Rebuild the
            // cached resource list here so the returned items use the same randomized
            // ingredients that were required to build the piece.
            resourceMap.SetValue(__instance, null);
            initializeResourceMap.Invoke(__instance, null);
        }
    }

    [HarmonyPatch(typeof(BaseDeconstructable), "Deconstruct")]
    internal static class BaseCorridorDeconstructionPatch
    {
        private static readonly System.Reflection.FieldInfo recipe =
            HarmonyLib.AccessTools.Field(typeof(BaseDeconstructable), "recipe");

        private static void Prefix(BaseDeconstructable __instance)
        {
            // Vanilla stores the generic BaseCorridor/BaseCorridorGlass tech type on
            // several distinct corridor shapes. Its deconstruction ghost then refunds
            // the generic recipe (usually Titanium) instead of the shape's recipe.
            // Restore the actual shape before BaseDeconstructable creates that ghost;
            // CraftData.Get will then provide this run's seeded randomized ingredients.
            TechType original = (TechType)recipe.GetValue(__instance);
            if (original != TechType.BaseCorridor && original != TechType.BaseCorridorGlass) return;

            switch (__instance.gameObject.name)
            {
                case "BaseCorridorIShape(Clone)": recipe.SetValue(__instance, TechType.BaseCorridorI); break;
                case "BaseCorridorIShapeGlass(Clone)": recipe.SetValue(__instance, TechType.BaseCorridorGlassI); break;
                case "BaseCorridorLShape(Clone)": recipe.SetValue(__instance, TechType.BaseCorridorL); break;
                case "BaseCorridorLShapeGlass(Clone)": recipe.SetValue(__instance, TechType.BaseCorridorGlassL); break;
                case "BaseCorridorTShape(Clone)": recipe.SetValue(__instance, TechType.BaseCorridorT); break;
                case "BaseCorridorXShape(Clone)": recipe.SetValue(__instance, TechType.BaseCorridorX); break;
            }
        }
    }
}
