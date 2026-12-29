using System.Collections.Generic;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>What the loudspeaker says. The four swaps follow <see cref="SwapReason"/>.</summary>
    public enum Notice : byte
    {
        None, Segment, Check, Absent, Caught, Served, SwapDirt, SwapMerit, SwapRope, SwapNamed,
        TunnelOpen, TunnelFound, Rope, Whistle, Squeeze, Seize, BucketBurst, ToiletBurst, LightsOut
    }

    public sealed partial class Prison
    {
        public readonly struct Announcement
        {
            public readonly Notice Kind;
            public readonly int First, Second, Serial;
            public Announcement(Notice kind, int first, int second, int serial) { Kind = kind; First = first; Second = second; Serial = serial; }
        }

        // A short ring, so that several announcements of one moment all arrive.
        const int Ring = 6, Fixed = 3;
        readonly Announcement[] said = new Announcement[Ring];
        int serial;
        /// <summary>Announced on every peer, oldest first.</summary>
        public event System.Action<Announcement> Announced;

        internal void Say(Notice kind, int first = -1, int second = -1)
        {
            if (!authority) return;
            serial++;
            var value = said[serial % Ring] = new Announcement(kind, first, second, serial);
            Announced?.Invoke(value);
        }

        internal bool Name(int from, int to)
        {
            if (!authority || Day.Name(from, to) is not { } swap) return false;
            Archive.ArchiveTracker.Report(prisoners[from].Player, "!供人 · " + (to + 1));
            Swapped(swap);
            return true;
        }

        void NameAnyone()
        {
            var lifers = Enumerable.Range(0, PrisonDay.Places).Where(i => Day.MayName(Day.Informer, i)).ToArray();
            if (lifers.Length > 0) Name(Day.Informer, lifers[Random.Range(0, lifers.Length)]);
        }

        internal bool Dig(int slot)
        {
            if (!authority || !Day.MayDig(slot)) return false;
            Archive.ArchiveTracker.Report(prisoners[slot].Player, "dig");
            if (Day.Strike(slot)) Say(Notice.TunnelOpen, slot);
            return true;
        }

        // The clock, the tunnel, the bucket, the announcements, then one entry pair per place.
        public int SharedEntryCount => Fixed + Ring + PrisonDay.Places * 2;
        static ulong Tenths(float seconds) => (ulong)Mathf.Clamp(Mathf.CeilToInt(seconds * 10), 0, 65535);

        public SharedFacilityValue ReadShared(int index)
        {
            switch (index)
            {
                case 0: return new((ushort)((Day.Running ? 1 : 0) | (Ended ? 2 : 0)), (ulong)(Day.Elapsed * 5));
                case 1: return new((ushort)Mathf.RoundToInt(Day.Tunnel * 100), (ulong)(Day.Informer + 1) | Tenths(Day.NameBy) << 8);
                case 2: return new((ushort)Pot.Portions.Count);
            }
            index -= Fixed;
            if (index < Ring)
            {
                var value = said[index];
                return new((ushort)value.Kind, (ulong)(value.First + 1) | (ulong)(value.Second + 1) << 8 | (ulong)value.Serial << 16);
            }
            index -= Ring;
            var inmate = Day.Inmates[index / 2];
            if (index % 2 == 1) return new((ushort)Tenths(prisoners[index / 2].BannedUntil > Time.time ? Day.Elapsed + prisoners[index / 2].BannedUntil - Time.time : 0));
            return new((ushort)((inmate.Present ? 1 : 0) | (int)inmate.Rank << 1 | inmate.Cell << 3 | (inmate.Mopped ? 32 : 0) | (inmate.Late ? 64 : 0) | inmate.Served << 7),
                Tenths(inmate.LockedUntil) | Tenths(inmate.GateAt) << 16);
        }

        public void ApplyShared(int index, SharedFacilityValue value)
        {
            if (authority) return;
            switch (index)
            {
                case 0:
                    float time = value.Owner * .2f;
                    Ended = (value.State & 2) != 0;
                    // The clock runs on here between two reports. Only follow a real difference.
                    if (Mathf.Abs(time - Day.Elapsed) < .35f && (value.State & 1) != 0) time = Day.Elapsed;
                    Day.Show(time, (value.State & 1) != 0, Ended);
                    MatchContext.Elapsed = Day.Elapsed;
                    MatchContext.Phase = Ended ? MatchPhase.Ended : MatchPhase.Playing;
                    return;
                case 1: Day.ShowTunnel(value.State * .01f, (int)(value.Owner & 255) - 1, (value.Owner >> 8) * .1f); return;
                case 2: Pot.ShownCount = value.State; return;
            }
            index -= Fixed;
            if (index < Ring)
            {
                var next = new Announcement((Notice)value.State, (int)(value.Owner & 255) - 1, (int)(value.Owner >> 8 & 255) - 1, (int)(value.Owner >> 16));
                if (next.Serial == 0 || next.Serial == said[index].Serial) return;
                bool late = said.All(s => s.Serial == 0) && next.Serial > 1;
                said[index] = next;
                if (!late && next.Serial > serial - Ring) Announced?.Invoke(next);
                serial = Mathf.Max(serial, next.Serial);
                return;
            }
            index -= Ring;
            int slot = index / 2;
            if (index % 2 == 1)
            {
                float left = value.State * .1f - Day.Elapsed;
                prisoners[slot].BannedUntil = left > 0 ? Time.time + left : 0;
                return;
            }
            var inmate = Day.Inmates[slot];
            inmate.Present = (value.State & 1) != 0;
            inmate.Rank = (Rank)(value.State >> 1 & 3);
            inmate.Cell = value.State >> 3 & 3;
            inmate.Mopped = (value.State & 32) != 0;
            inmate.Late = (value.State & 64) != 0;
            inmate.Served = value.State >> 7;
            inmate.LockedUntil = (value.Owner & 65535) * .1f;
            inmate.GateAt = (value.Owner >> 16 & 65535) * .1f;
        }
    }
}
