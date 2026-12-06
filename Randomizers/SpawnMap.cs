using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UWE;

namespace ItsFrosti.SpeedrunRandomizer
{
    // EscapePod.Start runs before LargeWorld finishes loading its biome and height maps in build 247.
    // Read a temporary snapshot of those same baked maps instead of depending on scene-load timing.
    internal sealed class SpawnMap : IDisposable
    {
        private readonly UshortHeightmap heights = new UshortHeightmap();
        private readonly Dictionary<Int3, string> legend = new Dictionary<Int3, string>();
        private readonly Color32[] pixels;
        private readonly int width, height, downsample;
        private readonly string worldRoot;
        private readonly int blocksPerHeightBatch;
        private readonly Dictionary<Int2, ushort[]> heightBatches = new Dictionary<Int2, ushort[]>();
        private List<BiomeArea> spawnAreas;
        private float spawnAreaMaxDepth;
        private readonly SpawnTerrain terrain;

        private sealed class BiomeArea
        {
            internal readonly List<Sample> Sites = new List<Sample>();
            internal int InnerStart;
        }

        private struct Sample
        {
            internal int Index;
            internal ushort Clearance;
        }

        internal SpawnMap()
        {
            // LargeWorld itself can still be absent at EscapePod.Start. These build-247 baked dimensions
            // and origin match the 2018 Set Seed world's coordinate system; validate the index before use.
            string root = Path.Combine(Path.GetDirectoryName(Application.dataPath), "SNUnmanagedData/Build18");
            worldRoot = root;
            Int3 dimensions;
            using (var reader = new StreamReader(Path.Combine(root, "index.txt")))
            {
                reader.ReadLine(); dimensions = Int3.Parse(reader.ReadLine(), ' ');
                Int3 treeCount = Int3.Parse(reader.ReadLine(), ' ');
                int blocksPerTree = int.Parse(reader.ReadLine(), System.Globalization.CultureInfo.InvariantCulture);
                Int3 treesPerBatch = Int3.Parse(reader.ReadLine(), ' ');
                if (treesPerBatch.x != treesPerBatch.z || blocksPerTree <= 0 || treesPerBatch.x <= 0)
                    throw new FormatException("Unexpected terrain batch dimensions.");
                blocksPerHeightBatch = checked(blocksPerTree * treesPerBatch.x);
                terrain = new SpawnTerrain(root, treeCount, treesPerBatch, blocksPerTree);
            }
            if (dimensions.x != 4096 || dimensions.y != 3200 || dimensions.z != 4096)
                throw new FormatException("Unexpected baked world dimensions; September 2018 Build18 is required.");
            heights.LoadWorldMachineU16Threaded(Path.Combine(root, "heightmap.r16"), dimensions);
            var names = CSVUtils.Load<BiomeProperties>(Path.Combine(root, "biomes.csv"));
            var legendTexture = new Texture2D(1, 1);
            var mapTexture = new Texture2D(1, 1);
            try
            {
                if (!legendTexture.LoadImage(File.ReadAllBytes(Path.Combine(root, "legendColors.png")))) throw new FormatException("Cannot read biome legend.");
                Color32[] colors = legendTexture.GetPixels32();
                if (colors.Length != names.Count) throw new FormatException("Biome legend does not match biome names.");
                for (int i = 0; i < names.Count; i++) legend[Int3.FromRGB(colors[names.Count - i - 1])] = names[i].name;
                string path = Path.Combine(root, "biomeMap_1024.png");
                if (!File.Exists(path)) path = Path.Combine(root, "biomeMap.png");
                if (!mapTexture.LoadImage(File.ReadAllBytes(path))) throw new FormatException("Cannot read biome map.");
                width = mapTexture.width; height = mapTexture.height;
                pixels = mapTexture.GetPixels32();
                downsample = dimensions.x / width;
                if (downsample < 1) throw new FormatException("Unexpected biome map dimensions.");
            }
            finally
            {
                UnityEngine.Object.Destroy(legendTexture);
                UnityEngine.Object.Destroy(mapTexture);
            }
        }

        internal bool IsOcean(float x, float z)
        {
            string biome = BiomeAt(x, z);
            if (!SpawnRandomizer.IsOceanBiome(biome)) return false;
            float floor = FloorAt(x, z);
            return !float.IsNaN(floor) && !float.IsInfinity(floor) && floor < -12f && floor > -1800f;
        }
        internal bool IsSafeShallows(float x, float z)
        {
            // Check the pod footprint as well as its center, keeping it off land and outside neighboring biomes.
            for (int sample = 0; sample < 9; sample++)
            {
                float px = x, pz = z;
                if (sample > 0)
                {
                    double angle = (sample - 1) * Math.PI / 4;
                    px += (float)Math.Cos(angle) * 8f; pz += (float)Math.Sin(angle) * 8f;
                }
                if (!string.Equals(BiomeAt(px, pz), "safeShallows", StringComparison.OrdinalIgnoreCase)) return false;
                float floor = FloorAt(px, pz);
                if (float.IsNaN(floor) || float.IsInfinity(floor) || floor >= -6f || floor <= -1800f) return false;
            }
            return true;
        }
        internal string BiomeAt(float x, float z)
        {
            int blockX = Mathf.FloorToInt(x + 2048f), blockZ = Mathf.FloorToInt(z + 2048f);
            int mapX = blockX / downsample, mapZ = blockZ / downsample;
            if (blockX < 0 || blockZ < 0 || mapX < 0 || mapZ < 0 || mapX >= width || mapZ >= height) return null;
            string biome;
            return legend.TryGetValue(Int3.FromRGB(pixels[mapZ * width + mapX]), out biome) ? biome : null;
        }
        internal int EligibleBiomeCount { get { return CountEligibleBiomes(1800f); } }

        internal int CountEligibleBiomes(float maxDepth)
        {
            EnsureSpawnAreas(maxDepth);
            return spawnAreas.Count;
        }

        internal bool IsTerrainSafe(float x, float z, float maxDepth)
        {
            return (maxDepth >= 1800f || terrain.HasFloorWithin(x, z, maxDepth)) && terrain.HasPodClearance(x, z);
        }

        internal Vector3 ChooseBalanced(SeedRandom random, out bool interior, float maxDepth = 1800f, bool validateTerrain = false)
        {
            EnsureSpawnAreas(maxDepth);
            if (spawnAreas.Count == 0) throw new InvalidOperationException("No valid ocean biome for a lifepod start.");
            for (int biomeAttempt = 0; biomeAttempt < 64; biomeAttempt++) {
                BiomeArea area = spawnAreas[random.Next(spawnAreas.Count)];
                interior = area.InnerStart == 0 || random.Next(2) == 1;
                int begin = interior ? area.InnerStart : 0;
                int end = interior ? area.Sites.Count : area.InnerStart;
                for (int attempt = 0; attempt < 24; attempt++) {
                    int index = area.Sites[begin + random.Next(end - begin)].Index;
                    float x = (index % width + 0.5f) * downsample - 2048f;
                    float z = (index / width + 0.5f) * downsample - 2048f;
                    float px = x + ((float)random.Unit() - 0.5f) * downsample;
                    float pz = z + ((float)random.Unit() - 0.5f) * downsample;
                    if (!SpawnRandomizer.InBoundsAndOutsideRadiation(px, pz) ||
                        !HasEligibleDepth(FloorAt(px, pz, maxDepth < 1800f), maxDepth)) {
                        px = x; pz = z;
                    }
                    if (!validateTerrain || IsTerrainSafe(px, pz, maxDepth))
                        return new Vector3(px, 0f, pz);
                }
            }
            throw new InvalidOperationException("No physically clear lifepod spawn passed the requested depth limit.");
        }

        private void EnsureSpawnAreas(float maxDepth)
        {
            if (spawnAreas != null && spawnAreaMaxDepth == maxDepth) return;
            var byBiome = new SortedDictionary<string, BiomeArea>(StringComparer.Ordinal);
            var clearance = new ushort[pixels.Length];
            var colors = new int[pixels.Length];
            for (int i = 0; i < colors.Length; i++) {
                Color32 color = pixels[i];
                colors[i] = color.r | (color.g << 8) | (color.b << 16);
            }
            // Distance to the nearest biome boundary in raster units. Cardinal and
            // diagonal steps approximate water distances, including corners and inlets.
            for (int z = 1; z < height - 1; z++) for (int x = 1; x < width - 1; x++) {
                int i = z * width + x;
                int color = colors[i];
                if (colors[i - 1] != color || colors[i + 1] != color || colors[i - width] != color || colors[i + width] != color)
                    continue;
                clearance[i] = (ushort)Math.Min(
                    Math.Min(clearance[i - 1] + 3, clearance[i - width] + 3),
                    Math.Min(clearance[i - width - 1] + 4, clearance[i - width + 1] + 4));
            }
            for (int z = height - 2; z > 0; z--) for (int x = width - 2; x > 0; x--) {
                int i = z * width + x;
                clearance[i] = (ushort)Math.Min(clearance[i], Math.Min(
                    Math.Min(clearance[i + 1] + 3, clearance[i + width] + 3),
                    Math.Min(clearance[i + width + 1] + 4, clearance[i + width - 1] + 4)));
            }

            // Every valid map pixel is represented, including narrow and outer biomes.
            var names = new Dictionary<int, string>();
            foreach (var entry in legend) {
                Int3 color = entry.Key;
                names[color.x | (color.y << 8) | (color.z << 16)] = entry.Value;
            }
            for (int i = 0; i < pixels.Length; i++) {
                string name;
                if (!names.TryGetValue(colors[i], out name) || !SpawnRandomizer.IsOceanBiome(name)) continue;
                float x = (i % width + 0.5f) * downsample - 2048f, z = (i / width + 0.5f) * downsample - 2048f;
                if (!SpawnRandomizer.InBoundsAndOutsideRadiation(x, z)) continue;
                if (!HasEligibleDepth(FloorAt(x, z, maxDepth < 1800f), maxDepth)) continue;
                BiomeArea area;
                if (!byBiome.TryGetValue(name, out area)) { area = new BiomeArea(); byBiome.Add(name, area); }
                area.Sites.Add(new Sample { Index = i, Clearance = clearance[i] });
            }

            spawnAreas = new List<BiomeArea>(byBiome.Values);
            spawnAreaMaxDepth = maxDepth;
            foreach (BiomeArea area in spawnAreas) {
                area.Sites.Sort((a, b) => {
                    int byClearance = a.Clearance.CompareTo(b.Clearance);
                    return byClearance != 0 ? byClearance : a.Index.CompareTo(b.Index);
                });
                int middle = (area.Sites[area.Sites.Count - 1].Clearance + 1) / 2;
                area.InnerStart = area.Sites.FindIndex(site => site.Clearance >= middle);
            }
        }

        private static bool HasEligibleDepth(float floor, float maxDepth)
        {
            return floor < -12f && floor > -1800f && floor >= -maxDepth;
        }

        internal float FloorAt(float x, float z, bool useBatchHeight = false)
        {
            int blockX = Mathf.FloorToInt(x + 2048f), blockZ = Mathf.FloorToInt(z + 2048f);
            if (useBatchHeight) {
                var batch = new Int2(blockX / blocksPerHeightBatch, blockZ / blocksPerHeightBatch);
                ushort[] applied;
                if (!heightBatches.TryGetValue(batch, out applied)) {
                    applied = ReadHeightBatch(batch);
                    heightBatches.Add(batch, applied);
                }
                // Native Int2.Range advances Z first when it applies the batch.
                if (applied != null) {
                    int index = (blockX % blocksPerHeightBatch) * blocksPerHeightBatch + blockZ % blocksPerHeightBatch;
                    return (applied[index] / 65535f) * 3200f - 3040f;
                }
            }
            return heights.GetHeight(blockX, blockZ) - 3040f;
        }

        private ushort[] ReadHeightBatch(Int2 batch)
        {
            string path = LargeWorldStreamer.GetBatchHeightmapPath(worldRoot, batch);
            if (!File.Exists(path)) return null;
            using (var reader = new BinaryReader(File.OpenRead(path))) {
                int version = reader.ReadInt32(), size = reader.ReadInt32();
                if (version != 0 || size != blocksPerHeightBatch || reader.BaseStream.Length != 8L + size * size * 2L)
                    throw new FormatException("Unexpected native heightmap batch: " + path);
                var data = new ushort[size * size];
                for (int i = 0; i < data.Length; i++) data[i] = reader.ReadUInt16();
                return data;
            }
        }
        public void Dispose() { terrain.Dispose(); }
    }
}
