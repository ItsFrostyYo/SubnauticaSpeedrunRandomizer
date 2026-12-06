using System;
using System.Collections.Generic;
using UnityEngine;

namespace ItsFrosti.SpeedrunRandomizer
{
    internal static class SlotKeys
    {
        private static readonly Dictionary<IEntitySlot, ulong> keys = new Dictionary<IEntitySlot, ulong>();
        internal static void Clear() { keys.Clear(); }
        internal static ulong Position(ulong hash, Vector3 position)
        {
            hash = SeedRandom.Add(hash, Quantize(position.x));
            hash = SeedRandom.Add(hash, Quantize(position.y));
            return SeedRandom.Add(hash, Quantize(position.z));
        }
        private static int Quantize(float value) { return (int)Math.Round(value * 1000.0, MidpointRounding.AwayFromZero); }
        internal static ulong Get(IEntitySlot slot)
        {
            ulong value;
            if (keys.TryGetValue(slot, out value)) return value;
            EntitySlot live = slot as EntitySlot;
            EntitySlotData data = slot as EntitySlotData;
            return Derive(slot, live != null ? live.transform.position : data != null ? data.localPosition : Vector3.zero);
        }
        private static ulong Derive(IEntitySlot slot, Vector3 position)
        {
            ulong hash = Position(SeedRandom.Domain(RunManager.Current.Seed, "entity-slot-v1"), position);
            hash = SeedRandom.Add(hash, (int)slot.GetBiomeType());
            int allowed = 0;
            for (int i = 0; i < 5; i++) if (slot.IsTypeAllowed((EntitySlot.Type)i)) allowed |= 1 << i;
            hash = SeedRandom.Add(hash, allowed);
            return SeedRandom.Add(hash, Quantize(slot.GetDensity()));
        }
        internal static void Register(EntitySlotsPlaceholder owner)
        {
            if (owner.slotsData == null) return;
            foreach (EntitySlotData slot in owner.slotsData)
                keys[slot] = Derive(slot, owner.transform.TransformPoint(slot.localPosition));
        }
        internal static void Remove(EntitySlotsPlaceholder owner)
        {
            if (owner.slotsData != null) foreach (EntitySlotData slot in owner.slotsData) keys.Remove(slot);
        }
        internal static ulong Component(Component component, string domain)
        {
            ulong hash = Position(SeedRandom.Domain(RunManager.Current.Seed, domain), component.transform.position);
            Quaternion rotation = component.transform.rotation;
            hash = SeedRandom.Add(hash, Quantize(rotation.x)); hash = SeedRandom.Add(hash, Quantize(rotation.y));
            hash = SeedRandom.Add(hash, Quantize(rotation.z)); hash = SeedRandom.Add(hash, Quantize(rotation.w));
            // Runtime identifiers can be generated GUIDs, even for entities with stable positions.
            // The 2018 Set Seed mod therefore keys these scopes by transform, type and object name.
            hash = SeedRandom.Add(hash, component.GetType().FullName);
            return SeedRandom.Add(hash, component.gameObject.name);
        }
    }

    internal sealed class UnityRandomState : IDisposable
    {
        private readonly UnityEngine.Random.State previous;
        private bool disposed;
        internal UnityRandomState(ulong key)
        {
            previous = UnityEngine.Random.state;
            ulong mixed = SeedRandom.Mix(key);
            UnityEngine.Random.InitState(unchecked((int)(mixed ^ (mixed >> 32))));
        }
        public void Dispose()
        {
            if (disposed) return;
            UnityEngine.Random.state = previous;
            disposed = true;
        }
    }
}
