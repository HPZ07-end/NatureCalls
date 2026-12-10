using NatureCalls.Core;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    public sealed class PalaceMaintenancePassage : MonoBehaviour, IMovementEffectSource
    {
        public BoxCollider Area;
        private void OnEnable()=>MovementEffectRegistry.Register(this);
        private void OnDisable()=>MovementEffectRegistry.Unregister(this);
        public bool AppliesTo(Movement p)=>p!=null && p.Profile.ReachHeight<1.8f && Area.bounds.Contains(p.transform.position+Vector3.up*.2f);
        public MovementModifier GetModifier(Movement p)=>new(1,0,true,true);
    }
}
