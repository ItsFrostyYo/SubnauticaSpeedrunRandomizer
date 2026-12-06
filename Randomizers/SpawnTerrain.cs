using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ItsFrosti.SpeedrunRandomizer
{
    // Read the same compiled voxel trees the streamer will use. The two-dimensional
    // heightmap alone cannot describe the island's caves, cliffs and overhangs.
    internal sealed class SpawnTerrain : IDisposable
    {
        private readonly string worldRoot;
        private readonly Int3 treeCount, treesPerBatch;
        private readonly int treeSize;
        private readonly Dictionary<Int3, Dictionary<Int3, CompactOctree>> batches =
            new Dictionary<Int3, Dictionary<Int3, CompactOctree>>(Int3.equalityComparer);
        private readonly Queue<Int3> cacheOrder = new Queue<Int3>();

        internal SpawnTerrain(string worldRoot, Int3 treeCount, Int3 treesPerBatch, int treeSize)
        {
            this.worldRoot = worldRoot;
            this.treeCount = treeCount;
            this.treesPerBatch = treesPerBatch;
            this.treeSize = treeSize;
        }

        internal bool HasPodClearance(float x, float z)
        {
            int blockX = Mathf.FloorToInt(x + 2048f), blockZ = Mathf.FloorToInt(z + 2048f);
            // Cover the pod, player spawn, and initial bobbing at the waterline.
            for (int dx = -7; dx <= 7; dx++) for (int dz = -7; dz <= 7; dz++)
                for (int dy = -8; dy <= 8; dy++)
                    if (Occupancy(blockX + dx, 3040 + dy, blockZ + dz) != 0) return false;
            return true;
        }

        internal bool HasFloorWithin(float x, float z, float maxDepth)
        {
            int blockX = Mathf.FloorToInt(x + 2048f), blockZ = Mathf.FloorToInt(z + 2048f);
            // Sample the pod center and four points under its footprint so a single
            // underwater ledge cannot qualify a start hanging over a drop-off.
            return ColumnHasGround(blockX, blockZ, maxDepth) &&
                ColumnHasGround(blockX + 5, blockZ, maxDepth) && ColumnHasGround(blockX - 5, blockZ, maxDepth) &&
                ColumnHasGround(blockX, blockZ + 5, maxDepth) && ColumnHasGround(blockX, blockZ - 5, maxDepth);
        }

        private bool ColumnHasGround(int x, int z, float maxDepth)
        {
            // Keep two metres of clearance from the cap for the meshed voxel surface.
            int bottom = 3040 - (int)maxDepth + 2;
            for (int y = 3031; y >= bottom; y--) {
                int occupancy = Occupancy(x, y, z);
                if (occupancy < 0) return false;
                if (occupancy == 2) return true;
            }
            return false;
        }

        // -1 is unavailable terrain. 1 is a partial voxel and 2 a solid voxel.
        private int Occupancy(int x, int y, int z)
        {
            var block = new Int3(x, y, z);
            Int3 root = block / treeSize;
            if (x < 0 || y < 0 || z < 0 || root.x >= treeCount.x || root.y >= treeCount.y || root.z >= treeCount.z) return -1;
            Int3 batch = root / treesPerBatch;
            Dictionary<Int3, CompactOctree> trees;
            if (!batches.TryGetValue(batch, out trees)) {
                trees = ReadBatch(batch);
                if (cacheOrder.Count == 24) {
                    Int3 oldest = cacheOrder.Dequeue();
                    Release(batches[oldest]);
                    batches.Remove(oldest);
                }
                batches.Add(batch, trees);
                cacheOrder.Enqueue(batch);
            }
            if (trees == null) return -1;
            CompactOctree tree;
            if (!trees.TryGetValue(root, out tree) || tree.numNodes == 0) return 0;
            int node = tree.GetNodeId(block % treeSize, treeSize);
            if (tree.GetType(node) == 0) return 0;
            return tree.GetDensity(node) >= 128 ? 2 : 1;
        }

        private Dictionary<Int3, CompactOctree> ReadBatch(Int3 batch)
        {
            string name = LargeWorldStreamer.GetCompiledOctreesCacheFilename(batch);
            string path = LargeWorldStreamer.GetCompiledOctreesCachePath(worldRoot, name);
            if (!File.Exists(path)) {
                path = Path.Combine(worldRoot, name);
                if (!File.Exists(path)) return null;
            }
            var trees = new Dictionary<Int3, CompactOctree>(Int3.equalityComparer);
            try {
                using (var reader = new BinaryReader(File.OpenRead(path))) {
                    int version = reader.ReadInt32();
                    if (version != 4) throw new FormatException("Unexpected compiled terrain version in " + path);
                    foreach (Int3 local in Int3.Range(treesPerBatch)) {
                        Int3 root = batch * treesPerBatch + local;
                        if (root.x >= treeCount.x || root.y >= treeCount.y || root.z >= treeCount.z) continue;
                        var tree = new CompactOctree();
                        trees.Add(root, tree);
                        tree.Read(reader, version, batch, local);
                    }
                }
                return trees;
            }
            catch {
                Release(trees);
                throw;
            }
        }

        private static void Release(Dictionary<Int3, CompactOctree> trees)
        {
            if (trees == null) return;
            foreach (CompactOctree tree in trees.Values) if (tree.data != null) tree.NotifyUnload();
        }

        public void Dispose()
        {
            foreach (var trees in batches.Values) Release(trees);
            batches.Clear();
            cacheOrder.Clear();
        }
    }
}
