using NatureCalls.Plumbing;
using System;
using System.Collections.Generic;
using UnityEngine;
using NatureCalls.Core;

namespace NatureCalls.Facility
{
    /// <summary>Shared blocked state for a group of water fixtures.</summary>
    public sealed class Pipe : MonoBehaviour, ISharedState, ISharedStateAuthority
    {
        [SerializeField] private MonoBehaviour[] fixtureComponents;
        [SerializeField] private bool authority = true;
        private readonly List<IWaterFixture> fixtures = new();
        // legacy adapter for serialized fixture lists and the original integer load protocol.
        private readonly PlumbingNetwork network = new();
        private PipeSegment segment;
        public PipeSegment Segment
        {
            get
            {
                if (segment != null) return segment;
                var main = new PipeSegment("main", PipeSegmentKind.Main, 8, 8) { LegacyLoad = true };
                if (!network.AddSegment(main, string.Empty, out var error)) throw new InvalidOperationException(error);
                segment = main;
                return main;
            }
        }
        public int Accumulation
        {
            get => (int)Segment.Load;
            private set => network.AddLoad(Segment, value - Segment.Load);
        }
        public bool IsBlocked => Segment.IsBlocked;
        public event Action<IWaterFixture> BackflowOccurred;
        public int SharedEntryCount => 1;
        public WaterValve SupplyValve;
        public bool HasSupply => SupplyValve == null || SupplyValve.Open;
        public bool CanClear => IsBlocked && (SupplyValve == null || !SupplyValve.Open);
        public IReadOnlyList<IWaterFixture> Fixtures => fixtures;
        public void SetFixtures(IEnumerable<MonoBehaviour> values)
        {
            fixtureComponents = values == null ? Array.Empty<MonoBehaviour>() : new List<MonoBehaviour>(values).ToArray();
            Awake();
        }
        private void Awake()
        {
            fixtures.Clear();
            if (fixtureComponents != null) foreach (var component in fixtureComponents)
                if (component is IWaterFixture fixture && !fixtures.Contains(fixture)) fixtures.Add(fixture);
        }
        private void Update()
        {
            if(Map.MapRules.Current.Network)return;
            if (!authority || !HasSupply || !IsBlocked || fixtures.Count == 0) return;
            // 暂定，待用户确认：每秒 1/45，Unity frame sampling is bounded to one event per second.
            if (UnityEngine.Random.value < Time.deltaTime / PlumbingRules.BackflowDenominator) TriggerBackflow();
        }
        public void AddStool() { Accumulation = PlumbingRules.AddStool(Accumulation); }
        /// <summary>Adds a given load, e.g. StoolRules.PipeLoad for the stool kind.</summary>
        public void AddLoad(int amount) { Accumulation = PlumbingRules.Add(Accumulation, amount); }
        public void AddPaper(int units) { Accumulation = PlumbingRules.AddPaper(Accumulation, units); }
        public void AddPressure(int amount) { Accumulation = PlumbingRules.Add(Accumulation, amount); }
        public void AddSabotagePaper() { Accumulation = PlumbingRules.Add(Accumulation, 40); }
        public void Clear() { Accumulation = PlumbingRules.Clear(); }
        public bool ClearAndReport() { if (!IsBlocked) return false; Clear(); return true; }
        public void SetAuthority(bool value) { authority = value; }
        public void TriggerBackflow(IWaterFixture fixture = null)
        {
            if (!IsBlocked || fixtures.Count == 0) return;
            var chosen = fixture ?? fixtures[UnityEngine.Random.Range(0, fixtures.Count)];
            chosen?.Backflow(); BackflowOccurred?.Invoke(chosen);
        }
        public SharedFacilityValue ReadShared(int index) => new SharedFacilityValue((ushort)Mathf.Clamp(Accumulation, 0, ushort.MaxValue), IsBlocked ? 1UL : 0UL);
        public void ApplyShared(int index, SharedFacilityValue value) => Accumulation = value.State;
        public void ReleaseOwner(ulong clientId) { }
    }
}
