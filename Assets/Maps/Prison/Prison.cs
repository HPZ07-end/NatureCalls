using NatureCalls.Facility;
using UnityEngine;

namespace NatureCalls.Map
{
    // Direct editor play has no lobby entry. Bind after Playground.Awake and before player Start.
    [DefaultExecutionOrder(10), RequireComponent(typeof(Playground))]
    public sealed class Prison : MonoBehaviour
    {
        public MapRules Rules;

        private void Awake()
        {
            if (MapRules.Current == Rules) return;
            MapRules.Current = Rules;
            FixtureSetup.Install(GetComponent<Playground>());
        }
    }
}
