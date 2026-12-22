using System;
using System.Collections.Generic;
using UnityEngine;

namespace NatureCalls.Facility
{
    /// <summary>Supply valve and fixture references for existing scenes.</summary>
    public sealed class Pipe : MonoBehaviour
    {
        [SerializeField] private MonoBehaviour[] fixtureComponents;
        private readonly List<IWaterFixture> fixtures = new();
        public WaterValve SupplyValve;
        public bool HasSupply => SupplyValve == null || SupplyValve.Open;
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
    }
}
