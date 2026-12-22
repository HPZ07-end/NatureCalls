using System;
using System.Collections.Generic;
using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Player;
using NatureCalls.Tasks;
using UnityEngine;

namespace NatureCalls.Map
{
    public enum PalaceRoundPhase : ushort { Waiting, Playing, Succeeded, Failed }
    public sealed class PalaceRound : MonoBehaviour, ISharedState, ISharedStateAuthority
    {
        public static PalaceRound Current { get; private set; }
        public const float Duration = Core.RoundClock.MapSeconds;
        // First-pass tuning, exposed independently of the approved duration and failure limit.
        public float CollapsePerMess = 5;
        public float WearLimit = 8;
        public float FrequentUseWindow = 12;
        public PalaceRoundPhase Phase { get; private set; }
        private double elapsed, lastTick;
        public float Elapsed => (float)elapsed;
        public float Remaining => (float)Math.Max(0, Duration - elapsed);
        public float Collapse { get; private set; }
        public ushort FailureReason { get; private set; }
        public bool Ended => Phase == PalaceRoundPhase.Failed || Phase == PalaceRoundPhase.Succeeded;
        public bool IsAuthority { get; private set; }
        public int SharedEntryCount => 4;

        private sealed class WearEntry
        {
            public RepairPoint Point;
            public float FirstAt;
            public bool FirstFault;
            public float Wear;
            public float LastUse = -1000;
        }

        private readonly List<WearEntry> wear = new();

        private void Awake()
        {
            Current = this;
            IsAuthority = Match.Mode != MatchMode.Networked;
        }

        private void OnDestroy()
        {
            foreach (var entry in wear)
                if (entry.Point != null) entry.Point.Completed -= OnRepaired;
            if (Current == this) Current = null;
        }

        public void SetAuthority(bool value) => IsAuthority = value;

        public void BeginRound(int seed = 0)
        {
            if (!IsAuthority || Phase != PalaceRoundPhase.Waiting) return;
            var random = new System.Random(seed == 0 ? Environment.TickCount : seed);
            wear.Clear();
            foreach (var point in FindObjectsByType<RepairPoint>(FindObjectsSortMode.None))
            {
                point.ApplyShared(0, new SharedFacilityValue((ushort)RepairState.Normal));
                point.ApplyShared(1, new SharedFacilityValue(0));
                point.ApplyShared(2, new SharedFacilityValue(0));
                wear.Add(new WearEntry { Point = point, FirstAt = 20 + (float)random.NextDouble() * (Duration - 65) });
                point.Completed += OnRepaired;
            }
            Phase = PalaceRoundPhase.Playing;
            lastTick = Time.timeAsDouble;
            elapsed = Collapse = 0;
            FailureReason = 0;
            MatchContext.Phase = MatchPhase.Playing;
            MatchContext.Schedule = Core.UrgeSchedule.None;
            RoleRegistry.Clear();
            PalaceTaskManager.Current?.BeginNewRound(seed);
        }

        private void OnRepaired(RepairPoint point)
        {
            var entry = wear.FirstOrDefault(e => e.Point == point);
            if (entry != null) { entry.Wear = 0; entry.LastUse = -1000; entry.FirstFault = true; }
        }

        public void RecordUse(Component used)
        {
            if (!IsAuthority || Phase != PalaceRoundPhase.Playing || used == null) return;
            var target = used is ToiletFlushButton flush ? flush.Toilet.transform : used.transform;
            var explicitPoint = used is FixtureSwitch toggle ? toggle.Repair : null;
            foreach (var entry in wear)
            {
                if (entry.Point == null || !entry.FirstFault || entry.Point.State != RepairState.Normal) continue;
                if (entry.Point != explicitPoint && !entry.Point.transform.IsChildOf(target)) continue;
                entry.Wear += Elapsed - entry.LastUse < FrequentUseWindow ? 2 : 1;
                entry.LastUse = Elapsed;
                if (entry.Wear >= WearLimit) { entry.Point.Break(); entry.Wear = 0; }
            }
        }

        public void RecordMess()
        {
            if (!IsAuthority || Phase != PalaceRoundPhase.Playing) return;
            Collapse = Mathf.Clamp(Collapse + CollapsePerMess, 0, 100);
            CheckFailure();
        }

        internal void Tick()
        {
            // Scaled time excludes pauses, pre-start time and duplicate ticks.
            var now = Time.timeAsDouble;
            AdvanceBy(now - lastTick);
            lastTick = now;
        }

        public void Advance(float seconds) => AdvanceBy(seconds);

        private void AdvanceBy(double seconds)
        {
            if (!IsAuthority || Phase != PalaceRoundPhase.Playing || !(seconds > 0) || double.IsInfinity(seconds)) return;
            elapsed = Math.Min(Duration, elapsed + seconds);
            foreach (var entry in wear)
            {
                if (entry.Point == null || entry.FirstFault || Elapsed < entry.FirstAt) continue;
                entry.FirstFault = true;
                entry.Point.Break();
            }
            CheckFailure();
            if (Phase == PalaceRoundPhase.Playing && elapsed >= Duration) Phase = PalaceRoundPhase.Succeeded;
            if (Ended) FreezePlayers();
        }

        private void CheckFailure()
        {
            if (Collapse < 100) return;
            FailureReason = 1;
            Phase = PalaceRoundPhase.Failed;
            FreezePlayers();
        }

        private void FreezePlayers()
        {
            foreach (var movement in FindObjectsByType<Movement>(FindObjectsSortMode.None)) movement.Immobile = true;
            if (!Core.RuntimeMode.Dedicated) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        }

        public SharedFacilityValue ReadShared(int index) => new((ushort)(index switch
        {
            0 => (int)Phase,
            1 => (int)(elapsed * 10),
            2 => Mathf.RoundToInt(Collapse * 100),
            _ => FailureReason
        }));

        public void ApplyShared(int index, SharedFacilityValue value)
        {
            switch (index)
            {
                case 0:
                    if (Ended) return;
                    var previous = Phase;
                    Phase = (PalaceRoundPhase)value.State;
                    if (Phase == PalaceRoundPhase.Succeeded) elapsed = Duration;
                    // Clients receive the start here, not through the authority's BeginRound.
                    // A full snapshot can repeat an already observed phase.
                    if (!IsAuthority && previous == PalaceRoundPhase.Waiting && Phase == PalaceRoundPhase.Playing)
                        PalaceTaskManager.Current?.BeginNewRound();
                    break;
                case 1:
                    if (Phase != PalaceRoundPhase.Succeeded) elapsed = Math.Min(Duration, value.State / 10d);
                    break;
                case 2: Collapse = value.State / 100f; break;
                case 3: FailureReason = value.State; break;
            }
            if (index == 0 && Ended) FreezePlayers();
        }

        public void ReleaseOwner(ulong clientId) { }
    }
}
