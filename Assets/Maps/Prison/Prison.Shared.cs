using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    public sealed partial class Prison
    {
        // Fixed entries for the scene, then one per spawn. Positions are signed centimetres.
        public int SharedEntryCount => 5 + cells.Length;
        public SharedFacilityValue ReadShared(int index)
        {
            switch (index)
            {
                case 0: return new((ushort)State.Result,(ulong)State.Alert);
                case 1: return new((ushort)State.Next,(ulong)(State.Elapsed*100));
                case 2: return new((ushort)Main.Progress.Hits);
                case 3: return new((ushort)State.Dirt,(ulong)(driver+1));
                case 4: return new((ushort)(short)Mathf.RoundToInt(cart.position.x*100),(ushort)(short)Mathf.RoundToInt(cart.position.z*100));
            }
            var c = cells[index-5];
            ulong flags = (c.Exposed ? 1UL : 0) | (c.Spoon ? 2UL : 0) | (c.Escaped ? 4UL : 0);
            return new((ushort)c.Wall.Progress.Hits, flags | ((ulong)c.Pocket.Count << 3));
        }
        public void ApplyShared(int index, SharedFacilityValue value)
        {
            if (authority) return;
            switch (index)
            {
                case 0:
                    State.Result = (Escape)value.State;
                    State.Alert = (int)value.Owner;
                    MatchContext.Phase = Ended ? MatchPhase.Ended : MatchPhase.Playing;
                    return;
                case 1: State.Next = value.State; MatchContext.Elapsed = State.Elapsed = value.Owner*.01f; return;
                case 2: Main.Progress.Hits = value.State; Main.Refresh(); return;
                case 3: State.Dirt = value.State; driver = (int)value.Owner-1; return;
                case 4: cart.position = new Vector3((short)value.State*.01f,0,(short)value.Owner*.01f); return;
            }
            var c = cells[index-5];
            c.Wall.Progress.Hits = value.State;
            c.Wall.Refresh();
            c.Exposed = (value.Owner & 1) != 0;
            c.Poster.gameObject.SetActive(!c.Exposed);
            c.Spoon = (value.Owner & 2) != 0;
            c.Pocket.Count = (int)(value.Owner >> 3);
            if (!c.Escaped && (value.Owner & 4) != 0)
            {
                c.Escaped = true;
                if (c.Player) Retire(c.Player);
            }
        }
    }
}
