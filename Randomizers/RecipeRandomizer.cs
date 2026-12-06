using System;
using System.Collections.Generic;

namespace ItsFrosti.SpeedrunRandomizer
{
    internal static class RecipeRandomizer
    {
        internal static void Generate(RunData run)
        {
            Generate(run, Catalog.Items, delegate(TechType type) { return CraftData.Get(type, true); });
            if (run.RecipeMap.Count == 0) throw new InvalidOperationException("No compatible 2018 recipes found.");
            Plugin.Context.Logger.Info("Generated " + run.RecipeMap.Count + " balanced recipes; base theme: " + run.BaseTheme + ".");
        }

        internal static int ItemSize(TechType type)
        {
            var size = CraftData.GetItemSize(type);
            return Math.Max(1, size.x * size.y);
        }
        internal static bool IsToolCategory(string category)
        {
            return category == "Tools" || category == "Equipment" || category == "ScannerRoom" ||
                category == "VehicleUpgrades" || category == "WorkBenchUpgrades";
        }
        internal static bool IsCollectible(ItemInfo item, GenerationOptions options)
        {
            return item.Category == "RawMaterials" || item.Category == "Fish" || item.Category == "Seeds" ||
                item.Category == "Eggs" || (options.LargerFish && item.Category == "EggsHatched");
        }
        internal static void Generate(RunData run, List<ItemInfo> items, Func<TechType, ITechData> getOriginal)
        {
            var sorted = new List<ItemInfo>();
            foreach (ItemInfo item in items) sorted.Add(new ItemInfo { Type = item.Type, Category = item.Category,
                Depth = item.Depth, Value = item.Value, Prerequisites = item.Prerequisites });
            sorted.Sort(delegate(ItemInfo a, ItemInfo b) { return ((int)a.Type).CompareTo((int)b.Type); });
            foreach (ItemInfo item in sorted) {
                int depth;
                if (run.ResourceDepths.TryGetValue(item.Type, out depth)) item.Depth = depth;
            }
            var index = new Dictionary<TechType, ItemInfo>();
            foreach (ItemInfo item in sorted) index[item.Type] = item;
            var dependencies = new RecipeDependencies(sorted, run.Options.VanillaUpgradeChains);
            var targets = sorted.FindAll(delegate(ItemInfo item) {
                return item.Category != "RawMaterials" && item.Category != "Fish" && item.Category != "Seeds" &&
                    item.Category != "Eggs" && item.Category != "EggsHatched" && item.Category != "Fragments" &&
                    (item.Type != TechType.HatchingEnzymes || run.Options.RandomizeHatchingEnzymes) && getOriginal(item.Type) != null;
            });
            targets.Sort(delegate(ItemInfo a, ItemInfo b) {
                int rankA = Priority(a), rankB = Priority(b);
                if (rankA != rankB) return rankA.CompareTo(rankB);
                if (a.Depth != b.Depth) return a.Depth.CompareTo(b.Depth);
                if (a.Value != b.Value) return a.Value.CompareTo(b.Value);
                return ((int)a.Type).CompareTo((int)b.Type);
            });
            var themes = sorted.FindAll(delegate(ItemInfo item) {
                return item.Category == "RawMaterials" && IsBaseThemeMineral(item.Type) && item.Depth == 0 &&
                    string.IsNullOrEmpty(item.Prerequisites) && ItemSize(item.Type) == 1;
            });
            if (themes.Count == 0) throw new InvalidOperationException("No accessible base theme material.");
            ItemInfo theme = themes[new SeedRandom(SeedRandom.Domain(run.Seed, "base-theme-v2")).Next(themes.Count)];
            run.BaseTheme = theme.Type;

            while (targets.Count > 0)
            {
                int selected = targets.FindIndex(delegate(ItemInfo item) {
                    TechType previous;
                    return !run.Options.VanillaUpgradeChains || !UpgradeChains.Bases.TryGetValue(item.Type, out previous) || run.RecipeMap.ContainsKey(previous);
                });
                if (selected < 0) throw new InvalidOperationException("A vanilla upgrade-chain base is missing from the recipe catalog.");
                ItemInfo target = targets[selected]; targets.RemoveAt(selected);
                ITechData original = getOriginal(target.Type);
                if (original.ingredientCount == 0) continue;
                HashSet<TechType> blocked = dependencies.Requiring(target.Type);
                var candidates = sorted.FindAll(delegate(ItemInfo material) {
                    if (material.Type == target.Type || material.Depth > IngredientDepthLimit(target.Depth, run.Options.DirectDifficultyScale) ||
                        material.Type == TechType.ScrapMetal) return false;
                    bool collectible = IsCollectible(material, run.Options);
                    bool crafted = run.RecipeMap.ContainsKey(material.Type) &&
                        (material.Category == "BasicMaterials" || material.Category == "AdvancedMaterials" || material.Category == "Electronics" ||
                            (run.Options.Tools && IsToolCategory(material.Category)));
                    if (!collectible && !crafted) return false;
                    if (material.Type == TechType.PrecursorIonCrystal) return Contains(original, material.Type);
                    // Keep terminal materials out of unrelated recipes unless their new habitat is shallow.
                    if (material.Type == TechType.Kyanite && !Contains(original, material.Type) && !WorldAccess.IsMovedShallowMineral(run, material.Type)) return false;
                    if (run.Options.DirectDifficultyScale == Difficulty.SuperHigh && material.Type == TechType.Kyanite &&
                        !WorldAccess.IsMovedShallowMineral(run, material.Type)) return false;
                    if (target.Category.StartsWith("Base", StringComparison.Ordinal) && material.Type == TechType.Builder) return false;
                    if (!HarvestReady(material, run.RecipeMap)) return false;
                    return !blocked.Contains(material.Type);
                });
                if (candidates.Count == 0) throw new InvalidOperationException("No usable ingredients for " + target.Type);
                var random = new SeedRandom(SeedRandom.Add(SeedRandom.Domain(run.Seed, "balanced-recipes-v2"), (int)target.Type));
                var recipe = Build(run, target, original, candidates, theme, index, random);
                if (target.Type == TechType.HatchingEnzymes && run.Options.RandomizeHatchingEnzymes)
                    recipe = BuildHatchingEnzymes(run, original, sorted, index, random);
                for (int i = 0; i < original.linkedItemCount; i++) recipe.Linked.Add(original.GetLinkedItem(i));
                run.RecipeMap.Add(target.Type, MushroomSwap.Recipe(run, recipe));
                foreach (IngredientData ingredient in recipe.Ingredients) dependencies.Add(ingredient.techType, target.Type);
                // Later recipes value a crafted ingredient by its generated cost, as Balanced mode does.
                int actualValue = 0;
                foreach (IngredientData ingredient in recipe.Ingredients) {
                    actualValue += index[ingredient.techType].Value * ingredient.amount;
                    target.Depth = Math.Max(target.Depth, index[ingredient.techType].Depth);
                }
                target.Value = Math.Max(1, actualValue);
                // Other recipes can only use Enameled Glass once its required tooth is reachable.
                if (run.Options.VanillaUpgradeChains && target.Type == TechType.EnameledGlass)
                    target.Depth = Math.Max(target.Depth, index[TechType.StalkerTooth].Depth);
            }
        }
        private static RecipeData BuildHatchingEnzymes(RunData run, ITechData original,
            List<ItemInfo> items, Dictionary<TechType, ItemInfo> index, SeedRandom random)
        {
            int depthLimit = IngredientDepthLimit(index[TechType.HatchingEnzymes].Depth, run.Options.DirectDifficultyScale);
            var plants = items.FindAll(item => item.Category == "Seeds" && item.Type != TechType.CreepvineSeedCluster &&
                item.Depth <= depthLimit &&
                (string.IsNullOrEmpty(item.Prerequisites) || item.Prerequisites == "Knife"));
            plants.Sort((a, b) => ((int)a.Type).CompareTo((int)b.Type));
            if (plants.Count < 2) throw new InvalidOperationException("Hatching Enzymes needs at least two obtainable plant ingredients.");
            random.Shuffle(plants);
            var recipe = new RecipeData(original.craftAmount);
            double value = 0;
            int occupied = 0;
            for (int i = 0; i < 2; i++)
                Add(recipe, plants[i], 1, ref occupied, ref value);
            double budget = Math.Max(value, index[TechType.HatchingEnzymes].Value * run.Options.CostMultiplier);
            int attempts = Math.Min(plants.Count, run.Options.MaxTypes);
            for (int i = 2; i < attempts && recipe.ingredientCount < run.Options.MaxTypes &&
                value < budget * 0.9 && occupied < run.Options.MaxSize; i++)
            {
                var candidates = items.FindAll(item =>
                    item.Type != TechType.HatchingEnzymes && item.Category != "Fragments" &&
                    item.Depth <= IngredientDepthLimit(index[TechType.HatchingEnzymes].Depth, run.Options.RecipeCost) &&
                    (item.Category == "RawMaterials" || item.Category == "Seeds" || item.Category == "BasicMaterials" ||
                     item.Category == "AdvancedMaterials" || item.Category == "Electronics") &&
                    !recipe.Ingredients.Exists(ingredient => ingredient.techType == item.Type) &&
                    ItemSize(item.Type) <= run.Options.MaxSize - occupied &&
                    (item.Category != "BasicMaterials" && item.Category != "AdvancedMaterials" &&
                     item.Category != "Electronics" || run.RecipeMap.ContainsKey(item.Type)));
                if (candidates.Count == 0) break;
                candidates.Sort((a, b) => ((int)a.Type).CompareTo((int)b.Type));
                ItemInfo chosen = ChooseIngredient(candidates, random, run.Options.DirectDifficultyScale);
                int maximum = Math.Min(run.Options.MaxPerIngredient,
                    Math.Min((run.Options.MaxSize - occupied) / ItemSize(chosen.Type),
                        Math.Max(1, (int)((budget * 1.1 - value) / chosen.Value))));
                if (maximum < 1) continue;
                int amount = run.Options.Quantity(random, maximum);
                Add(recipe, chosen, amount, ref occupied, ref value);
            }
            if (occupied > run.Options.MaxSize)
                throw new InvalidOperationException("Hatching Enzymes exceeds the recipe inventory limit.");
            return recipe;
        }

        private static bool IsBaseThemeMineral(TechType type)
        {
            switch (type)
            {
                case TechType.AluminumOxide:
                case TechType.Copper:
                case TechType.Diamond:
                case TechType.Gold:
                case TechType.Kyanite:
                case TechType.Lead:
                case TechType.Lithium:
                case TechType.Magnetite:
                case TechType.Nickel:
                case TechType.Quartz:
                case TechType.Salt:
                case TechType.Silver:
                case TechType.Sulphur: // Crystalline Sulphur, a loose mineral. Cave Sulphur is CrashPowder.
                case TechType.Titanium:
                case TechType.UraniniteCrystal:
                    return true;
                default:
                    return false;
            }
        }
        private static int Priority(ItemInfo item)
        {
            if (item.Type == TechType.Knife) return -3;
            if (item.Type == TechType.Scanner) return -2;
            if (item.Type == TechType.Welder) return -1;
            return 0;
        }
        private static bool HarvestReady(ItemInfo item, Dictionary<TechType, RecipeData> recipes)
        {
            if (item.Category == "EggsHatched") return recipes.ContainsKey(TechType.BaseWaterPark);
            if (item.Prerequisites == "Knife") return recipes.ContainsKey(TechType.Knife);
            if (item.Category == "Seeds" && !recipes.ContainsKey(TechType.Knife)) return false;
            return true;
        }
        private static bool Contains(ITechData recipe, TechType type)
        {
            for (int i = 0; i < recipe.ingredientCount; i++) if (recipe.GetIngredient(i).techType == type) return true;
            return false;
        }
        private static RecipeData Build(RunData run, ItemInfo target, ITechData original, List<ItemInfo> candidates,
            ItemInfo theme, Dictionary<TechType, ItemInfo> index, SeedRandom random)
        {
            var recipe = new RecipeData(original.craftAmount);
            double budget = Math.Max(1, target.Value * run.Options.CostMultiplier), value = 0;
            int occupied = 0;
            var remaining = new List<ItemInfo>(candidates);
            if (target.Category == "BaseBasePieces")
                Add(recipe, theme, run.Options.Quantity(random, Math.Max(1, (run.Options.MaxPerIngredient + 1) / 2)), ref occupied, ref value);
            TechType upgradeBase;
            if (run.Options.VanillaUpgradeChains && UpgradeChains.Bases.TryGetValue(target.Type, out upgradeBase))
                Add(recipe, index[upgradeBase], 1, ref occupied, ref value);
            if (run.Options.VanillaUpgradeChains && target.Type == TechType.EnameledGlass)
                Add(recipe, index[TechType.StalkerTooth], 1, ref occupied, ref value);
            remaining.RemoveAll(delegate(ItemInfo item) { return recipe.Ingredients.Exists(delegate(IngredientData ingredient) { return ingredient.techType == item.Type; }); });
            while ((recipe.ingredientCount == 0 || value < budget * 0.9) && recipe.ingredientCount < run.Options.MaxTypes && remaining.Count > 0)
            {
                var usable = remaining.FindAll(delegate(ItemInfo item) { return ItemSize(item.Type) <= run.Options.MaxSize - occupied; });
                if (usable.Count == 0) break;
                if (recipe.ingredientCount == 0)
                {
                    // Give the core starter tools a local mineral when the world shuffled
                    // their resource sources. Otherwise a fish-heavy roll can skip them entirely.
                    if (Priority(target) < 0 && run.Options.Resources != ResourceMode.Off) {
                        var local = usable.FindAll(delegate(ItemInfo item) { return WorldAccess.ComesFromOrdinaryShallowsOutcrop(run, item.Type); });
                        if (local.Count == 0)
                            local = usable.FindAll(delegate(ItemInfo item) { return WorldAccess.IsMovedShallowMineral(run, item.Type); });
                        if (local.Count > 0) usable = local;
                    }
                    var primary = usable.FindAll(delegate(ItemInfo item) { return item.Value >= budget * 0.35 && item.Value <= budget * 0.55; });
                    if (primary.Count > 0) usable = primary;
                }
                else
                {
                    var affordable = usable.FindAll(delegate(ItemInfo item) { return item.Value <= Math.Max(10, budget * 1.1 - value); });
                    if (affordable.Count > 0) usable = affordable;
                }
                ItemInfo chosen = ChooseIngredient(usable, random, run.Options.DirectDifficultyScale); remaining.Remove(chosen);
                int maximum = Math.Min(run.Options.MaxPerIngredient, Math.Max(1, (int)((budget * 1.1 - value) / chosen.Value)));
                maximum = Math.Min(maximum, (run.Options.MaxSize - occupied) / ItemSize(chosen.Type));
                if (IsToolCategory(chosen.Category) || chosen.Category == "Eggs" || chosen.Category == "EggsHatched") maximum = Math.Min(maximum, 1);
                if (maximum < 1) continue;
                int amount = recipe.ingredientCount == 0 ? 1 : run.Options.Quantity(random, maximum);
                Add(recipe, chosen, amount, ref occupied, ref value);
            }
            if (recipe.ingredientCount == 0 || occupied > run.Options.MaxSize) throw new InvalidOperationException("Recipe inventory limit failed for " + target.Type);
            return recipe;
        }
        private static void Add(RecipeData recipe, ItemInfo item, int amount, ref int occupied, ref double value)
        {
            recipe.Ingredients.Add(new IngredientData(item.Type, amount));
            occupied += ItemSize(item.Type) * amount; value += item.Value * amount;
        }

        private static int IngredientDepthLimit(int targetDepth, Difficulty cost)
        {
            // Low preserves the original progression gate. Higher Recipe Cost tiers
            // progressively admit resources from more advanced natural biomes, capped
            // at Deep Grand Reef so Lost River and both Lava Zones never enter recipes.
            if (cost == Difficulty.Low) return targetDepth;
            int[] progression = { 0, 100, 250, 450 };
            return Math.Min(450, targetDepth + progression[(int)cost]);
        }

        private static ItemInfo ChooseIngredient(List<ItemInfo> candidates, SeedRandom random, Difficulty cost)
        {
            if (cost == Difficulty.Low) return candidates[random.Next(candidates.Count)];

            // Increase the seeded chance of later-biome materials at higher cost tiers.
            // The candidate list is already depth-limited, so this only changes weighting.
            double total = 0;
            foreach (ItemInfo candidate in candidates)
                total += 1.0 + (int)cost * Math.Max(0, candidate.Depth) / 100.0;
            double roll = random.Unit() * total;
            foreach (ItemInfo candidate in candidates) {
                roll -= 1.0 + (int)cost * Math.Max(0, candidate.Depth) / 100.0;
                if (roll < 0) return candidate;
            }
            return candidates[candidates.Count - 1];
        }
    }
}
