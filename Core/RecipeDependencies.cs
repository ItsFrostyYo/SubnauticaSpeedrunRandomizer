using System;
using System.Collections.Generic;

namespace ItsFrosti.SpeedrunRandomizer
{
    internal sealed class RecipeDependencies
    {
        private readonly Dictionary<TechType, HashSet<TechType>> dependents = new Dictionary<TechType, HashSet<TechType>>();
        internal RecipeDependencies(IEnumerable<ItemInfo> items, bool upgradeChains)
        {
            foreach (ItemInfo item in items)
            {
                if (item.Category == "Seeds") Add(TechType.Knife, item.Type);
                if (item.Category == "EggsHatched") Add(TechType.BaseWaterPark, item.Type);
                if (item.Category.StartsWith("Base", StringComparison.Ordinal)) Add(TechType.Builder, item.Type);
                if (item.Type == TechType.BaseWaterPark) Add(TechType.BaseRoom, item.Type);
                foreach (string prerequisite in (item.Prerequisites ?? "").Split(';'))
                {
                    TechType type;
                    try { type = (TechType)Enum.Parse(typeof(TechType), prerequisite, true); }
                    catch (ArgumentException) { continue; }
                    Add(type, item.Type);
                }
            }
            if (upgradeChains) foreach (var pair in UpgradeChains.Bases) Add(pair.Value, pair.Key);
        }
        internal void Add(TechType ingredient, TechType recipe)
        {
            HashSet<TechType> set;
            if (!dependents.TryGetValue(ingredient, out set)) { set = new HashSet<TechType>(); dependents.Add(ingredient, set); }
            set.Add(recipe);
        }
        internal HashSet<TechType> Requiring(TechType type)
        {
            var found = new HashSet<TechType>(); var pending = new Stack<TechType>(); pending.Push(type);
            while (pending.Count > 0)
            {
                TechType next = pending.Pop();
                if (!found.Add(next)) continue;
                HashSet<TechType> set;
                if (dependents.TryGetValue(next, out set)) foreach (TechType dependent in set) pending.Push(dependent);
            }
            return found;
        }
    }
}
