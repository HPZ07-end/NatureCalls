using System.Collections.Generic;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>One compartment spawn; street address of a lobby avatar in the shared DressingRoom.</summary>
    public sealed class LobbySpawnPoint : MonoBehaviour
    {
        public int Slot;
        private static readonly List<LobbySpawnPoint> All = new();

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() => All.Remove(this);

        public static LobbySpawnPoint ForSlot(int slot)
        {
            foreach (var point in All)
                if (point != null && point.Slot == slot) return point;
            return null;
        }
    }
}
