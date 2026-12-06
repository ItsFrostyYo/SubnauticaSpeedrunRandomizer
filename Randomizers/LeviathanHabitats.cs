using System;
using System.Collections.Generic;
using System.Text;

namespace ItsFrosti.SpeedrunRandomizer
{
    internal static class LeviathanHabitats
    {
        internal const int AdultGhost = 1;
        internal const int JuvenileGhost = 2;
        internal const int SpeciesCount = 4;
        private static readonly string[] ids = {
            "f78942c3-87e7-4015-865a-5ae4d8bd9dcb", "54701bfc-bb1a-4a84-8f79-ba4f76691bef",
            "5ea36b37-300f-4f01-96fa-003ae47c61e5", "ff43eacd-1a9e-4182-ab7b-aa43c16d1e53"
        };
        private static readonly byte[][] bytes = Array.ConvertAll(ids, Encoding.ASCII.GetBytes);

        internal static void Generate(RunData run)
        {
            if (!run.Options.RandomizeLeviathans) return;
            var random = new SeedRandom(SeedRandom.Domain(run.Seed, "leviathan-habitats-v8"));
            var order = new List<int> { 0, 1, 2, 3 };
            // The Void inherits the adult habitat's assignment. Let it roll adult Ghost,
            // Reaper or Sea Dragon, and keep the juvenile in the normal-world permutation.
            do { random.Shuffle(order); } while (order[AdultGhost] == JuvenileGhost);
            for (int i = 0; i < order.Count; i++) run.Leviathans.Add(i, order[i]);
        }

        internal static string VoidId(RunData run)
        {
            int target;
            return run != null && run.Leviathans.TryGetValue(AdultGhost, out target) && target != AdultGhost ? ids[target] : null;
        }

        internal static string Replace(RunData run, string classId)
        {
            if (run.Leviathans.Count == 0) return classId;
            int source = Array.IndexOf(ids, classId), target;
            return run.Leviathans.TryGetValue(source, out target) ? ids[target] : classId;
        }

        internal static byte[] Replace(RunData run, byte[] data, int offset)
        {
            for (int source = 0; source < bytes.Length; source++)
                if (MushroomSwap.Matches(data, offset, bytes[source])) return bytes[run.Leviathans[source]];
            return null;
        }
    }
}
