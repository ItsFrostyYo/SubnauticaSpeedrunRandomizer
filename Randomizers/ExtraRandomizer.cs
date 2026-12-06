using System;
using System.Collections.Generic;
using UWE;

namespace ItsFrosti.SpeedrunRandomizer
{
    internal sealed class ExtraSpawn
    {
        internal int Biome, Count;
        internal string ClassId;
        internal float Rate;
    }

    internal static class ExtraRandomizer
    {
        private static readonly HashSet<TechType> fish = Types("Peeper GarryFish HoleFish Boomerang Bladderfish Hoverfish Eyeye Hoopfish Spadefish Reginald Oculus Spinefish LavaBoomerang LavaEyeye HoopfishSchool");
        private static readonly HashSet<TechType> creatures = Types("RabbitRay Gasopod Stalker Sandshark BoneShark Mesmer Shocker Crabsnake CrabSquid LavaLizard Biter Bleeder Blighter GhostRayBlue GhostRayRed SpineEel LavaLarva WarperSpawner CrashHome Jumper CaveCrawler Rockgrub Shuttlebug Skyray");
        private static readonly HashSet<TechType> ground = Types("Jumper CaveCrawler Rockgrub Shuttlebug");
        private static readonly HashSet<TechType> outcrops = Types("LimestoneChunk SandstoneChunk ShaleChunk");
        private static readonly HashSet<TechType> resources = Types("Quartz Salt Lithium Magnetite AluminumOxide UraniniteCrystal Sulphur Nickel Kyanite JellyPlant");
        private static readonly Dictionary<TechType, TechType> eggs = EggPairs();
        private static readonly HashSet<TechType> wildEggs = new HashSet<TechType>(eggs.Values);
        internal static bool IsFish(TechType type) { return fish.Contains(type); }
        internal static IEnumerable<KeyValuePair<TechType, TechType>> EggPairsByCreature { get { return eggs; } }

        private static HashSet<TechType> Types(string text)
        {
            var set = new HashSet<TechType>();
            foreach (string name in text.Split(' ')) {
                try { set.Add(RunData.ParseTech(name)); } catch (ArgumentException) { }
            }
            return set;
        }
        private static Dictionary<TechType, TechType> EggPairs()
        {
            var result = new Dictionary<TechType, TechType>();
            foreach (string pair in ("RabbitRay:RabbitrayEgg Gasopod:GasopodEgg Stalker:StalkerEgg Sandshark:SandsharkEgg BoneShark:BonesharkEgg Mesmer:MesmerEgg Shocker:ShockerEgg Crabsnake:CrabsnakeEgg CrabSquid:CrabsquidEgg LavaLizard:LavaLizardEgg CrashHome:CrashEgg Spadefish:SpadefishEgg").Split(' ')) {
                string[] names = pair.Split(':'); result.Add(RunData.ParseTech(names[0]), RunData.ParseTech(names[1]));
            }
            return result;
        }
        internal static bool IsEligible(TechType type, GenerationOptions options, int version = RunData.Ruleset)
        {
            bool c = options.Creatures == CreatureMode.Creatures || options.Creatures == CreatureMode.CreaturesAndFish;
            bool f = options.Creatures == CreatureMode.Fish || options.Creatures == CreatureMode.CreaturesAndFish;
            if ((c && creatures.Contains(type)) || (f && fish.Contains(type))) return true;
            foreach (var pair in eggs) if (pair.Value == type && ((c && creatures.Contains(pair.Key)) || (f && fish.Contains(pair.Key)))) return true;
            return ((options.Resources == ResourceMode.OutcropsOnly || options.Resources == ResourceMode.OutcropsAndResources) && outcrops.Contains(type)) ||
                (LooseResourcesEnabled(options) && IsLooseResource(type, version));
        }
        internal static bool LooseResourcesEnabled(GenerationOptions options)
        {
            return options.Resources == ResourceMode.ResourcesOnly || options.Resources == ResourceMode.OutcropsAndResources;
        }

        private static bool IsLooseResource(TechType type, int version)
        {
            if (type == TechType.Diamond) return version < 7;
            if (type == TechType.Titanium || type == TechType.Copper || type == TechType.Gold || type == TechType.Silver || type == TechType.Lead)
                return version < 6;
            return resources.Contains(type) && (type != TechType.JellyPlant || version >= 6);
        }

        private static string Group(TechType type)
        {
            if (outcrops.Contains(type)) return "outcrops";
            if (resources.Contains(type)) return "resources";
            if (type == TechType.Boomerang || type == TechType.LavaBoomerang || type == TechType.Eyeye ||
                type == TechType.LavaEyeye || type == TechType.Peeper || type == TechType.Oculus) return "paired-fish";
            if (fish.Contains(type)) return type == TechType.HoopfishSchool ? "fish-schools" : eggs.ContainsKey(type) ? "fish-with-eggs" : "fish";
            if (type == TechType.Skyray) return "birds";
            if (type == TechType.Rockgrub) return "tiny-ground-creatures";
            if (type == TechType.CaveCrawler) return "medium-ground-creatures";
            if (ground.Contains(type)) return "small-ground-creatures";
            if (type == TechType.CrashHome) return "crashfish-nest";
            if (type == TechType.Mesmer) return "mesmer";
            if (eggs.ContainsKey(type))
                return type == TechType.CrabSquid || type == TechType.Crabsnake || type == TechType.Shocker || type == TechType.Gasopod || type == TechType.LavaLizard
                    ? "large-swimmers-with-eggs" : "medium-swimmers-with-eggs";
            if (type == TechType.Biter || type == TechType.Blighter || type == TechType.Bleeder || type == TechType.LavaLarva) return "small-swimmers";
            return type == TechType.SpineEel ? "large-swimmers" : "medium-swimmers";
        }
        internal static string Family(int biome) { return ((BiomeType)biome).ToString().Split('_')[0].ToLowerInvariant(); }
        internal static bool Natural(int biome)
        {
            string name = ((BiomeType)biome).ToString().ToLowerInvariant();
            return !name.Contains("prison") && !name.Contains("aquarium") && !name.Contains("void") && !name.Contains("barrier") && !name.StartsWith("ship") && !name.StartsWith("aurora") && !name.StartsWith("precursor");
        }
        internal static void Generate(RunData run)
        {
            if (run.Options.Creatures == CreatureMode.Off && run.Options.Resources == ResourceMode.Off) return;
            Generate(run, LootDistributionData.Load("Balance/EntityDistributions"), WorldEntityDatabase.main.infos);
        }
        // A pure entry point also lets tests exercise the exact native tables for many seeds.
        internal static void Generate(RunData run, LootDistributionData native, Dictionary<string, WorldEntityInfo> infos)
        {
            var models = new Dictionary<TechType, List<string>>();
            var sources = new Dictionary<TechType, List<ExtraSpawn>>();
            var eggTypes = new HashSet<TechType>(eggs.Values);
            var ids = new List<string>(native.srcDistribution.Keys); ids.Sort(StringComparer.Ordinal);
            foreach (string id in ids) {
                WorldEntityInfo info;
                if (!infos.TryGetValue(id, out info) || !IsEligible(info.techType, run.Options, run.GenerationVersion)) continue;
                List<ExtraSpawn> list;
                if (!sources.TryGetValue(info.techType, out list)) {
                    list = new List<ExtraSpawn>(); sources.Add(info.techType, list);
                    models.Add(info.techType, new List<string>());
                }
                models[info.techType].Add(id);
                foreach (var b in native.srcDistribution[id].distribution) if (b.count > 0 && b.probability > 0 && Natural((int)b.biome))
                    list.Add(new ExtraSpawn { ClassId = id, Biome = (int)b.biome, Count = b.count, Rate = b.probability });
            }
            var types = new List<TechType>();
            foreach (var pair in sources) if (pair.Value.Count > 0 && !eggTypes.Contains(pair.Key)) types.Add(pair.Key);
            types.Sort();
            var groups = new SortedDictionary<string, List<TechType>>(StringComparer.Ordinal);
            foreach (TechType type in types) {
                string group = Group(type); List<TechType> list;
                if (!groups.TryGetValue(group, out list)) { list = new List<TechType>(); groups.Add(group, list); }
                list.Add(type);
            }
            var salvage = new HashSet<string>();
            if (sources.ContainsKey(TechType.Stalker)) foreach (var pair in native.srcDistribution) {
                WorldEntityInfo wi;
                if (!infos.TryGetValue(pair.Key, out wi) || wi.techType != TechType.ScrapMetal) continue;
                foreach (var site in pair.Value.distribution)
                    if (site.count > 0 && site.probability > 0 && WorldAccess.BiomeDepth((int)site.biome) <= 200)
                        salvage.Add(Family((int)site.biome));
            }

            foreach (var group in groups) {
                var random = new SeedRandom(SeedRandom.Domain(run.Seed, "habitat-permutation-v9/" + group.Key));
                if (group.Key == "paired-fish" && group.Value.Count == 6) {
                    AssignFishPairs(run, random);
                    continue;
                }
                // Try multiple seeded permutations and retain the one with the fewest unchanged
                // species. The native assignment always provides a valid fallback.
                var best = new List<TechType>(group.Value);
                var targets = new List<TechType>(group.Value);
                int bestChanges = 0;
                for (int attempt = 0; attempt < 160 && bestChanges < group.Value.Count; attempt++) {
                    random.Shuffle(targets);
                    int changes = 0;
                    bool valid = true;
                    for (int i = 0; i < targets.Count && valid; i++) {
                        TechType source = group.Value[i];
                        if (source != targets[i]) changes++;
                        if (targets[i] == TechType.Stalker)
                            valid = sources[source].Exists(site => WorldAccess.BiomeDepth(site.Biome) <= 200 && salvage.Contains(Family(site.Biome)));
                        if (targets[i] == TechType.CrabSquid) {
                            TechType egg;
                            valid = CrabsquidHabitatAllowed(sources[source]) &&
                                (!eggs.TryGetValue(source, out egg) || !sources.ContainsKey(egg) || CrabsquidHabitatAllowed(sources[egg]));
                        }
                    }
                    if (!valid || changes <= bestChanges) continue;
                    best = new List<TechType>(targets);
                    bestChanges = changes;
                }
                for (int i = 0; i < best.Count; i++) run.ExtraMappings.Add(group.Value[i], best[i]);
            }
            foreach (TechType source in types) {
                TechType target = run.ExtraMappings[source];
                TechType sourceEgg, targetEgg;
                bool hasSource = eggs.TryGetValue(source, out sourceEgg), hasTarget = eggs.TryGetValue(target, out targetEgg);
                if (hasSource != hasTarget) throw new InvalidOperationException("Incompatible egg habitat swap.");
                if (hasSource) {
                    if (!sources.ContainsKey(sourceEgg) || !models.ContainsKey(targetEgg)) throw new InvalidOperationException("Missing native egg sites for " + source);
                    run.ExtraMappings.Add(sourceEgg, targetEgg);
                }
            }
            var keys = new List<TechType>(run.ExtraMappings.Keys); keys.Sort();
            foreach (TechType source in keys) {
                TechType target = run.ExtraMappings[source]; run.ExtraTypes.Add(source);
                foreach (ExtraSpawn entry in sources[source]) {
                    var random = new SeedRandom(SeedRandom.Add(SeedRandom.Add(SeedRandom.Domain(run.Seed, "habitat-model-v5"), (int)target), entry.Biome));
                    string id = models[target][random.Next(models[target].Count)];
                    // Exactly one replacement with the native count and probability. No retained
                    // population, additional floor slots, or additions to other species' habitats.
                    run.ExtraSpawns.Add(new ExtraSpawn { Biome = entry.Biome, ClassId = id, Count = entry.Count, Rate = entry.Rate });
                }
            }
            Validate(run, native, infos);
            if (run.GenerationVersion >= 10) {
                RedistributeFish(run, infos, models);
                ImproveEggAvailability(run, native, infos, models);
            }
            run.ExtraSpawns.Sort(Compare);
        }
        private static void RedistributeFish(RunData run, Dictionary<string, WorldEntityInfo> infos,
            Dictionary<TechType, List<string>> models)
        {
            var habitats = new SortedDictionary<string, Dictionary<TechType, List<ExtraSpawn>>>(StringComparer.Ordinal);
            foreach (ExtraSpawn entry in run.ExtraSpawns) {
                TechType type = infos[entry.ClassId].techType;
                // Related fish stay separate and egg-bearing fish retain their matching egg sites.
                if (!fish.Contains(type) || Group(type) != "fish") continue;
                string family = Family(entry.Biome);
                Dictionary<TechType, List<ExtraSpawn>> byType;
                if (!habitats.TryGetValue(family, out byType)) {
                    byType = new Dictionary<TechType, List<ExtraSpawn>>();
                    habitats.Add(family, byType);
                }
                List<ExtraSpawn> bundle;
                if (!byType.TryGetValue(type, out bundle)) { bundle = new List<ExtraSpawn>(); byType.Add(type, bundle); }
                bundle.Add(entry);
            }
            var random = new SeedRandom(SeedRandom.Domain(run.Seed, "local-fish-habitats-v10"));
            var used = new HashSet<ExtraSpawn>();
            foreach (string starter in new[] { "safeshallows", "kelp", "grassyplateaus" }) {
                Dictionary<TechType, List<ExtraSpawn>> home;
                if (!habitats.TryGetValue(starter, out home)) continue;
                for (int pass = 0; pass < 2; pass++) {
                    var choices = new List<Action>();
                    var largerExchanges = new List<Action>();
                    var locals = new List<TechType>(home.Keys); locals.Sort();
                    foreach (TechType local in locals) {
                        var localSites = home[local];
                        if (used.Contains(localSites[0])) continue;
                        var exchanges = new SortedDictionary<TechType, List<Dictionary<TechType, List<ExtraSpawn>>>>();
                        foreach (var remote in habitats) {
                            if (remote.Key == "safeshallows" || remote.Key == "kelp" || remote.Key == "grassyplateaus" ||
                                remote.Value.ContainsKey(local)) continue;
                            foreach (var visitor in remote.Value) {
                                if (home.ContainsKey(visitor.Key) || used.Contains(visitor.Value[0])) continue;
                                List<Dictionary<TechType, List<ExtraSpawn>>> destinations;
                                if (!exchanges.TryGetValue(visitor.Key, out destinations)) {
                                    destinations = new List<Dictionary<TechType, List<ExtraSpawn>>>();
                                    exchanges.Add(visitor.Key, destinations);
                                }
                                destinations.Add(remote.Value);
                            }
                        }
                        foreach (var exchange in exchanges) {
                            TechType visitor = exchange.Key;
                            var destinations = exchange.Value;
                            Action swap = delegate {
                                ReplaceFishBundle(home, local, visitor, models[visitor][0], used);
                                int remoteCount = Math.Min(2, destinations.Count);
                                random.Shuffle(destinations);
                                for (int i = 0; i < remoteCount; i++)
                                    ReplaceFishBundle(destinations[i], visitor, local, models[local][0], used);
                            };
                            (destinations.Count >= 2 ? largerExchanges : choices).Add(swap);
                        }
                    }
                    // Trading one habitat for two varies each species' range while each biome
                    // keeps its original number of species, spawn counts and probabilities.
                    if (largerExchanges.Count > 0) choices = largerExchanges;
                    if (choices.Count == 0) break;
                    choices[random.Next(choices.Count)]();
                }
            }
        }

        private static void ReplaceFishBundle(Dictionary<TechType, List<ExtraSpawn>> habitat, TechType original,
            TechType replacement, string classId, HashSet<ExtraSpawn> used)
        {
            var sites = habitat[original];
            foreach (ExtraSpawn site in sites) site.ClassId = classId;
            used.Add(sites[0]);
            habitat.Remove(original);
            habitat.Add(replacement, sites);
        }

        private static void ImproveEggAvailability(RunData run, LootDistributionData native,
            Dictionary<string, WorldEntityInfo> infos, Dictionary<TechType, List<string>> models)
        {
            var mappedEggs = wildEggs;
            foreach (ExtraSpawn entry in run.ExtraSpawns) {
                TechType type = infos[entry.ClassId].techType;
                if (type != TechType.CrashEgg && mappedEggs.Contains(type)) entry.Rate *= 3f;
            }
            var sites = new List<BiomeType>(native.dstDistribution.Keys);
            sites.Sort();
            foreach (var pair in eggs) {
                if (pair.Key == TechType.CrashHome || !run.ExtraMappings.ContainsKey(pair.Key)) continue;
                var creatureFamilies = new HashSet<string>();
                foreach (ExtraSpawn entry in run.ExtraSpawns)
                    if (infos[entry.ClassId].techType == pair.Key) creatureFamilies.Add(Family(entry.Biome));
                var families = new List<string>(creatureFamilies); families.Sort(StringComparer.Ordinal);
                foreach (string family in families) {
                    var candidates = sites.FindAll(biome => Family((int)biome) == family && Natural((int)biome) && EggGround(biome) &&
                        native.dstDistribution[biome].prefabs.Exists(prefab => {
                            WorldEntityInfo info;
                            return prefab.probability > 0 && infos.TryGetValue(prefab.classId, out info) &&
                                info.slotType == EntitySlot.Type.Small &&
                                (mappedEggs.Contains(info.techType) || info.techType == TechType.Quartz || outcrops.Contains(info.techType));
                        }));
                    if (candidates.Count == 0) continue;
                    int existing = run.ExtraSpawns.FindAll(entry => Family(entry.Biome) == family &&
                        infos[entry.ClassId].techType == pair.Value).Count;
                    // Two usable sites in starter biomes, one elsewhere. Keep special native slots
                    // such as jellyshroom interiors alongside these additional sites.
                    int desired = family == "safeshallows" || family == "kelp" || family == "grassyplateaus" ? 2 : 1;
                    if (existing >= desired) continue;
                    var random = new SeedRandom(SeedRandom.Add(SeedRandom.Domain(run.Seed, "egg-habitats-v10/" + family), (int)pair.Value));
                    random.Shuffle(candidates);
                    foreach (BiomeType candidate in candidates) {
                        if (run.ExtraSpawns.Exists(entry => entry.Biome == (int)candidate && infos[entry.ClassId].techType == pair.Value)) continue;
                        run.ExtraSpawns.Add(new ExtraSpawn { Biome = (int)candidate, Count = 1, Rate = 0.5f, ClassId = models[pair.Value][0] });
                        if (++existing >= desired) break;
                    }
                }
            }
        }

        private static bool EggGround(BiomeType biome)
        {
            string name = biome.ToString().ToLowerInvariant();
            return !name.Contains("obsolete") && (name.Contains("floor") || name.Contains("sand") ||
                name.Contains("grass") || name.Contains("plants") || name.Contains("ground") || name.Contains("top"));
        }

        private static void AssignFishPairs(RunData run, SeedRandom random)
        {
            TechType[][] pairs = {
                new[] { TechType.Boomerang, TechType.LavaBoomerang },
                new[] { TechType.Peeper, TechType.Oculus },
                new[] { TechType.Eyeye, TechType.LavaEyeye }
            };
            var order = new List<int> { 0, 1, 2 };
            random.Shuffle(order);
            for (int i = 0; i < order.Count; i++) {
                TechType[] source = pairs[order[i]], target = pairs[order[(i + 1) % order.Count]];
                int flip = random.Next(2);
                run.ExtraMappings.Add(source[0], target[flip]);
                run.ExtraMappings.Add(source[1], target[1 - flip]);
            }
        }

        private static bool CrabsquidHabitatAllowed(List<ExtraSpawn> sites)
        {
            return !sites.Exists(site => Family(site.Biome) == "safeshallows" || Family(site.Biome) == "kelp");
        }

        internal static bool CompatibleSize(TechType original, TechType replacement)
        {
            return Group(original) == Group(replacement);
        }

        private static int Compare(ExtraSpawn a, ExtraSpawn b) {
            int c = a.Biome.CompareTo(b.Biome); if (c != 0) return c;
            c = StringComparer.Ordinal.Compare(a.ClassId, b.ClassId); return c != 0 ? c : a.Count.CompareTo(b.Count);
        }
        internal static void Validate(RunData run, LootDistributionData native, Dictionary<string, WorldEntityInfo> infos)
        {
            foreach (TechType type in run.ExtraTypes) {
                bool found = run.ExtraSpawns.Exists(delegate(ExtraSpawn e) { WorldEntityInfo wi; return infos.TryGetValue(e.ClassId, out wi) && wi.techType == type; });
                if (!found) throw new InvalidOperationException("Habitat permutation lost " + type);
            }
            foreach (var pair in eggs) {
                TechType replacement, replacementEgg;
                if (!run.ExtraMappings.TryGetValue(pair.Key, out replacement)) continue;
                if (!eggs.TryGetValue(replacement, out replacementEgg) || run.ExtraMappings[pair.Value] != replacementEgg)
                    throw new InvalidOperationException("Creature/egg permutation mismatch.");
            }
            foreach (var biome in native.dstDistribution) {
                if (!Natural((int)biome.Key)) continue;
                var expected = new Dictionary<TechType, List<string>>();
                foreach (var prefab in biome.Value.prefabs) {
                    WorldEntityInfo info; TechType target;
                    if (prefab.count <= 0 || prefab.probability <= 0 || !infos.TryGetValue(prefab.classId, out info) || !run.ExtraMappings.TryGetValue(info.techType, out target)) continue;
                    List<string> entries; if (!expected.TryGetValue(target, out entries)) { entries = new List<string>(); expected.Add(target, entries); }
                    entries.Add(prefab.count + ":" + prefab.probability.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
                }
                var actual = new Dictionary<TechType, List<string>>();
                foreach (ExtraSpawn spawn in run.ExtraSpawns) if (spawn.Biome == (int)biome.Key) {
                    TechType type = infos[spawn.ClassId].techType; List<string> entries;
                    if (!actual.TryGetValue(type, out entries)) { entries = new List<string>(); actual.Add(type, entries); }
                    entries.Add(spawn.Count + ":" + spawn.Rate.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
                }
                if (expected.Count != actual.Count) throw new InvalidOperationException("Habitat species count changed in " + biome.Key);
                foreach (var pair in expected) {
                    List<string> entries;
                    if (!actual.TryGetValue(pair.Key, out entries)) throw new InvalidOperationException("Unexpected species in " + biome.Key);
                    pair.Value.Sort(StringComparer.Ordinal); entries.Sort(StringComparer.Ordinal);
                    if (string.Join("|", pair.Value.ToArray()) != string.Join("|", entries.ToArray())) throw new InvalidOperationException("Native spawn density changed in " + biome.Key);
                }
            }
        }
        private static readonly Dictionary<TechType, List<string>> looseModels = new Dictionary<TechType, List<string>>();

        internal static void Clear() { looseModels.Clear(); }

        internal static bool UsesNativeSlot(RunData run, TechType type)
        {
            return run.GenerationVersion >= 6 && IsLooseResource(type, run.GenerationVersion);
        }

        internal static string MapAuthored(string original, ulong key)
        {
            RunData run = RunManager.Current; WorldEntityInfo info; TechType type;
            if (run == null || run.GenerationVersion < 5 || !WorldEntityDatabase.TryGetInfo(original, out info) || !run.ExtraMappings.TryGetValue(info.techType, out type) || type == info.techType) return original;
            bool loose = UsesNativeSlot(run, info.techType);
            List<string> candidates;
            if (!loose || !looseModels.TryGetValue(type, out candidates)) {
                candidates = new List<string>();
                if (loose) {
                    // Use the actual models captured for this run, rather than loading unrelated prefab variants.
                    var ids = new HashSet<string>();
                    foreach (ExtraSpawn e in run.ExtraSpawns) {
                        WorldEntityInfo model;
                        if (WorldEntityDatabase.TryGetInfo(e.ClassId, out model) && model.techType == type) ids.Add(e.ClassId);
                    }
                    candidates.AddRange(ids);
                    looseModels.Add(type, candidates);
                }
                else {
                    foreach (var pair in WorldEntityDatabase.main.infos)
                        if (pair.Value.techType == type && pair.Value.slotType == info.slotType) candidates.Add(pair.Key);
                }
                candidates.Sort(StringComparer.Ordinal);
            }
            if (candidates.Count == 0) throw new InvalidOperationException("No compatible authored habitat replacement for " + type);
            return candidates[new SeedRandom(key).Next(candidates.Count)];
        }
        internal static void Apply(LootDistributionData distribution)
        {
            RunData run = RunManager.Current;
            if (run == null || run.GenerationVersion < 4) return;
            if (run.GenerationVersion >= 10 && run.Recipes) {
                // Recipe-only runs can use ordinary wild eggs too. Increase their chance
                // while keeping their original sites and leaving the Crashfish ecosystem alone.
                foreach (var biome in distribution.dstDistribution) {
                    if (!Natural((int)biome.Key)) continue;
                    foreach (var prefab in biome.Value.prefabs) {
                        WorldEntityInfo info;
                        if (WorldEntityDatabase.TryGetInfo(prefab.classId, out info) &&
                            info.techType != TechType.CrashEgg && wildEggs.Contains(info.techType) &&
                            !run.ExtraMappings.ContainsKey(info.techType)) prefab.probability *= 3f;
                    }
                }
            }
            if (run.ExtraTypes.Count == 0) return;
            foreach (var biome in distribution.dstDistribution) {
                if (!Natural((int)biome.Key)) continue;
                biome.Value.prefabs.RemoveAll(delegate(LootDistributionData.PrefabData p) { WorldEntityInfo info; return WorldEntityDatabase.TryGetInfo(p.classId, out info) && run.ExtraTypes.Contains(info.techType) && !UsesNativeSlot(run, info.techType); });
            }
            foreach (ExtraSpawn entry in run.ExtraSpawns) {
                WorldEntityInfo info;
                if (!WorldEntityDatabase.TryGetInfo(entry.ClassId, out info) || !run.ExtraTypes.Contains(info.techType) || !IsEligible(info.techType, run.Options, run.GenerationVersion))
                    throw new InvalidOperationException("Saved extra spawn prefab is incompatible: " + entry.ClassId);
                if (UsesNativeSlot(run, info.techType)) continue;
                LootDistributionData.DstData data;
                if (!distribution.dstDistribution.TryGetValue((BiomeType)entry.Biome, out data)) throw new InvalidOperationException("Saved extra spawn biome is missing.");
                data.prefabs.Add(new LootDistributionData.PrefabData { classId = entry.ClassId, count = entry.Count, probability = entry.Rate });
            }
            foreach (var data in distribution.dstDistribution.Values) data.prefabs.Sort(delegate(LootDistributionData.PrefabData a, LootDistributionData.PrefabData b) { return StringComparer.Ordinal.Compare(a.classId, b.classId); });
        }
    }
}
