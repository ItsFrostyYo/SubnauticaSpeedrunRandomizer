using System;
using System.Globalization;
using System.Text;

namespace ItsFrosti.SpeedrunRandomizer
{
    // Stable integer/text seed semantics and domain separation follow the 2018 Set Seed design.
    // No string.GetHashCode, System.Random implementation dependency or shared Unity RNG state.
    internal sealed class SeedRandom
    {
        private const ulong Offset = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;
        private ulong state;

        internal SeedRandom(ulong seed) { state = seed; }
        internal static ulong Parse(string text)
        {
            long number;
            return long.TryParse((text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number)
                ? unchecked((ulong)number) : Add(Offset, text ?? "");
        }
        internal static ulong Domain(string seed, string domain) { return Add(Add(Offset, Parse(seed)), domain); }
        internal static ulong Add(ulong hash, string value)
        {
            unchecked
            {
                foreach (byte b in Encoding.UTF8.GetBytes(value ?? "")) { hash ^= b; hash *= Prime; }
                return (hash ^ 0xff) * Prime;
            }
        }
        internal static ulong Add(ulong hash, int value)
        {
            unchecked { for (int i = 0; i < 4; i++) { hash ^= (byte)(value >> (8 * i)); hash *= Prime; } }
            return hash;
        }
        internal static ulong Add(ulong hash, ulong value) { return Add(Add(hash, unchecked((int)value)), unchecked((int)(value >> 32))); }
        internal static ulong Mix(ulong value)
        {
            unchecked
            {
                value += 0x9E3779B97F4A7C15UL;
                value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
                value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
                return value ^ (value >> 31);
            }
        }
        internal double Unit() { state = Mix(state); return (state >> 11) * (1.0 / 9007199254740992.0); }
        internal int Next(int count)
        {
            if (count < 1) throw new ArgumentOutOfRangeException("count");
            return (int)(Unit() * count);
        }
        internal void Shuffle<T>(System.Collections.Generic.IList<T> items)
        {
            for (int i = items.Count - 1; i > 0; i--)
            {
                int j = Next(i + 1); T item = items[i]; items[i] = items[j]; items[j] = item;
            }
        }
    }
}
