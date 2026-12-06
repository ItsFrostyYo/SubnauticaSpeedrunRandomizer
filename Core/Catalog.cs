using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;

namespace ItsFrosti.SpeedrunRandomizer
{
    internal sealed class ItemInfo
    {
        internal TechType Type;
        internal string Category;
        internal int Depth, Value;
        internal string Prerequisites;
    }

    internal static class Catalog
    {
        internal static readonly List<ItemInfo> Items = new List<ItemInfo>();
        internal static readonly List<TechType> DataboxTypes = new List<TechType>();
        internal static readonly List<FragmentBiome> Biomes = new List<FragmentBiome>();
        internal static void Load()
        {
            Items.Clear(); DataboxTypes.Clear();
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ItsFrosti.SpeedrunRandomizer.Data.recipeInformation.csv"))
            using (var reader = new StreamReader(stream))
            {
                reader.ReadLine();
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string[] fields = line.Split(',');
                    if (fields.Length < 8) continue;
                    TechType type;
                    string name = fields[0] == "WaterFiltrationSuit" ? "Stillsuit" : fields[0];
                    try { type = RunData.ParseTech(name); }
                    catch (ArgumentException) { continue; }
                    catch (FormatException) { continue; }
                    int depth, value;
                    int.TryParse(fields[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out depth);
                    int.TryParse(fields[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
                    Items.Add(new ItemInfo { Type = type, Category = fields[1], Depth = depth, Value = Math.Max(1, value), Prerequisites = fields[3] });
                    // Hull modules 2/3 unlock through the tier-1 blueprint, not independent databoxes.
                    if (Array.IndexOf(fields[6].Split(';'), "Databox") >= 0 && type != TechType.CyclopsHullModule2 && type != TechType.CyclopsHullModule3)
                        DataboxTypes.Add(type);
                }
            }
            Items.Sort(delegate(ItemInfo a, ItemInfo b) { return ((int)a.Type).CompareTo((int)b.Type); });
            DataboxTypes.Sort();
            Biomes.Clear();
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ItsFrosti.SpeedrunRandomizer.Data.biomeSlots.csv"))
            using (var reader = new StreamReader(stream))
            {
                reader.ReadLine(); string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string[] fields = line.Split(','); float rate;
                    if (fields.Length < 5 || !float.TryParse(fields[4], NumberStyles.Float, CultureInfo.InvariantCulture, out rate) || rate <= 0) continue;
                    BiomeType biome;
                    try { biome = (BiomeType)Enum.Parse(typeof(BiomeType), fields[0], true); }
                    catch (ArgumentException) { continue; }
                    if (!Enum.IsDefined(typeof(BiomeType), biome)) continue;
                    string name = fields[0].ToLowerInvariant();
                    if (name.Contains("barrier") || name.Contains("ship") || name.Contains("void")) continue;
                    int depth = name.StartsWith("safeshallows") ? 0 : name.StartsWith("kelp") ? 50 :
                        name.StartsWith("grassyplateaus") || name.StartsWith("sparsereef") ? 100 :
                        name.StartsWith("mushroomforest") || name.StartsWith("crashzone") ? 150 :
                        name.StartsWith("mountains") || name.StartsWith("dunes") || name.StartsWith("cragfield") || name.StartsWith("seatreader") || name.StartsWith("underwaterislands") ? 200 :
                        name.StartsWith("bloodkelp") || name.StartsWith("koosh") ? 250 : 300;
                    Biomes.Add(new FragmentBiome { Type = (int)biome, Depth = depth, Rate = rate });
                }
            }
            Biomes.Sort(delegate(FragmentBiome a, FragmentBiome b) { return a.Type.CompareTo(b.Type); });
        }
    }

    internal sealed class FragmentBiome
    {
        internal int Type, Depth;
        internal float Rate;
    }
}
