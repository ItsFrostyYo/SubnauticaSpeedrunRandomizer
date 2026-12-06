using System;
using UnityEngine;

namespace ItsFrosti.SpeedrunRandomizer
{
    internal static class SpawnRandomizer
    {
        // Reference randomizer uses (1038,-3,-163), radius 1100: maximum radiation plus a safety buffer.
        internal static bool InBoundsAndOutsideRadiation(float x, float z)
        {
            float dx = x - 1038f, dz = z + 163f;
            return InMapBounds(x, z) && dx * dx + dz * dz > 1100f * 1100f;
        }
        internal static bool InMapBounds(float x, float z) { return Math.Abs(x) < 1900f && Math.Abs(z) < 1900f; }
        // Measured from build 247's LeakingRadiation: kStartRadius=675, kMaxRadius=950,
        // center=(1038,-3.4,-163.1). Add 10m of clearance for the whole pod, not the later expanding field.
        internal const float InitialRadiationRadius = 675f;
        internal static bool OutsideInitialRadiation(float x, float z)
        {
            float dx = x - 1038f, dz = z + 163.1f;
            return InMapBounds(x, z) && dx * dx + dz * dz > (InitialRadiationRadius + 10f) * (InitialRadiationRadius + 10f);
        }
        internal static bool IsOceanBiome(string biome)
        {
            if (string.IsNullOrEmpty(biome)) return false;
            string name = biome.ToLowerInvariant();
            return !name.Contains("void") && !name.Contains("deadzone") && !name.Contains("dead zone") &&
                !name.Contains("unassigned") && !name.Contains("aurora");
        }
        internal static Vector3 Resolve(RunData run)
        {
            if (run.HasSpawn) return new Vector3(run.X, 0f, run.Z);
            var random = new SeedRandom(SeedRandom.Domain(run.Seed, "lifepod-spawn-v1"));
            Vector3 result;
            using (var map = new SpawnMap()) {
                if (run.Options.SpawnMode == SpawnMode.EntireSafeShallows)
                    result = Choose(random, (x, z) => map.IsSafeShallows(x, z) &&
                        (run.GenerationVersion < 13 || map.IsTerrainSafe(x, z, 1800f)), OutsideInitialRadiation);
                else if (run.GenerationVersion >= 14)
                    result = ChooseUniform(random, map, MaxDepth(run.Options.SpawnMode, run.GenerationVersion));
                else if (run.GenerationVersion >= 11) {
                    bool interior;
                    result = map.ChooseBalanced(random, out interior, MaxDepth(run.Options.SpawnMode, run.GenerationVersion), run.GenerationVersion >= 13);
                }
                else
                    result = run.GenerationVersion >= 10 ? ChooseCentral(random, map) : Choose(random, map.IsOcean);
            }
            run.X = result.x; run.Z = result.z; run.HasSpawn = true;
            RunManager.Save();
            Plugin.Context.Logger.Info("Lifepod seed '" + run.Seed + "' -> " + result);
            return result;
        }
        internal static float MaxDepth(SpawnMode mode, int version = RunData.Ruleset)
        {
            switch (mode) {
                case SpawnMode.RandomMoreShallow: return version >= 13 ? 125f : 150f;
                case SpawnMode.RandomLessShallow: return version >= 13 ? 250f : 300f;
                default: return 1800f;
            }
        }

        internal static Vector3 ChooseUniform(SeedRandom random, SpawnMap map, float maxDepth)
        {
            // Sample the same area everywhere. Terrain, radiation and the optional
            // depth cap decide eligibility, without a separate biome or region roll.
            return Choose(random, (x, z) => IsOceanBiome(map.BiomeAt(x, z)) && map.IsTerrainSafe(x, z, maxDepth));
        }

        internal static Vector3 ChooseCentral(SeedRandom random, SpawnMap map)
        {
            return Choose(random, (x, z) => map.IsOcean(x, z) &&
                random.Unit() < CentralWeight(x, z, -map.FloorAt(x, z)), InBoundsAndOutsideRadiation);
        }

        internal static double CentralWeight(float x, float z, float depth)
        {
            const double centerSpread = 565.0;
            double central = 0.02 + 0.98 * Math.Exp(-(x * x + z * z) / (2 * centerSpread * centerSpread));
            double nearFloor = 0.15 + 0.85 / (1.0 + Math.Pow(depth / 270.0, 2));
            return central * nearFloor;
        }

        internal static Vector3 Choose(SeedRandom random, Func<float, float, bool> validOcean)
        {
            return Choose(random, validOcean, InBoundsAndOutsideRadiation);
        }
        internal static Vector3 Choose(SeedRandom random, Func<float, float, bool> validOcean, Func<float, float, bool> allowedZone)
        {
            for (int attempt = 0; attempt < 20000; attempt++)
            {
                float x = (float)(random.Unit() * 3800.0 - 1900.0);
                float z = (float)(random.Unit() * 3800.0 - 1900.0);
                if (allowedZone(x, z) && validOcean(x, z)) return new Vector3(x, 0f, z);
            }
            throw new InvalidOperationException("No safe ocean surface spawn could be validated for this seed.");
        }
    }
}
