using System;
using System.Security.Cryptography;
using SNSRModLoader;
using HarmonyLib;
using Object = UnityEngine.Object;
using UnityEngine;
using UnityEngine.UI;

namespace ItsFrosti.SpeedrunRandomizer
{
    internal static class PluginSettings
    {
        private static SettingsFile file;
        private static readonly RandomNumberGenerator randomSeeds = RandomNumberGenerator.Create();
        internal static bool Blueprints, Recipes;
        internal static SpawnMode SpawnMode { get { return Options.SpawnMode; } set { Options.SpawnMode = value; } }
        internal static bool Spawn { get { return SpawnMode != SpawnMode.Vanilla; } set { SpawnMode = value ? SpawnMode.Random : SpawnMode.Vanilla; } }
        internal static string Seed;
        internal static SeedType SeedType;
        internal static GenerationOptions Options = new GenerationOptions();
        internal static void Initialize(SettingsFile settings)
        {
            file = settings;
            Difficulty savedRecipeCost = ValidEnum(file.Get("RecipeCost", Difficulty.Medium), Difficulty.Medium);
            Blueprints = file.Get("Blueprints", true);
            Recipes = file.Get("Recipes", true);
            Seed = NormalizeSeed(file.Get("Seed", ""));
            SeedType = ValidEnum(file.Get("SeedType", string.IsNullOrEmpty(Seed) ? SeedType.Random : SeedType.Seeded), SeedType.Random);
            Options = new GenerationOptions {
                Creatures = ValidEnum(file.Get("CreatureRandomization", CreatureMode.Off), CreatureMode.Off),
                RandomizeLeviathans = file.Get("RandomizeLeviathans", false),
                Resources = ValidEnum(file.Get("ResourceRandomization", ResourceMode.Off), ResourceMode.Off),
                DuplicateScanRewards = file.Get("RandomizeDuplicateScanRewards", true),
                LargerFish = file.Get("UseLargerFishAndHatchables", false),
                Tools = file.Get("MakeRecipesRequireTools", false),
                VanillaUpgradeChains = file.Get("RequireVanillaUpgradeChains", false),
                RandomizeHatchingEnzymes = file.Get("RandomizeHatchingEnzymes", false),
                RecipeCost = savedRecipeCost,
                DirectDifficultyScale = ValidEnum(file.Get("DirectDifficultyScale", savedRecipeCost), savedRecipeCost),
                Distribution = ValidEnum(file.Get("DistributionDifficulty", Difficulty.Medium), Difficulty.Medium),
                SpawnMode = ValidEnum(file.Get("SpawnMode", file.Get("Spawn", true) ? SpawnMode.Random : SpawnMode.Vanilla), SpawnMode.Random)
            };
            Save();
        }
        internal static string NormalizeSeed(string text)
        {
            text = (text ?? "").Replace("\r", "").Replace("\n", "").Trim();
            return text.Length > 128 ? text.Substring(0, 128) : text;
        }
        private static T ValidEnum<T>(T value, T fallback) { return Enum.IsDefined(typeof(T), value) ? value : fallback; }
        internal static void SetSeedText(string value)
        {
            Seed = NormalizeSeed(value);
            SeedType = string.IsNullOrEmpty(Seed) ? SeedType.Random : SeedType.Seeded;
            Save();
        }
        internal static void SetSeedType(SeedType value)
        {
            SeedType = value;
            Save();
        }
        internal static string ChooseRunSeed()
        {
            return SeedType == SeedType.Seeded && !string.IsNullOrEmpty(Seed) ? Seed : NewSeed();
        }
        internal static string NewSeed()
        {
            byte[] bytes = new byte[8];
            randomSeeds.GetBytes(bytes);
            return BitConverter.ToInt64(bytes, 0).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        internal static void Save()
        {
            file.Set("RandomizeLeviathans", Options.RandomizeLeviathans);
            file.Set("CreatureRandomization", Options.Creatures); file.Set("ResourceRandomization", Options.Resources);
            file.Set("Blueprints", Blueprints); file.Set("Recipes", Recipes); file.Set("Spawn", Spawn);
            file.Set("SpawnMode", SpawnMode);
            file.Set("Seed", Seed); file.Set("SeedType", SeedType);
            file.Set("RandomizeDuplicateScanRewards", Options.DuplicateScanRewards);
            file.Set("UseLargerFishAndHatchables", Options.LargerFish);
            file.Set("MakeRecipesRequireTools", Options.Tools);
            file.Set("RequireVanillaUpgradeChains", Options.VanillaUpgradeChains);
            file.Set("RandomizeHatchingEnzymes", Options.RandomizeHatchingEnzymes);
            file.Set("RecipeCost", Options.RecipeCost); file.Set("DirectDifficultyScale", Options.DirectDifficultyScale);
            file.Set("DistributionDifficulty", Options.Distribution);
            file.Save();
        }
    }
}

namespace ItsFrosti.SpeedrunRandomizer
{
    [HarmonyPatch(typeof(uGUI_OptionsPanel), "AddTabs")]
    internal static class PluginOptions
    {
        private static void Postfix(uGUI_OptionsPanel __instance)
        {
            uGUI_OptionsPanel panel = __instance;
            int tab = panel.AddTab("Randomizer");
            panel.AddHeading(tab, "Randomizer Mod");
            InputField seed = null;
            bool syncingSeed = false;
            uGUI_Choice seedType = panel.AddChoiceOption(tab, "Seed Type", new[] { "Random", "Seeded" }, (int)PluginSettings.SeedType,
                delegate(int value) {
                    if (syncingSeed) return;
                    syncingSeed = true;
                    PluginSettings.SetSeedType((SeedType)value);
                    if (seed != null) seed.text = PluginSettings.Seed;
                    syncingSeed = false;
                    if (seed != null && value == (int)SeedType.Seeded) seed.ActivateInputField();
                });
            Transform content;
            seed = AddSeedInput(panel, tab, out content);
            seed.onValueChanged.AddListener(delegate(string value) {
                if (syncingSeed) return;
                syncingSeed = true;
                PluginSettings.SetSeedText(value);
                seedType.value = (int)PluginSettings.SeedType;
                syncingSeed = false;
                seed.ForceLabelUpdate();
            });
            seed.onEndEdit.AddListener(delegate(string value) {
                if (!syncingSeed && PluginSettings.NormalizeSeed(value) != PluginSettings.Seed) PluginSettings.SetSeedText(value);
            });
            Hint(seedType, content, "Random chooses a fresh seed for each new game and remembers the text below. Seeded uses the seed entered below. Typing a seed selects Seeded; clearing it selects Random. Settings apply to new games.");
            Hint(seed, content, "Click the box and type a seed, or leave it empty for a random seed. Numbers and case-sensitive text are supported (up to 128 characters). The current world's seed appears in F1, independently of this new-game setting.");

            panel.AddHeading(tab, "Spawn");
            SpawnMode[] spawnChoices = { SpawnMode.Vanilla, SpawnMode.EntireSafeShallows, SpawnMode.RandomMoreShallow,
                SpawnMode.RandomLessShallow, SpawnMode.Random };
            Hint(panel.AddChoiceOption(tab, "Random Spawn Options",
                new[] { "Vanilla", "Entire Safe Shallows", "Random more Shallow", "Random less shallow", "Entire Map Random" },
                Array.IndexOf(spawnChoices, PluginSettings.SpawnMode),
                delegate(int value) { PluginSettings.SpawnMode = spawnChoices[value]; PluginSettings.Save(); }), content,
                "Vanilla uses the original lifepod spawn area.\nEntire Safe Shallows searches suitable Safe Shallows water outside the initial radiation zone.\n" +
                "Random more Shallow limits seafloor depth to 125 m. Random less shallow limits it to 250 m. Entire Map Random uses every eligible ocean biome. " +
                "All three sample open water across the map and stay outside the maximum radiation zone.");

            panel.AddHeading(tab, "Fragments and Blueprints");
            Hint(panel.AddToggleOption(tab, "Enable Fragments and Blueprints", PluginSettings.Blueprints,
                delegate(bool value) { PluginSettings.Blueprints = value; PluginSettings.Save(); }), content,
                "Randomizes fragment spawns and databox blueprints. Low and Medium favor shallow Seaglide sites. High favors Grassy Plateaus. Super High allows Seaglide at any depth with an exterior route. Scan requirements fit the assigned habitat.");
            Hint(panel.AddToggleOption(tab, "Randomize Duplicate Scan Rewards", PluginSettings.Options.DuplicateScanRewards,
                delegate(bool value) { PluginSettings.Options.DuplicateScanRewards = value; PluginSettings.Save(); }), content,
                "Scanning an already-unlocked fragment gives a seeded random material reward, with a small chance of rare items. Turn off to receive the normal two titanium.");

            panel.AddHeading(tab, "Recipes");
            Hint(panel.AddToggleOption(tab, "Enable Random Recipes", PluginSettings.Recipes,
                delegate(bool value) { PluginSettings.Recipes = value; PluginSettings.Save(); }), content,
                "Randomizes recipes using Balanced mode. Basic fish, seeds and eggs are included, eggs are automatically discovered, and structural base parts share a common ingredient.");
            Hint(panel.AddToggleOption(tab, "Randomize Hatching Enzymes", PluginSettings.Options.RandomizeHatchingEnzymes,
                delegate(bool value) { PluginSettings.Options.RandomizeHatchingEnzymes = value; PluginSettings.Save(); }), content,
                "Replaces the Hatching Enzymes recipe with a seeded recipe that always includes at least two obtainable plant ingredients and uses only already reachable ingredients.");
            string[] levels = { "Low", "Medium", "High", "Super High" };
            Hint(panel.AddChoiceOption(tab, "Recipe Cost", levels, (int)PluginSettings.Options.RecipeCost,
                delegate(int value) { PluginSettings.Options.RecipeCost = (Difficulty)value; PluginSettings.Save(); }), content,
                "Sets the recipe ingredient-value budget multiplier. Low: 0.50x, Medium: 1.00x, High: 2.00x, Super High: 3.00x. This controls ingredient value, not biome depth.");
            Hint(panel.AddChoiceOption(tab, "Direct Difficulty Scale", levels, (int)PluginSettings.Options.DirectDifficultyScale,
                delegate(int value) { PluginSettings.Options.DirectDifficultyScale = (Difficulty)value; PluginSettings.Save(); }), content,
                "Controls how far ingredient sources may be from the recipe's normal progression depth, and how strongly deeper sources are favored. Low preserves the original shallow progression. Higher settings allow and favor harder biomes, capped at Deep Grand Reef; Lost River and Lava Zone sources are excluded unless randomized shallower.");
            Hint(panel.AddChoiceOption(tab, "Distribution Difficulty", levels, (int)PluginSettings.Options.Distribution,
                delegate(int value) { PluginSettings.Options.Distribution = (Difficulty)value; PluginSettings.Save(); }), content,
                "Controls quantity weighting and recipe limits. Limits are: single ingredient / ingredient types / inventory slots.\nLow: 3 / 5 / 12\nMedium: 4 / 6 / 20\nHigh: 6 / 8 / 30\nSuper High: 8 / 10 / 40");
            Hint(panel.AddToggleOption(tab, "Use Larger Fish and Hatchables", PluginSettings.Options.LargerFish,
                delegate(bool value) { PluginSettings.Options.LargerFish = value; PluginSettings.Save(); }), content,
                "Allows larger creatures such as stalkers as ingredients after their containment requirements are available. Off includes basic pickupable fish, seeds and eggs, without requiring hatched creatures.");
            Hint(panel.AddToggleOption(tab, "Allow Recipes to Require Tools", PluginSettings.Options.Tools,
                delegate(bool value) { PluginSettings.Options.Tools = value; PluginSettings.Save(); }), content,
                "Allows equipment, tools and upgrades to be used as ingredients in other recipes. Off excludes them from random ingredient selection.");
            Hint(panel.AddToggleOption(tab, "Require Vanilla upgrade chains", PluginSettings.Options.VanillaUpgradeChains,
                delegate(bool value) { PluginSettings.Options.VanillaUpgradeChains = value; PluginSettings.Save(); }), content,
                "Keeps the previous item in vanilla upgrade chains, even when tool ingredients are disabled. Enameled Glass also requires one Stalker Tooth.");
            panel.AddHeading(tab, "Extra Randomization");
            Hint(panel.AddChoiceOption(tab, "Creature Randomization", new[] { "Off", "Creatures", "Fish", "Creatures and Fish" }, (int)PluginSettings.Options.Creatures,
                delegate(int value) { PluginSettings.Options.Creatures = (CreatureMode)value; PluginSettings.Save(); }), content,
                "Redistributes wild creatures and their eggs together. Fish are a separate pool. Leviathans are excluded. Each native species is replaced once, keeping native counts and egg sites. Stalkers get a surface habitat with metal salvage. Recipes follow the new ingredient locations. Applies to new games.");
            Hint(panel.AddChoiceOption(tab, "Resource Randomization", new[] { "Off", "Outcrops Only", "Resources Only", "Outcrops and Resources" }, (int)PluginSettings.Options.Resources,
                delegate(int value) { PluginSettings.Options.Resources = (ResourceMode)value; PluginSettings.Save(); }), content,
                "Redistributes outcrops, loose resources, or both. Metal salvage stays in place. Each native resource type gets one replacement with its native spawn density. Loose resources also give Acid Mushrooms and Deep Shrooms a seeded chance to trade habitats. Recipe mushrooms and spores follow the swap. Applies to new games.");

            Hint(panel.AddToggleOption(tab, "Randomize Leviathans", PluginSettings.Options.RandomizeLeviathans,
                delegate(bool value) { PluginSettings.Options.RandomizeLeviathans = value; PluginSettings.Save(); }), content,
                "Swaps Reaper, adult and juvenile Ghost, and Sea Dragon habitats, including the Void. The original spawn counts and Void limit still apply.");

        }

        private static void Hint(Component control, Transform content, string text)
        {
            Transform row = control.transform;
            while (row.parent != null && row.parent != content) row = row.parent;
            SimpleTooltip tooltip = row.gameObject.AddComponent<SimpleTooltip>();
            tooltip.translate = false; tooltip.text = text;
            // Native labels are not necessarily raycast targets. Give the full native row a transparent hit area.
            Image area = row.GetComponent<Image>();
            if (area == null) { area = row.gameObject.AddComponent<Image>(); area.color = Color.clear; }
            area.raycastTarget = true;
        }

        private static InputField AddSeedInput(uGUI_OptionsPanel panel, int tab, out Transform content)
        {
            // Use the game's working key-redemption text field, with its native text/viewport/caret setup.
            // Clear its events so entering a seed cannot invoke redemption behavior.
            GameObject template = Object.Instantiate(panel.choiceOptionPrefab);
            template.name = "RandomizerSeed"; template.SetActive(false);
            Text label = template.GetComponentInChildren<Text>(true);
            label.text = "Seed"; label.GetComponent<TranslationLiveUpdate>().translationKey = "Seed";
            uGUI_Choice selector = template.GetComponentInChildren<uGUI_Choice>(true);
            var slot = selector.GetComponent<RectTransform>();
            Transform slotParent = slot.parent;
            Vector2 anchorMin = slot.anchorMin, anchorMax = slot.anchorMax, pivot = slot.pivot, size = slot.sizeDelta, position = slot.anchoredPosition;
            int sibling = slot.GetSiblingIndex();
            Navigation navigation = selector.navigation;
            InputField nativeInput = panel.keyRedemptionPrefab.GetComponentInChildren<InputField>(true);
            if (nativeInput == null) throw new System.InvalidOperationException("The 2018 native text input prefab was not found.");
            GameObject fieldObject = Object.Instantiate(nativeInput.gameObject);
            fieldObject.name = "SeedInput"; fieldObject.transform.SetParent(slotParent, false); fieldObject.transform.SetSiblingIndex(sibling);
            var rect = fieldObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin; rect.anchorMax = anchorMax; rect.pivot = pivot;
            rect.sizeDelta = size; rect.anchoredPosition = position; rect.localScale = Vector3.one;
            Object.DestroyImmediate(selector.gameObject);
            InputField input = fieldObject.GetComponent<InputField>();
            input.onEndEdit = new InputField.SubmitEvent(); input.onValueChanged = new InputField.OnChangeEvent();
            input.onValidateInput = null; input.contentType = InputField.ContentType.Standard;
            input.characterValidation = InputField.CharacterValidation.None; input.lineType = InputField.LineType.SingleLine;
            input.characterLimit = 128; input.readOnly = false; input.interactable = true; input.navigation = navigation;
            input.textComponent.supportRichText = false;
            // The redemption field uses 30px type in a 55px row. Options rows are only 45px;
            // its inherited 32px text viewport clips every glyph when vertical overflow truncates.
            input.textComponent.fontSize = 24;
            input.textComponent.resizeTextForBestFit = false;
            input.textComponent.verticalOverflow = VerticalWrapMode.Overflow;
            input.textComponent.alignment = TextAnchor.MiddleLeft;
            input.textComponent.color = Color.white;
            input.caretColor = Color.white; input.customCaretColor = true;
            input.text = PluginSettings.Seed;
            if (input.placeholder == null)
            {
                GameObject placeholder = Object.Instantiate(input.textComponent.gameObject);
                placeholder.name = "Placeholder"; placeholder.transform.SetParent(input.textComponent.transform.parent, false);
                var placeholderRect = placeholder.GetComponent<RectTransform>();
                placeholderRect.anchorMin = input.textComponent.rectTransform.anchorMin; placeholderRect.anchorMax = input.textComponent.rectTransform.anchorMax;
                placeholderRect.offsetMin = input.textComponent.rectTransform.offsetMin; placeholderRect.offsetMax = input.textComponent.rectTransform.offsetMax;
                Text text = placeholder.GetComponent<Text>(); text.fontSize = 24; text.verticalOverflow = VerticalWrapMode.Overflow; text.color = new Color(0.7f, 0.85f, 0.9f, 0.7f); text.raycastTarget = false;
                input.placeholder = text;
            }
            if (input.placeholder is Text) {
                Text placeholder = (Text)input.placeholder;
                placeholder.text = "Leave empty for a random seed";
                placeholder.fontSize = 24; placeholder.resizeTextForBestFit = false;
                placeholder.verticalOverflow = VerticalWrapMode.Overflow;
                placeholder.alignment = TextAnchor.MiddleLeft;
                placeholder.color = new Color(0.7f, 0.85f, 0.9f, 0.7f);
            }
            foreach (Transform child in fieldObject.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = template.layer;
            foreach (TranslationLiveUpdate translation in fieldObject.GetComponentsInChildren<TranslationLiveUpdate>(true)) Object.DestroyImmediate(translation);
            fieldObject.SetActive(true);
            template.SetActive(true);
            GameObject row = panel.AddItem(tab, template);
            content = row.transform.parent;
            Object.Destroy(template);
            InputField field = row.GetComponentInChildren<InputField>(true);
            return field;
        }
    }
}

namespace ItsFrosti.SpeedrunRandomizer
{
    internal enum SeedType { Random, Seeded }
    internal enum Difficulty { Low, Medium, High, SuperHigh }
    internal enum CreatureMode { Off, Creatures, Fish, CreaturesAndFish }
    internal enum ResourceMode { Off, OutcropsOnly, ResourcesOnly, OutcropsAndResources }
    // Random retains its original value and settings-file name for existing runs.
    internal enum SpawnMode { Vanilla = 0, EntireSafeShallows = 1, Random = 2, RandomMoreShallow = 3, RandomLessShallow = 4 }

    internal sealed class GenerationOptions
    {
        internal const int MaxFragments = 5;
        internal const int MaxFragmentBiomes = 4;
        internal bool DuplicateScanRewards = true;
        internal CreatureMode Creatures;
        internal ResourceMode Resources;
        internal bool RandomizeLeviathans;
        internal bool LargerFish;
        internal bool Tools;
        internal bool VanillaUpgradeChains;
        internal bool RandomizeHatchingEnzymes;
        internal Difficulty RecipeCost = Difficulty.Medium;
        internal Difficulty DirectDifficultyScale = Difficulty.Medium;
        internal Difficulty Distribution = Difficulty.Medium;
        internal SpawnMode SpawnMode = SpawnMode.Random;
        internal double CostMultiplier { get { return new[] { 0.5, 1.0, 2.0, 3.0 }[(int)RecipeCost]; } }
        internal int MaxPerIngredient { get { return new[] { 3, 4, 6, 8 }[(int)Distribution]; } }
        internal int MaxTypes { get { return new[] { 5, 6, 8, 10 }[(int)Distribution]; } }
        internal int MaxSize { get { return new[] { 12, 20, 30, 40 }[(int)Distribution]; } }
        internal GenerationOptions Copy() { return (GenerationOptions)MemberwiseClone(); }
        internal int Quantity(SeedRandom random, int maximum)
        {
            double value = random.Unit();
            // Reference RandomDistribution.ApplyFunction: PreferLow / Normal / PreferHigh.
            // Super High keeps PreferHigh weighting and raises the fixed limits.
            if (Distribution == Difficulty.Low) value = Math.Min(1.0, 2.0 * Math.Pow(value - 1.0, 2));
            else if (Distribution == Difficulty.High || Distribution == Difficulty.SuperHigh) value = Math.Min(1.0, 2.0 * value * value);
            return 1 + Math.Min(maximum - 1, (int)(maximum * value));
        }
    }
}
