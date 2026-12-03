using System.Collections.Generic;
using UnityEngine;

namespace NatureCalls.Facility
{
    public sealed class HingedContainer : InteractableComponent,ISharedFacilityState,IInteractableProvider
    {
        public Transform[] Hinges;
        public Collider Shape;
        public bool IsOpen {get;private set;}
        public int SharedEntryCount=>1;
        // The coarse body collider must not intercept clicks on contents after opening.
        public override bool Owns(Transform hit)=>!IsOpen && base.Owns(hit);
        public IEnumerable<IInteractable> Interactables {get{yield return this;}}
        public override bool CanInteract(InteractionContext c)=>c.Player!=null && !c.Busy && Vector3.Distance(c.Player.ViewOrigin,Shape.ClosestPoint(c.Player.ViewOrigin))<=Distance;
        public override string Prompt(InteractionContext c)=>IsOpen ? "E  关柜门" : "E  开柜门";
        public override bool Perform(InteractionContext c)
        {
            if(!CanInteract(c))return false;
            if(c.Online)return c.Requests!=null && c.Requests.RequestInteract(this);
            IsOpen=!IsOpen;Map.PalaceRound.Current?.RecordUse(this);return true;
        }
        private void Update()
        {
            for(int i=0;i<Hinges.Length;i++)Hinges[i].localRotation=Quaternion.RotateTowards(Hinges[i].localRotation,
                Quaternion.Euler(0,IsOpen ? (i==0 ? -105 : 105) : 0,0),260*Time.deltaTime);
        }
        public SharedFacilityValue ReadShared(int index)=>new((ushort)(IsOpen?1:0));
        public void ApplyShared(int index,SharedFacilityValue v)=>IsOpen=v.State!=0;
        public void ReleaseOwner(ulong id){}
    }
}
