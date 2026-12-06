using System;
using System.Collections.Generic;
using UnityEngine;

namespace ItsFrosti.SpeedrunRandomizer
{
    internal static class DuplicateScanRewards
    {
        internal static void Generate(RunData run, List<ItemInfo> items)
        {
            var random = new SeedRandom(SeedRandom.Domain(run.Seed, "duplicate-reward-table-v2"));
            var materials = items.FindAll(delegate(ItemInfo item) {
                return item.Category == "RawMaterials" && item.Depth <= 50 && item.Type != TechType.CreepvineSeedCluster;
            });
            materials.Sort(delegate(ItemInfo a, ItemInfo b) { return ((int)a.Type).CompareTo((int)b.Type); });
            double total = 0;
            foreach (ItemInfo material in materials)
            {
                double weight = random.Unit() + random.Unit(); total += weight;
                run.DuplicateRewards.Add(new RewardEntry { Type = material.Type, Weight = weight });
            }
            double rare = Math.Max(total * 0.0025, 0.01);
            foreach (TechType type in new[] { TechType.SeamothTorpedoModule, TechType.VehicleStorageModule, TechType.ExosuitJetUpgradeModule, TechType.PrecursorIonCrystal })
                run.DuplicateRewards.Add(new RewardEntry { Type = type, Weight = type == TechType.PrecursorIonCrystal ? rare * 2 : rare });
        }
        internal static IngredientData Choose(RunData run, ulong key)
        {
            var random = new SeedRandom(key); double total = 0;
            foreach (RewardEntry reward in run.DuplicateRewards) total += reward.Weight;
            double roll = random.Unit() * total;
            foreach (RewardEntry reward in run.DuplicateRewards)
            {
                roll -= reward.Weight;
                if (roll <= 0) return new IngredientData(reward.Type, 1 + random.Next(2));
            }
            return new IngredientData(TechType.Titanium, 2);
        }
        // Preserve all four IL arguments and the GameObject return value, including source-level optional arguments.
        internal static GameObject Give(TechType vanillaType, int vanillaCount, bool noMessage, bool spawnIfCantAdd)
        {
            RunData run = RunManager.Current;
            if (run == null || !run.Blueprints || !run.Options.DuplicateScanRewards || run.DuplicateRewards.Count == 0)
                return CraftData.AddToInventory(vanillaType, vanillaCount, noMessage, spawnIfCantAdd);
            ulong key = SeedRandom.Add(SeedRandom.Domain(run.Seed, "duplicate-scan-v2"), (int)PDAScanner.scanTarget.techType);
            if (PDAScanner.scanTarget.transform != null) key = SlotKeys.Position(key, PDAScanner.scanTarget.transform.position);
            IngredientData chosen = Choose(run, key);
            return CraftData.AddToInventory(chosen.techType, chosen.amount, noMessage, spawnIfCantAdd);
        }
    }
}
