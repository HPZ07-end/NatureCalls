using System.Collections.Generic;
using UnityEngine;

namespace NatureCalls.Facility
{
    public sealed class FixtureSwitch : InteractableComponent,ISharedState,IInteractableProvider
    {
        public GameObject Effect;
        public Renderer[] EmissiveParts=System.Array.Empty<Renderer>();
        public Collider Shape;
        public Sink Sink;
        public RepairPoint Repair;
        public string Label="灯";
        public bool InitiallyOn;
        public bool IsCooktop;
        public bool IsOn{get;private set;}
        public int SharedEntryCount=>1;
        public IEnumerable<IInteractable> Interactables{get{yield return this;}}
        private Transform knob;
        private PalaceSpring travel;
        // A lamp with a dead bulb stays dark, but its switch on the wall still turns.
        internal bool Locked=>Repair!=null && Repair.State!=RepairState.Normal && Label!="灯";
        private void Awake()
        {
            IsOn=InitiallyOn;
            knob=transform.Find("Switch enamel");
            travel.Reset(IsOn?1:0);
        }
        public override bool CanInteract(InteractionContext c)=>!c.Busy && c.Player!=null && (Sink==null || !Sink.IsBroken) &&
            !Locked && Vector3.Distance(c.Player.ViewOrigin,Shape.ClosestPoint(c.Player.ViewOrigin))<=Distance;
        public override string Prompt(InteractionContext c)=>"E  "+(IsOn?"关闭":"打开")+Label;
        public override bool Perform(InteractionContext c)
        {
            if(!CanInteract(c))return false;
            if(c.Online)return c.Requests!=null && c.Requests.RequestInteract(this);
            SetOn(!IsOn);Map.PalaceRound.Current?.RecordUse(this);return true;
        }
        internal event System.Action<bool> Changed;
        internal void SetOn(bool value)
        {
            bool changed = IsOn != value;
            IsOn = value;
            Refresh();
            if (changed) Changed?.Invoke(value);
        }
        private void LateUpdate()
        {
            if(knob!=null && Map.MapRules.Current.Palace)
            {
                bool on=IsOn && (Sink==null || !Sink.IsBroken) && (Repair==null || Repair.State==RepairState.Normal);
                travel.Advance(on?1:0,Time.deltaTime,16,11+LastTouch.Force*8);
            }
            Refresh();
        }
        private void Refresh()
        {
            bool on=IsOn && (Sink==null || !Sink.IsBroken) && (Repair==null || Repair.State==RepairState.Normal);
            if(knob!=null && Map.MapRules.Current.Palace)
            {
                // Refresh can also be called by interaction and network snapshots. Integrate once in LateUpdate.
                float pos=travel.Position;
                knob.localRotation=Quaternion.Euler(0,90+(Sink!=null?80*pos:0),LastTouch.Side*travel.Velocity*.32f);
                knob.localPosition=Vector3.left*(.024f*pos);
            }
            else if(knob!=null)
            {
                var target=Quaternion.Euler(0,90+(on && Sink!=null?80:0),0);
                knob.localRotation=Quaternion.RotateTowards(knob.localRotation,target,Time.deltaTime*310);
                knob.localPosition=Vector3.MoveTowards(knob.localPosition,on?Vector3.left*.024f:Vector3.zero,Time.deltaTime*.16f);
            }
            if(Effect!=null)Effect.SetActive(on);
            foreach(var part in EmissiveParts)if(part!=null)part.enabled=on;
        }
        public SharedFacilityValue ReadShared(int index)=>new((ushort)(IsOn?1:0));
        public void ApplyShared(int index,SharedFacilityValue v)=>SetOn(v.State!=0);
        public void ReleaseOwner(ulong id){}
    }
}
