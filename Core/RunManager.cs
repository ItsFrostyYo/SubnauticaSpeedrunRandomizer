using System;
using System.IO;

namespace ItsFrosti.SpeedrunRandomizer
{
    internal static class RunManager
    {
        internal const string FileName = "speedrun-randomizer.xml";
        internal static RunData Current { get; private set; }
        private static string boundSlot, metadataPath;

        internal static void Bind()
        {
            string slot = Utils.GetSavegameDir();
            if (string.IsNullOrEmpty(slot)) return;
            string path = Path.Combine(SaveLoadManager.GetTemporarySavePath(), FileName);
            if (boundSlot == slot && metadataPath == path) return;
            Reset();
            // Never interpret a corrupt/unsupported randomized save as a fresh vanilla game.
            if (File.Exists(path))
            {
                Current = RunData.Load(path);
                Plugin.Context.Logger.Info("Restored seed '" + Current.Seed + "' and saved randomization for " + slot + ".");
            }
            else if (!Utils.GetContinueMode())
            {
                var run = new RunData {
                    Seed = PluginSettings.ChooseRunSeed(),
                    Blueprints = PluginSettings.Blueprints, Recipes = PluginSettings.Recipes, Spawn = PluginSettings.Spawn,
                    Options = PluginSettings.Options.Copy()
                };
                if (string.IsNullOrEmpty(run.Seed)) throw new InvalidOperationException("Enter a seed in Randomizer options or select Random seed type.");
                if (run.Blueprints) BlueprintRandomizer.Generate(run);
                ExtraRandomizer.Generate(run);
                MushroomSwap.Choose(run);
                LeviathanHabitats.Generate(run);
                WorldAccess.Generate(run);
                if (run.Recipes) RecipeRandomizer.Generate(run);
                // Constructable.Start caches CraftData ingredients. Publish the active
                // run before game objects initialize so building and refunds see its recipe.
                Current = run;
                run.Save(path);
                Plugin.Context.Logger.Info("Started seed '" + run.Seed + "': Blueprints=" + run.Blueprints +
                    ", Recipes=" + run.Recipes + ", Spawn=" + run.Spawn + ".");
            }
            else
                Plugin.Context.Logger.Info("Save has no randomizer data; leaving its gameplay unchanged.");
            FragmentCountPatch.Apply();
            boundSlot = slot; metadataPath = path;
        }
        internal static void Save()
        {
            if (Current != null && metadataPath != null) Current.Save(metadataPath);
        }
        internal static void Reset()
        {
            FragmentCountPatch.Restore();
            Current = null; boundSlot = null; metadataPath = null;
            SlotKeys.Clear(); BlueprintRandomizer.Clear(); ExtraRandomizer.Clear();
        }
    }
}
