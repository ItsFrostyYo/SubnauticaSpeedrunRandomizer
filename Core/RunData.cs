using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;

namespace ItsFrosti.SpeedrunRandomizer
{
    internal sealed class RunData
    {
        internal const int Ruleset = 21;
        internal int GenerationVersion = Ruleset;
        internal GenerationOptions Options = new GenerationOptions();
        internal TechType BaseTheme;
        internal bool SwapMushrooms;
        internal readonly Dictionary<int, int> Leviathans = new Dictionary<int, int>();
        internal string Seed;
        internal bool Blueprints, Recipes, Spawn;
        internal bool HasSpawn;
        internal float X, Z;
        internal readonly Dictionary<TechType, TechType> Fragments = new Dictionary<TechType, TechType>();
        internal readonly Dictionary<TechType, TechType> Databoxes = new Dictionary<TechType, TechType>();
        internal readonly Dictionary<TechType, RecipeData> RecipeMap = new Dictionary<TechType, RecipeData>();
        internal readonly Dictionary<TechType, int> FragmentCounts = new Dictionary<TechType, int>();
        internal readonly Dictionary<TechType, List<int>> FragmentBiomes = new Dictionary<TechType, List<int>>();
        internal readonly Dictionary<TechType, Dictionary<int, float>> FragmentRates = new Dictionary<TechType, Dictionary<int, float>>();
        internal readonly Dictionary<TechType, TechType> ExtraMappings = new Dictionary<TechType, TechType>();
        internal readonly Dictionary<TechType, int> ResourceDepths = new Dictionary<TechType, int>();
        internal readonly List<ExtraSpawn> ExtraSpawns = new List<ExtraSpawn>();
        internal readonly List<TechType> ExtraTypes = new List<TechType>();
        internal readonly List<RewardEntry> DuplicateRewards = new List<RewardEntry>();

        internal void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string staging = path + ".tmp";
            var settings = new XmlWriterSettings { Indent = true };
            using (XmlWriter writer = XmlWriter.Create(staging, settings))
            {
                writer.WriteStartElement("randomizer");
                writer.WriteAttributeString("ruleset", GenerationVersion.ToString(CultureInfo.InvariantCulture));
                writer.WriteAttributeString("seed", Seed);
                writer.WriteAttributeString("blueprints", XmlConvert.ToString(Blueprints));
                writer.WriteAttributeString("recipes", XmlConvert.ToString(Recipes));
                writer.WriteAttributeString("spawn", XmlConvert.ToString(Spawn));
                writer.WriteAttributeString("hasSpawn", XmlConvert.ToString(HasSpawn));
                writer.WriteAttributeString("x", XmlConvert.ToString(X));
                writer.WriteAttributeString("z", XmlConvert.ToString(Z));
                if (GenerationVersion >= 2)
                {
                    writer.WriteStartElement("options");
                    writer.WriteAttributeString("duplicateRewards", XmlConvert.ToString(Options.DuplicateScanRewards));
                    writer.WriteAttributeString("largerFish", XmlConvert.ToString(Options.LargerFish));
                    writer.WriteAttributeString("tools", XmlConvert.ToString(Options.Tools));
                    writer.WriteAttributeString("upgradeChains", XmlConvert.ToString(Options.VanillaUpgradeChains));
                    if (GenerationVersion >= 20) writer.WriteAttributeString("randomizeHatchingEnzymes", XmlConvert.ToString(Options.RandomizeHatchingEnzymes));
                    writer.WriteAttributeString("cost", ((int)Options.RecipeCost).ToString(CultureInfo.InvariantCulture));
                    if (GenerationVersion >= 21) writer.WriteAttributeString("directDifficultyScale", ((int)Options.DirectDifficultyScale).ToString(CultureInfo.InvariantCulture));
                    writer.WriteAttributeString("distribution", ((int)Options.Distribution).ToString(CultureInfo.InvariantCulture));
                    writer.WriteAttributeString("baseTheme", BaseTheme.ToString());
                    if (GenerationVersion >= 3) writer.WriteAttributeString("spawnMode", ((int)Options.SpawnMode).ToString(CultureInfo.InvariantCulture));
                    writer.WriteEndElement();
                    if (GenerationVersion >= 4) {
                        writer.WriteStartElement("extraRandomization");
                        writer.WriteAttributeString("creatures", ((int)Options.Creatures).ToString(CultureInfo.InvariantCulture));
                        writer.WriteAttributeString("resources", ((int)Options.Resources).ToString(CultureInfo.InvariantCulture));
                        if (GenerationVersion >= 7) writer.WriteAttributeString("swapMushrooms", XmlConvert.ToString(SwapMushrooms));
                        if (GenerationVersion >= 8) writer.WriteAttributeString("leviathans", XmlConvert.ToString(Options.RandomizeLeviathans));
                        if (GenerationVersion >= 5) {
                            WriteMap(writer, "mapping", ExtraMappings);
                            var accessKeys = new List<TechType>(ResourceDepths.Keys); accessKeys.Sort();
                            foreach (TechType type in accessKeys) {
                                writer.WriteStartElement("access"); writer.WriteAttributeString("type", type.ToString());
                                writer.WriteAttributeString("depth", XmlConvert.ToString(ResourceDepths[type])); writer.WriteEndElement();
                            }
                        }
                        if (GenerationVersion >= 8) {
                            for (int source = 0; source < LeviathanHabitats.SpeciesCount; source++) {
                                int target;
                                if (!Leviathans.TryGetValue(source, out target)) continue;
                                writer.WriteStartElement("leviathan");
                                writer.WriteAttributeString("source", XmlConvert.ToString(source));
                                writer.WriteAttributeString("target", XmlConvert.ToString(target));
                                writer.WriteEndElement();
                            }
                        }
                        foreach (TechType type in ExtraTypes) writer.WriteElementString("type", type.ToString());
                        foreach (ExtraSpawn entry in ExtraSpawns) {
                            writer.WriteStartElement("spawn");
                            writer.WriteAttributeString("biome", XmlConvert.ToString(entry.Biome));
                            writer.WriteAttributeString("classId", entry.ClassId);
                            writer.WriteAttributeString("count", XmlConvert.ToString(entry.Count));
                            writer.WriteAttributeString("rate", XmlConvert.ToString(entry.Rate));
                            writer.WriteEndElement();
                        }
                        writer.WriteEndElement();
                    }
                    writer.WriteStartElement("fragmentSettings");
                    var fragmentKeys = new List<TechType>(FragmentCounts.Keys); fragmentKeys.Sort();
                    foreach (TechType type in fragmentKeys)
                    {
                        writer.WriteStartElement("fragment");
                        writer.WriteAttributeString("type", type.ToString());
                        writer.WriteAttributeString("scans", XmlConvert.ToString(FragmentCounts[type]));
                        foreach (int biome in FragmentBiomes[type])
                        {
                            writer.WriteStartElement("biome");
                            writer.WriteAttributeString("rate", XmlConvert.ToString(FragmentRates[type][biome]));
                            writer.WriteString(XmlConvert.ToString(biome)); writer.WriteEndElement();
                        }
                        writer.WriteEndElement();
                    }
                    writer.WriteEndElement();
                    writer.WriteStartElement("duplicateRewards");
                    foreach (RewardEntry reward in DuplicateRewards)
                    {
                        writer.WriteStartElement("reward"); writer.WriteAttributeString("type", reward.Type.ToString());
                        writer.WriteAttributeString("weight", XmlConvert.ToString(reward.Weight)); writer.WriteEndElement();
                    }
                    writer.WriteEndElement();
                }
                WriteMap(writer, "fragments", Fragments);
                WriteMap(writer, "databoxes", Databoxes);
                writer.WriteStartElement("recipeMap");
                var keys = new List<TechType>(RecipeMap.Keys); keys.Sort();
                foreach (TechType key in keys)
                {
                    RecipeData recipe = RecipeMap[key];
                    writer.WriteStartElement("recipe");
                    writer.WriteAttributeString("type", key.ToString());
                    writer.WriteAttributeString("amount", XmlConvert.ToString(recipe.craftAmount));
                    foreach (IngredientData ingredient in recipe.Ingredients)
                    {
                        writer.WriteStartElement("ingredient");
                        writer.WriteAttributeString("type", ingredient.techType.ToString());
                        writer.WriteAttributeString("amount", XmlConvert.ToString(ingredient.amount));
                        writer.WriteEndElement();
                    }
                    foreach (TechType linked in recipe.Linked)
                        writer.WriteElementString("linked", linked.ToString());
                    writer.WriteEndElement();
                }
                writer.WriteEndElement();
                writer.WriteEndElement();
            }
            if (File.Exists(path)) File.Replace(staging, path, null);
            else File.Move(staging, path);
        }

        private static void WriteMap(XmlWriter writer, string name, Dictionary<TechType, TechType> map)
        {
            writer.WriteStartElement(name);
            var keys = new List<TechType>(map.Keys); keys.Sort();
            foreach (TechType key in keys)
            {
                writer.WriteStartElement("entry");
                writer.WriteAttributeString("from", key.ToString());
                writer.WriteAttributeString("to", map[key].ToString());
                writer.WriteEndElement();
            }
            writer.WriteEndElement();
        }

        internal static RunData Load(string path)
        {
            if (new FileInfo(path).Length > 2000000) throw new FormatException("Randomizer save data is too large.");
            var document = new XmlDocument { XmlResolver = null };
            var settings = new XmlReaderSettings { ProhibitDtd = true, XmlResolver = null };
            using (XmlReader reader = XmlReader.Create(path, settings)) document.Load(reader);
            XmlElement root = document.DocumentElement;
            int ruleset;
            if (root == null || root.Name != "randomizer" ||
                !int.TryParse(root.GetAttribute("ruleset"), NumberStyles.None, CultureInfo.InvariantCulture, out ruleset) ||
                ruleset < 1 || ruleset > Ruleset)
                throw new FormatException("Unsupported randomizer save ruleset. Keep the matching mod version for this save.");
            var run = new RunData {
                GenerationVersion = ruleset,
                Seed = root.GetAttribute("seed"),
                Blueprints = XmlConvert.ToBoolean(root.GetAttribute("blueprints")),
                Recipes = XmlConvert.ToBoolean(root.GetAttribute("recipes")),
                Spawn = XmlConvert.ToBoolean(root.GetAttribute("spawn")),
                HasSpawn = XmlConvert.ToBoolean(root.GetAttribute("hasSpawn")),
                X = XmlConvert.ToSingle(root.GetAttribute("x")), Z = XmlConvert.ToSingle(root.GetAttribute("z"))
            };
            if (string.IsNullOrEmpty(run.Seed) || run.Seed.Length > 128 ||
                float.IsNaN(run.X) || float.IsInfinity(run.X) || float.IsNaN(run.Z) || float.IsInfinity(run.Z) ||
                !SpawnRandomizer.InMapBounds(run.X, run.Z))
                throw new FormatException("Invalid saved seed or spawn location.");
            ReadMap(root, "fragments", run.Fragments);
            ReadMap(root, "databoxes", run.Databoxes);
            if (run.GenerationVersion >= 2) run.ReadOptions(root);
            else run.Options.DuplicateScanRewards = false;
            if (run.GenerationVersion < 3) run.Options.SpawnMode = run.Spawn ? SpawnMode.Random : SpawnMode.Vanilla;
            if (run.GenerationVersion >= 3 && run.Spawn != (run.Options.SpawnMode != SpawnMode.Vanilla)) throw new FormatException("Saved spawn mode is inconsistent.");
            if (run.HasSpawn && !(run.Options.SpawnMode == SpawnMode.EntireSafeShallows ?
                SpawnRandomizer.OutsideInitialRadiation(run.X, run.Z) : SpawnRandomizer.InBoundsAndOutsideRadiation(run.X, run.Z)))
                throw new FormatException("Saved spawn lies inside its excluded radiation zone.");
            foreach (XmlElement element in root.SelectNodes("recipeMap/recipe"))
            {
                var recipe = new RecipeData(Positive(element.GetAttribute("amount")));
                foreach (XmlElement item in element.SelectNodes("ingredient"))
                    recipe.Ingredients.Add(new IngredientData(ParseTech(item.GetAttribute("type")), Positive(item.GetAttribute("amount"))));
                foreach (XmlElement item in element.SelectNodes("linked")) recipe.Linked.Add(ParseTech(item.InnerText));
                if (recipe.ingredientCount == 0) throw new FormatException("Saved recipe has no ingredients.");
                run.RecipeMap.Add(ParseTech(element.GetAttribute("type")), recipe);
            }
            if (run.Blueprints && (run.Fragments.Count == 0 || run.Databoxes.Count == 0))
                throw new FormatException("Saved blueprint mappings are missing.");
            if (run.Recipes && run.RecipeMap.Count == 0) throw new FormatException("Saved recipes are missing.");
            return run;
        }
        private void ReadOptions(XmlElement root)
        {
            var options = root.SelectSingleNode("options") as XmlElement;
            if (options == null) throw new FormatException("Saved randomizer options are missing.");
            int cost = XmlConvert.ToInt32(options.GetAttribute("cost")), distribution = XmlConvert.ToInt32(options.GetAttribute("distribution"));
            if (cost < 0 || cost > 3 || distribution < 0 || distribution > 3) throw new FormatException("Invalid saved recipe preset.");
            int directDifficultyScale = GenerationVersion >= 21
                ? XmlConvert.ToInt32(options.GetAttribute("directDifficultyScale")) : cost;
            if (directDifficultyScale < 0 || directDifficultyScale > 3) throw new FormatException("Invalid saved direct difficulty scale.");
            Options = new GenerationOptions {
                DuplicateScanRewards = XmlConvert.ToBoolean(options.GetAttribute("duplicateRewards")),
                LargerFish = XmlConvert.ToBoolean(options.GetAttribute("largerFish")),
                Tools = XmlConvert.ToBoolean(options.GetAttribute("tools")),
                VanillaUpgradeChains = XmlConvert.ToBoolean(options.GetAttribute("upgradeChains")),
                RandomizeHatchingEnzymes = GenerationVersion >= 20 && XmlConvert.ToBoolean(options.GetAttribute("randomizeHatchingEnzymes")),
                RecipeCost = (Difficulty)cost, DirectDifficultyScale = (Difficulty)directDifficultyScale,
                Distribution = (Difficulty)distribution
            };
            if (GenerationVersion >= 3)
            {
                int mode = XmlConvert.ToInt32(options.GetAttribute("spawnMode"));
                if (!Enum.IsDefined(typeof(SpawnMode), mode) || (GenerationVersion < 12 && mode > (int)SpawnMode.Random)) throw new FormatException("Invalid saved spawn mode.");
                Options.SpawnMode = (SpawnMode)mode;
            }
            if (GenerationVersion >= 5) {
                ReadMap(root, "extraRandomization/mapping", ExtraMappings);
                foreach (XmlElement e in root.SelectNodes("extraRandomization/access")) {
                    int depth = XmlConvert.ToInt32(e.GetAttribute("depth"));
                    if (depth < 0 || depth > 10000) throw new FormatException("Invalid resource access depth.");
                    ResourceDepths.Add(ParseTech(e.GetAttribute("type")), depth);
                }
            }
            if (GenerationVersion >= 4) {
                var extra = root.SelectSingleNode("extraRandomization") as XmlElement;
                if (extra == null) throw new FormatException("Saved extra randomization is missing.");
                int creatures = XmlConvert.ToInt32(extra.GetAttribute("creatures")), resources = XmlConvert.ToInt32(extra.GetAttribute("resources"));
                if (creatures < 0 || creatures > 3 || resources < 0 || resources > 3) throw new FormatException("Invalid extra randomization mode.");
                Options.Creatures = (CreatureMode)creatures; Options.Resources = (ResourceMode)resources;
                if (GenerationVersion >= 7) {
                    SwapMushrooms = XmlConvert.ToBoolean(extra.GetAttribute("swapMushrooms"));
                    if (SwapMushrooms && !ExtraRandomizer.LooseResourcesEnabled(Options))
                        throw new FormatException("Saved mushroom swap requires loose resource randomization.");
                }
                if (GenerationVersion >= 8) {
                    Options.RandomizeLeviathans = XmlConvert.ToBoolean(extra.GetAttribute("leviathans"));
                    var targets = new HashSet<int>();
                    foreach (XmlElement e in extra.SelectNodes("leviathan")) {
                        int source = XmlConvert.ToInt32(e.GetAttribute("source")), target = XmlConvert.ToInt32(e.GetAttribute("target"));
                        if (source < 0 || source >= LeviathanHabitats.SpeciesCount || target < 0 || target >= LeviathanHabitats.SpeciesCount ||
                            Leviathans.ContainsKey(source) || !targets.Add(target)) throw new FormatException("Invalid leviathan habitat mapping.");
                        Leviathans.Add(source, target);
                    }
                    if (Leviathans.Count != (Options.RandomizeLeviathans ? LeviathanHabitats.SpeciesCount : 0) ||
                        (Options.RandomizeLeviathans && Leviathans[LeviathanHabitats.AdultGhost] == LeviathanHabitats.JuvenileGhost))
                        throw new FormatException("Saved leviathan habitat mapping has an invalid Void assignment.");
                }
                foreach (XmlElement e in extra.SelectNodes("type")) {
                    TechType type = ParseTech(e.InnerText);
                    if (ExtraTypes.Contains(type) || !ExtraRandomizer.IsEligible(type, Options, GenerationVersion)) throw new FormatException("Invalid saved extra spawn type.");
                    ExtraTypes.Add(type);
                }
                foreach (XmlElement e in extra.SelectNodes("spawn")) {
                    int biome = XmlConvert.ToInt32(e.GetAttribute("biome"));
                    float rate = XmlConvert.ToSingle(e.GetAttribute("rate"));
                    string classId = e.GetAttribute("classId"); Guid id;
                    if (!Enum.IsDefined(typeof(BiomeType), biome) || rate <= 0 || float.IsNaN(rate) || float.IsInfinity(rate) || !TryGuid(classId, out id))
                        throw new FormatException("Invalid saved extra spawn.");
                    ExtraSpawns.Add(new ExtraSpawn { Biome = biome, ClassId = classId, Count = Positive(e.GetAttribute("count")), Rate = rate });
                }
                if (GenerationVersion >= 5 && (ExtraMappings.Count != ExtraTypes.Count || ExtraTypes.Exists(type => !ExtraMappings.ContainsKey(type))))
                    throw new FormatException("Saved habitat mappings do not match their spawn types.");
                if ((Options.Creatures != CreatureMode.Off || Options.Resources != ResourceMode.Off) && (ExtraTypes.Count == 0 || ExtraSpawns.Count == 0))
                    throw new FormatException("Saved extra spawn distributions are incomplete.");
            }
            BaseTheme = options.GetAttribute("baseTheme") == "None" ? TechType.None : ParseTech(options.GetAttribute("baseTheme"));
            foreach (XmlElement element in root.SelectNodes("fragmentSettings/fragment"))
            {
                TechType type = ParseTech(element.GetAttribute("type"));
                int scans = XmlConvert.ToInt32(element.GetAttribute("scans"));
                if (scans < 2 || scans > GenerationOptions.MaxFragments) throw new FormatException("Invalid fragment scan count.");
                var biomes = new List<int>();
                var rates = new Dictionary<int, float>();
                foreach (XmlElement biome in element.SelectNodes("biome"))
                {
                    int value = XmlConvert.ToInt32(biome.InnerText);
                    if (!Enum.IsDefined(typeof(BiomeType), value) || biomes.Contains(value)) throw new FormatException("Invalid saved fragment biome.");
                    biomes.Add(value);
                    float rate = XmlConvert.ToSingle(biome.GetAttribute("rate"));
                    if (rate <= 0 || float.IsInfinity(rate) || float.IsNaN(rate)) throw new FormatException("Invalid saved fragment rate.");
                    rates.Add(value, rate);
                }
                if (biomes.Count < 1 || biomes.Count > GenerationOptions.MaxFragmentBiomes) throw new FormatException("Invalid fragment biome count.");
                FragmentCounts.Add(type, scans); FragmentBiomes.Add(type, biomes); FragmentRates.Add(type, rates);
            }
            if (Blueprints && GenerationVersion < 6 && FragmentCounts.Count != Fragments.Count) throw new FormatException("Saved fragment settings are incomplete.");
            foreach (XmlElement element in root.SelectNodes("duplicateRewards/reward"))
            {
                double weight = XmlConvert.ToDouble(element.GetAttribute("weight"));
                if (weight <= 0 || double.IsNaN(weight) || double.IsInfinity(weight)) throw new FormatException("Invalid reward weight.");
                DuplicateRewards.Add(new RewardEntry { Type = ParseTech(element.GetAttribute("type")), Weight = weight });
            }
            if (Blueprints && Options.DuplicateScanRewards && DuplicateRewards.Count == 0) throw new FormatException("Saved duplicate rewards are missing.");
        }
        private static bool TryGuid(string text, out Guid value) {
            try { value = new Guid(text); return true; } catch (FormatException) { value = Guid.Empty; return false; }
        }
        private static int Positive(string text)
        {
            int value = XmlConvert.ToInt32(text);
            if (value < 1 || value > 1000) throw new FormatException("Invalid saved quantity.");
            return value;
        }
        internal static TechType ParseTech(string text)
        {
            TechType type = (TechType)Enum.Parse(typeof(TechType), text, true);
            if (type == TechType.None || !Enum.IsDefined(typeof(TechType), type)) throw new FormatException("Unknown saved TechType: " + text);
            return type;
        }
        private static void ReadMap(XmlElement root, string name, Dictionary<TechType, TechType> map)
        {
            var destinations = new HashSet<TechType>();
            foreach (XmlElement element in root.SelectNodes(name + "/entry"))
            {
                TechType target = ParseTech(element.GetAttribute("to"));
                if (!destinations.Add(target)) throw new FormatException("Blueprint mapping is not a permutation.");
                map.Add(ParseTech(element.GetAttribute("from")), target);
            }
            foreach (TechType target in destinations)
                if (!map.ContainsKey(target)) throw new FormatException("Blueprint mapping lost coverage.");
        }
    }

    internal sealed class RewardEntry
    {
        internal TechType Type;
        internal double Weight;
    }
}
