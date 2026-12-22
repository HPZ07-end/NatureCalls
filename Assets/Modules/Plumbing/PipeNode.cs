using System.Linq;
using NatureCalls.Core;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Facility
{
    /// <summary>Supply isolation, shared through Facilities.</summary>
    public sealed class PipeNode : MonoBehaviour, ISharedState, ISharedStateAuthority
    {
        public PipeNode Parent;
        public Transform InteractionSurface;
        public int Level;
        public float Capacity = 8;
        public bool ValveOpen = true;
        public RepairPoint InletRepair, FloatRepair, HandleRepair, RegulatorRepair;
        public Toilet Toilet;
        public Sink Sink;
        public FixtureSwitch Tap;
        public bool ContinuousSupply;
        public bool Bath;
        public Transform SpillPoint;
        public readonly PipeState Water = new(8);
        public float Spilled { get; private set; }
        public bool Authority { get; private set; } = true;
        public bool InletFault => InletRepair != null && InletRepair.State != RepairState.Normal;
        public bool FloatFault => FloatRepair != null && FloatRepair.State != RepairState.Normal;
        public bool HandleFault => HandleRepair != null && HandleRepair.State != RepairState.Normal;
        public bool Supplied => ValveOpen && (Parent == null || Parent.Supplied);
        public float Efficiency => (RegulatorRepair != null && RegulatorRepair.State != RepairState.Normal ? .4f : 1) * (Parent == null ? 1 : Parent.Efficiency);
        public float Demand => !Supplied ? 0 : InletFault ? .2f : Toilet != null ? FloatFault ? 0 : Mathf.Min(.5f, Mathf.Max(0, 6 - Toilet.Water.Tank) / .05f) : ContinuousSupply || Tap != null && Tap.IsOn ? 1 : 0;
        public int SharedEntryCount => 7;
        private float nextMess;
        private void Awake() { Authority=Map.Match.Mode!=Map.MatchMode.Networked; Water.Capacity = Capacity; }
        public void SetAuthority(bool value) => Authority = value;
        public void ReceiveSupply(float litres)
        {
            if (InletFault) { Spill(litres); return; }
            if (Toilet != null) Toilet.Water.Tank = Mathf.Min(6, Toilet.Water.Tank + litres);
            else Water.Add(litres, false);
        }
        public float FillBucket(Bucket bucket, float seconds)
        {
            if (!Authority || bucket == null || !Supplied || InletFault || Tap == null || !Tap.IsOn) return 0;
            float room = 3 - bucket.WaterLitres;
            float amount = Mathf.Min(Mathf.Max(0, seconds), Water.Volume, room);
            bucket.AddWater(amount); Water.Take(amount); return amount;
        }
        private void Spill(float amount)
        {
            if (amount <= 0) return;
            Spilled += amount;
            if (Time.time < nextMess) return;
            nextMess = Time.time + 1;
            var at = SpillPoint != null ? SpillPoint.position : transform.position;
            var floors=Physics.RaycastAll(at+Vector3.up*.2f,Vector3.down,4,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore).Where(h=>h.normal.y>.95f && (h.collider.name=="Floor" || h.collider.name=="检修地板")).OrderByDescending(h=>h.point.y).ToArray();
            if(floors.Length>0)at=floors[0].point;else at.y=transform.position.y;
            MessSinkRegistry.Current?.AddMess(MessKind.Puddle, at);
        }
        public string Diagnosis => !Supplied ? "供水阀关闭" : InletFault ? "进水接头漏水" : FloatFault ? "浮球卡住" : Efficiency < .99f ? "供水调节器故障" : "供水正常";
        public SharedFacilityValue ReadShared(int i) => new((ushort)Mathf.Clamp(Mathf.RoundToInt(i switch
        { 0 => (ValveOpen ? 1 : 0) | (Water.Dirty ? 8 : 0), 1 => Water.Volume * 100, 3 => Spilled * 100, 4 => Progress * 65535, 5 => (int)WorkingAction, _ => 0 }), 0, 65535), i == 6 ? Repairer : 0);
        public void ApplyShared(int i, SharedFacilityValue v)
        {
            switch (i) { case 0: ValveOpen=(v.State&1)!=0; Water.Dirty=(v.State&8)!=0;break;
                case 1: Water.Volume=v.State/100f;break;case 3:Spilled=v.State/100f;break;
                case 4:Progress=v.State/65535f;break;case 5:WorkingAction=(PipeAction)v.State;break;case 6:Repairer=v.Owner;break; }
        }
        public ulong Repairer { get; private set; }
        public float Progress { get; private set; }
        public PipeAction WorkingAction { get; private set; }
        private PipeControl port;
        private Movement worker;
        public Movement Worker=>worker;
        public bool Begin(PipeControl target, InteractionContext c)
        {
            if (!Authority || Repairer != 0 || new[]{InletRepair,FloatRepair,HandleRepair,RegulatorRepair}.Any(r=>r!=null && r.State==RepairState.Repairing) || !target.CanWork(c.Player)) return false;
            worker=c.Player;port=target;Repairer=c.ClientId+1;Progress=0;WorkingAction=target.Action;return true;
        }
        public void ReleaseOwner(ulong id) { if (Repairer==id+1) Interrupt(); }
        private void Interrupt() { worker=null;port=null;Repairer=0;Progress=0; }
        private void Update()=>Advance(Time.deltaTime);
        public void Advance(float seconds)
        {
            if (!Authority || Repairer==0) return;
            if(worker==null){Interrupt();return;}
            if (!Map.MapRules.Current.Network || NatureCalls.Map.Match.Frozen || !port.CanWork(worker)) { Interrupt();return; }
            Progress=Mathf.Clamp01(Progress+Mathf.Max(0,seconds)/Mathf.Max(.1f,port.Duration));
            if (Progress<1) return;
            port.Complete();Interrupt();
        }
    }
    public enum PipeAction { Valve = 0, Float = 4, Inlet = 5, Regulator = 6, Handle = 8, Inspect = 9 }
}
