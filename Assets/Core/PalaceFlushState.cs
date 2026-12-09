using System;
namespace NatureCalls.Core
{
    public sealed class PalaceFlushState
    {
        public float Tank = 6, Pollution, Load, Extra;
        public bool Blocked => Load >= 100;
        public static int Tier(float seconds) => seconds < .4f ? 0 : seconds <= .85f ? 1 : 2;
        public void Refill(float seconds) => Tank = Math.Clamp(Tank + Math.Max(0, seconds) * .5f, 0, 6);
        public bool Flush(float seconds, out float spill)
        {
            spill = 0;
            if (!float.IsFinite(seconds) || seconds < 0) return false;
            int tier = Tier(seconds);
            if (Tank <= .001f || tier == 2 && Tank < 5.999f) return false;
            float wanted = tier == 0 ? 1.5f : tier == 1 ? 3 : 6;
            float used = Math.Min(Tank, wanted), ratio = used / wanted;
            Tank -= used;
            bool blocked = Blocked;
            if (tier == 2)
            {
                Load = Math.Max(0, Load - 60); Pollution = Math.Max(0, Pollution - 150);
                Extra = 0; spill = blocked ? .25f : 0;
            }
            else if (blocked) Extra += used;
            else
            {
                if (Pollution > 0) Load = Math.Min(100, Load + (tier == 0 ? 25 : 50) * ratio);
                if (Blocked) { Pollution *= .5f; Extra += used * .5f; }
                else { Pollution = Math.Max(0, Pollution - (tier == 0 ? 30 : 100) * ratio); Extra = 0; }
            }
            spill += Math.Max(0, Extra - 4); Extra = Math.Min(4, Extra);
            return true;
        }
    }
}
