using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace TidesMod.CompanionContent
{
    internal sealed class BanterSettings
    {
        internal readonly float RandomMin, RandomMax, Idle, CheckMin, CheckMax, Spacing;
        internal BanterSettings(float randomMin, float randomMax, float idle, float checkMin, float checkMax, float spacing)
        { RandomMin = randomMin; RandomMax = randomMax; Idle = idle; CheckMin = checkMin; CheckMax = checkMax; Spacing = spacing; }
    }

    // No clock, RNG, conversation, predicate, history, queue or native object access.
    internal static class BanterPolicy
    {
        internal static BanterSettings Plan(BanterSettings original, float randomMultiplier, float idleMultiplier)
        {
            if (original == null) throw new ArgumentNullException("original");
            RequireFinitePositive(original.RandomMin); RequireFinitePositive(original.RandomMax);
            RequireFinitePositive(original.Idle); RequireFinitePositive(original.CheckMin);
            RequireFinitePositive(original.CheckMax); RequireFinitePositive(original.Spacing);
            if (original.RandomMax < original.RandomMin || original.CheckMax < original.CheckMin)
                throw new InvalidOperationException("Native interval ordering is unsupported.");
            RequireMultiplier(randomMultiplier); RequireMultiplier(idleMultiplier);
            float floor = Math.Max(original.Spacing, 60f);
            float minimum = Math.Max(original.RandomMin * randomMultiplier, floor);
            float maximum = Math.Max(original.RandomMax * randomMultiplier, minimum);
            float idle = Math.Max(original.Idle * idleMultiplier, floor);
            RequireFinitePositive(minimum); RequireFinitePositive(maximum); RequireFinitePositive(idle);
            return new BanterSettings(minimum, maximum, idle, original.CheckMin, original.CheckMax, original.Spacing);
        }
        private static void RequireFinitePositive(float value)
        { if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f) throw new InvalidOperationException("Native banter interval must be finite and positive."); }
        private static void RequireMultiplier(float value)
        { if (float.IsNaN(value) || float.IsInfinity(value) || value < 0.5f || value > 1f) throw new InvalidOperationException("Banter multiplier must be finite in [0.5,1]."); }
    }

    internal sealed class BanterSession
    {
        private sealed class Identity : IEqualityComparer<object>
        {
            public new bool Equals(object x, object y) { return object.ReferenceEquals(x, y); }
            public int GetHashCode(object value) { return RuntimeHelpers.GetHashCode(value); }
        }
        private readonly HashSet<object> owners = new HashSet<object>(new Identity());
        internal int Count { get { return owners.Count; } }
        internal void Release(object owner) { if (owner != null) owners.Remove(owner); }
        internal void Clear() { owners.Clear(); }
        internal bool Apply(object owner, BanterSettings original, float randomMultiplier, float idleMultiplier,
            bool initialized, bool shuttingDown, Action<BanterSettings> write)
        {
            if (!initialized || shuttingDown) return false;
            if (owner == null || write == null) throw new ArgumentNullException("owner/write");
            if (owners.Contains(owner)) return false;
            if (owners.Count >= 64) throw new InvalidOperationException("Unexpected banter-owner growth; restart required.");
            BanterSettings planned = BanterPolicy.Plan(original, randomMultiplier, idleMultiplier);
            try { write(planned); }
            catch { write(original); throw; }
            owners.Add(owner);
            return true;
        }
    }
}
