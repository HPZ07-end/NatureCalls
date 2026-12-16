using System;
using System.Collections.Generic;

namespace NatureCalls.Core
{
    /// <summary>Union of one author's remaining deposits. Each sampled tile covers 25 cm².</summary>
    public sealed class Footprint
    {
        private readonly HashSet<(int x, int floor, int z)> tiles = new();
        public int Tiles => tiles.Count;
        public const double TileArea = .0025;

        public void Cover(float x, float height, float z, Portion portion)
        {
            if (!portion.Present) return;
            const int scale = 20;
            double radiusSquared = portion.Area * scale * scale / Math.PI;
            int extent = (int)Math.Ceiling(Math.Sqrt(radiusSquared));
            int cx = (int)Math.Round(x * scale);
            int cz = (int)Math.Round(z * scale);
            int floor = (int)Math.Round(height);
            for (int dx = -extent; dx <= extent; dx++)
            for (int dz = -extent; dz <= extent; dz++)
                if (dx * dx + dz * dz <= radiusSquared) tiles.Add((cx + dx, floor, cz + dz));
        }
    }
}
