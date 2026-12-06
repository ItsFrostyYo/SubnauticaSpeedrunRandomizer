using System;
using System.IO;
using System.Text;

namespace ItsFrosti.SpeedrunRandomizer
{
    internal static class MushroomSwap
    {
        // Four corresponding acid and deep mushroom models in the September 2018 prefab database.
        private static readonly byte[][] acid = Encode(
            "fc7c1098-13af-417a-8038-0053b65498e5", "61a5e0e6-01d5-4ae2-aea6-1186cd769025",
            "31834aae-35ce-49c1-b5ba-ac4227750679", "99cdec62-302b-4999-ba49-f50c73575a4d");
        private static readonly byte[][] deep = Encode(
            "60fdf752-bc74-4f85-8a9c-72f86031a52f", "29ab9e04-a045-413b-886b-e03fa6b86aee",
            "e4ea0e38-7baa-49ce-b85c-89a22935574f", "a6dac068-6f8d-4e32-b5e7-2e34a9f97d11");

        private static string shippedWorldDirectory;

        internal static void Initialize(string gameDataPath)
        {
            shippedWorldDirectory = Path.GetFullPath(Path.Combine(gameDataPath, "../SNUnmanagedData")) + Path.DirectorySeparatorChar;
        }

        internal static bool IsShippedWorldFile(string path)
        {
            return shippedWorldDirectory != null && Path.GetFullPath(path).StartsWith(shippedWorldDirectory, StringComparison.OrdinalIgnoreCase);
        }

        private static byte[][] Encode(params string[] ids) { return Array.ConvertAll(ids, id => Encoding.ASCII.GetBytes(id)); }

        internal static void Choose(RunData run)
        {
            run.SwapMushrooms = ExtraRandomizer.LooseResourcesEnabled(run.Options) &&
                new SeedRandom(SeedRandom.Domain(run.Seed, "mushroom-habitats-v7")).Next(2) == 0;
        }

        internal static TechType Ingredient(RunData run, TechType original)
        {
            if (!run.SwapMushrooms) return original;
            switch (original) {
                case TechType.AcidMushroom: return TechType.WhiteMushroom;
                case TechType.WhiteMushroom: return TechType.AcidMushroom;
                case TechType.AcidMushroomSpore: return TechType.WhiteMushroomSpore;
                case TechType.WhiteMushroomSpore: return TechType.AcidMushroomSpore;
                default: return original;
            }
        }

        internal static ITechData Recipe(RunData run, ITechData original)
        {
            if (!run.SwapMushrooms || original == null) return original;
            for (int i = 0; i < original.ingredientCount; i++) {
                TechType type = original.GetIngredient(i).techType;
                if (Ingredient(run, type) == type) continue;
                var replacement = new RecipeData(original.craftAmount);
                for (int j = 0; j < original.ingredientCount; j++) {
                    IIngredient item = original.GetIngredient(j);
                    replacement.Ingredients.Add(new IngredientData(Ingredient(run, item.techType), item.amount));
                }
                for (int j = 0; j < original.linkedItemCount; j++) replacement.Linked.Add(original.GetLinkedItem(j));
                return replacement;
            }
            return original;
        }

        internal static RecipeData Recipe(RunData run, RecipeData original) { return (RecipeData)Recipe(run, (ITechData)original); }

        internal static Stream SwapWorldBatch(RunData run, Stream original)
        {
            using (var buffer = new MemoryStream()) {
                byte[] chunk = new byte[16384];
                int count;
                while ((count = original.Read(chunk, 0, chunk.Length)) > 0) buffer.Write(chunk, 0, count);
                byte[] data = buffer.ToArray();
                SwapWorldIds(run, data);
                return new MemoryStream(data, false);
            }
        }

        internal static int SwapWorldIds(RunData run, byte[] data)
        {
            int swaps = 0;
            // Serialized class IDs are length-prefixed strings. All of these GUIDs have the
            // same length, so cell sizes and every other serialized field stay intact.
            for (int i = 1; i <= data.Length - 36; i++) {
                if (data[i - 1] != 36 || data[i + 8] != (byte)'-') continue;
                byte[] replacement = null;
                for (int variant = 0; run.SwapMushrooms && variant < acid.Length; variant++) {
                    replacement = Matches(data, i, acid[variant]) ? deep[variant] :
                        Matches(data, i, deep[variant]) ? acid[variant] : null;
                    if (replacement == null) continue;
                    break;
                }
                if (replacement == null && run.Leviathans.Count != 0) replacement = LeviathanHabitats.Replace(run, data, i);
                if (replacement == null) continue;
                Buffer.BlockCopy(replacement, 0, data, i, replacement.Length);
                i += replacement.Length - 1;
                swaps++;
            }
            return swaps;
        }

        internal static bool Matches(byte[] data, int offset, byte[] id)
        {
            for (int i = 0; i < id.Length; i++) if (data[offset + i] != id[i]) return false;
            return true;
        }
    }
}
