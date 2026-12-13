using System;

namespace NatureCalls.Core
{
    /// <summary>Litres retained by one drain segment. Load is independent of retained water.</summary>
    public sealed class PalacePipeState
    {
        public float Volume, Load;
        public bool Dirty;
        public float Capacity, Rate;
        public PalacePipeState(float capacity, float rate) { Capacity = capacity; Rate = rate; }
        public float Conductance => Load >= 100 ? 0 : Load >= 60 ? .4f : 1;
        public float Add(float litres, bool dirty)
        {
            if (!float.IsFinite(litres) || litres <= 0) return 0;
            Volume += litres; Dirty |= dirty;
            return litres;
        }
        public float Take(float litres)
        {
            float taken = Math.Min(Volume, Math.Max(0, litres));
            Volume -= taken;
            if (Volume < .00001f) { Volume = 0; Dirty = false; }
            return taken;
        }
        public float DrainTo(PalacePipeState downstream, float seconds)
        {
            if (!float.IsFinite(seconds) || seconds <= 0) return 0;
            float amount = Math.Min(Volume, Rate * Conductance * seconds);
            if (downstream != null) amount = Math.Min(amount, Math.Max(0, downstream.Capacity - downstream.Volume));
            bool dirty = Dirty;
            Take(amount);
            downstream?.Add(amount, dirty);
            return amount;
        }
        public float Overflow() => Take(Math.Max(0, Volume - Capacity));
        public void Clear() => Load = 0; // Repair never deletes stored water.
        public static float SupplyScale(float demand, float available) => demand <= 0 ? 0 : Math.Clamp(available / demand, 0, 1);
    }
}
