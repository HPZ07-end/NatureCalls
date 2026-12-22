using System;

namespace NatureCalls.Core
{
    /// <summary>Water kept in a single fixture.</summary>
    public sealed class PipeState
    {
        public float Volume;
        public bool Dirty;
        public float Capacity;
        public PipeState(float capacity) { Capacity = capacity; }
        public float Add(float litres, bool dirty)
        {
            if (!float.IsFinite(litres) || litres <= 0) return 0;
            litres = Math.Min(litres, Math.Max(0, Capacity - Volume));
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
    }
}
