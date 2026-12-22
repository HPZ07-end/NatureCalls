using NatureCalls.Core;
using UnityEngine;

namespace NatureCalls.Facility
{
    /// <summary>Supplies clean water to fixtures. Toilets own their blockage state.</summary>
    public sealed class PlumbingSystem : MonoBehaviour, ISharedStateAuthority
    {
        private PipeNode[] pipes;
        private bool authority=true;
        private float clock;
        public float SuppliedLitres { get; private set; }
        public void SetAuthority(bool value)=>authority=value;
        private void Awake()=>authority=Map.Match.Mode!=Map.MatchMode.Networked;
        private void Start(){pipes=Collect();}
        private void Update()
        {
            if(!authority || !Map.MapRules.Current.Network || Map.MapRules.Current.Palace && Map.PalaceRound.Current?.Phase!=Map.PalaceRoundPhase.Playing)return;
            clock+=Time.deltaTime;
            while(clock>=.05f){clock-=.05f;Step(.05f);}
        }

        public void Step(float dt)
        {
            if(!authority || !float.IsFinite(dt) || dt<=0)return;
            if(pipes==null){pipes=Collect();}
            if(dt>.051f){for(float left=dt;left>.00001f;left-=.05f)Step(Mathf.Min(.05f,left));return;}
            foreach (var node in pipes)
            {
                if (!node || node.Level < 2) continue;
                float amount = node.Demand * node.Efficiency * dt;
                if (!node.InletFault && node.Toilet == null)
                    amount = Mathf.Min(amount, Mathf.Max(0, node.Capacity - node.Water.Volume));
                if (amount <= 0) continue;
                node.ReceiveSupply(amount);
                SuppliedLitres += amount;
            }
        }

        private PipeNode[] Collect() => GetComponentsInChildren<PipeNode>(true);
    }
}
