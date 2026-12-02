using System.Collections.Generic;
using UnityEngine;

namespace NatureCalls.Facility
{
    public sealed class FixtureSwitch : InteractableComponent,ISharedFacilityState,IInteractableProvider
    {
        public GameObject Effect;
        public Renderer[] EmissiveParts=System.Array.Empty<Renderer>();
        public Collider Shape;
        public Sink Sink;
        public RepairPoint Repair;
        public string Label="灯";
        public bool InitiallyOn;
        public bool IsOn{get;private set;}
        public int SharedEntryCount=>1;
        public IEnumerable<IInteractable> Interactables{get{yield return this;}}
        private void Awake()=>IsOn=InitiallyOn;
        public override bool CanInteract(InteractionContext c)=>!c.Busy && c.Player!=null && (Sink==null || !Sink.IsBroken) &&
            (Repair==null || Repair.State==RepairState.Normal) && Vector3.Distance(c.Player.ViewOrigin,Shape.ClosestPoint(c.Player.ViewOrigin))<=Distance;
        public override string Prompt(InteractionContext c)=>"E  "+(IsOn?"关闭":"打开")+Label;
        public override bool Perform(InteractionContext c)
        {
            if(!CanInteract(c))return false;
            if(c.Online)return c.Requests!=null && c.Requests.RequestInteract(this);
            IsOn=!IsOn;Refresh();Map.PalaceRound.Current?.RecordUse(this);return true;
        }
        private void LateUpdate()=>Refresh();
        private void Refresh()
        {
            bool on=IsOn && (Sink==null || !Sink.IsBroken) && (Repair==null || Repair.State==RepairState.Normal);
            if(Effect!=null)Effect.SetActive(on);
            foreach(var part in EmissiveParts)if(part!=null)part.enabled=on;
        }
        public SharedFacilityValue ReadShared(int index)=>new((ushort)(IsOn?1:0));
        public void ApplyShared(int index,SharedFacilityValue v){IsOn=v.State!=0;Refresh();}
        public void ReleaseOwner(ulong id){}
    }
}
