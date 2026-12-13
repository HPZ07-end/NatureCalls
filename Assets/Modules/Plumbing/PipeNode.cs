using System.Collections.Generic;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Player;
using NatureCalls.Plumbing;
using UnityEngine;

namespace NatureCalls.Facility
{
    /// <summary>Palace-only supply isolation and drain segment, shared through Facilities.</summary>
    public sealed class PipeNode : MonoBehaviour, ISharedFacilityState, ISharedFacilityAuthority
    {
        public PipeNode Parent;
        public Transform InteractionSurface;
        public int Level;
        public float Capacity = 8, DrainRate = 6;
        public bool ValveOpen = true;
        public RepairPoint InletRepair, FloatRepair, HandleRepair, DrainRepair, RegulatorRepair;
        public Toilet Toilet;
        public Sink Sink;
        public FixtureSwitch Tap;
        public bool ContinuousSupply;
        public bool Bath;
        public Transform SpillPoint;
        public readonly PipeState Water = new(8, 6);
        /// <summary>运行时由 PlumbingSystem 接线；不参与序列化。</summary>
        [System.NonSerialized] public PlumbingSystem PlumbingSystem;
        [System.NonSerialized] public PipeSegment Segment;
        [System.NonSerialized] public LocalPipe Local;
        [System.NonSerialized] public Fixture Fixture;
        public bool DrainOpen = true;
        public bool CoverOpen;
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
        private void Awake() { Authority=Map.Match.Mode!=Map.MatchMode.Networked; Water.Capacity = Capacity; Water.Rate = DrainRate; }
        public void SetAuthority(bool value) => Authority = value;
        public void ReceiveSupply(float litres)
        {
            if (InletFault) { Spill(litres, false); return; }
            if (Toilet != null) Toilet.Water.Tank = Mathf.Min(6, Toilet.Water.Tank + litres);
            else Water.Add(litres, false);
        }
        public float FillBucket(Bucket bucket, float seconds)
        {
            if (!Authority || bucket == null || !Supplied || InletFault || Tap == null || !Tap.IsOn) return 0;
            bucketUntil = Time.time + .15f;
            float room = 3 - bucket.WaterLitres;
            if (PlumbingSystem != null && PlumbingSystem.Network != null && Fixture != null)
            {
                float want = Mathf.Min(Mathf.Max(0, seconds), Mathf.Min(Fixture.StoredLitres, room));
                if (want <= 0f) return 0f;
                PlumbingMove move = PlumbingSystem.Network.Draw(Fixture, want);
                bucket.AddWater(move.Granted);
                return move.Granted;
            }
            float amount = Mathf.Min(Mathf.Max(0, seconds), Water.Volume, room);
            bucket.AddWater(amount); Water.Take(amount); return amount;
        }
        private float bucketUntil;
        public bool RetainWater => !DrainOpen || Time.time < bucketUntil;
        /// <summary>设备把污染物排进自己的局部管：堵塞值记在局部管，脏标记记在容器；没有网络时退回旧字段。</summary>
        public void AddWaste(float load, bool dirty)
        {
            if (PlumbingSystem != null && PlumbingSystem.Network != null)
            {
                if (Local != null) PlumbingSystem.Network.AddLoad(Local, load);
                else if (Segment != null) PlumbingSystem.Network.AddLoad(Segment, load);
                if (dirty && Fixture != null) Fixture.MarkDirty(true);
                Water.Dirty |= dirty;
                Water.Load = Local != null ? Local.Load : Segment != null ? Segment.Load : Water.Load;
                return;
            }
            Water.Dirty |= dirty;
            Water.Load = Mathf.Min(100, Water.Load + load);
        }
        public void Spill(float amount, bool dirty)
        {
            if (amount <= 0) return;
            Spilled += amount;
            OverflowMess(dirty);
        }
        /// <summary>只负责表现：在溢出口留下污物。水量记账由 PlumbingNetwork 完成。</summary>
        public void OverflowMess(bool dirty)
        {
            if (Time.time < nextMess) return;
            nextMess = Time.time + 1;
            var at = SpillPoint != null ? SpillPoint.position : transform.position;
            var floors=Physics.RaycastAll(at+Vector3.up*.2f,Vector3.down,4,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore).Where(h=>h.normal.y>.95f && (h.collider.name=="Floor" || h.collider.name=="检修地板")).OrderByDescending(h=>h.point.y).ToArray();
            if(floors.Length>0)at=floors[0].point;else at.y=transform.position.y;
            MessSinkRegistry.Current?.AddMess(dirty ? MessKind.Backflow : MessKind.Puddle, at);
        }
        /// <summary>清掉本设备的局部堵塞；不影响支管与主管。</summary>
        public void ClearLocalLoad()
        {
            if (PlumbingSystem != null && PlumbingSystem.Network != null)
            {
                if (Local != null) PlumbingSystem.Network.ClearLoad(Local);
                else if (Segment != null) PlumbingSystem.Network.ClearLoad(Segment);
                Water.Load = Local != null ? Local.Load : Segment != null ? Segment.Load : 0f;
                return;
            }
            Water.Clear();
        }
        /// <summary>带压打开检修盖时释放管内污水，最多 0.5 L，必须从管内存水扣除。</summary>
        public void ReleaseCoverWater()
        {
            if (Water.Load < 100) return;
            bool dirty = Water.Dirty;
            float released = .5f;
            if (PlumbingSystem != null && PlumbingSystem.Network != null)
            {
                if (Fixture != null) released = PlumbingSystem.Network.Spill(Fixture, released).Granted;
                else if (Segment != null) released = PlumbingSystem.Network.Spill(Segment, released).Granted;
            }
            else released = Water.Take(released);
            Spill(released, dirty);
        }
        public string Diagnosis => !Supplied ? "供水阀关闭" : InletFault ? "进水接头漏水" : FloatFault ? "浮球卡住" : Efficiency < .99f ? "供水调节器故障" : "供水正常";        public string DrainDiagnosis => Water.Load >= 100 ? "本段堵塞" : Parent != null && Parent.HasDownstreamBlock ? "下游：" + Parent.name + "堵塞" : Water.Load >= 60 ? "排水缓慢" : "排水正常";
        public bool HasDownstreamBlock => Water.Load >= 100 || Parent != null && Parent.HasDownstreamBlock;
        public SharedFacilityValue ReadShared(int i) => new((ushort)Mathf.Clamp(Mathf.RoundToInt(i switch
        { 0 => (ValveOpen ? 1 : 0) | (DrainOpen ? 2 : 0) | (CoverOpen ? 4 : 0) | (Water.Dirty ? 8 : 0), 1 => Water.Volume * 100, 2 => Water.Load * 100, 3 => Spilled * 100, 4 => Progress * 65535, 5 => (int)WorkingAction, _ => 0 }), 0, 65535), i == 6 ? Repairer : 0);
        public void ApplyShared(int i, SharedFacilityValue v)
        {
            switch (i) { case 0: ValveOpen=(v.State&1)!=0; DrainOpen=(v.State&2)!=0; CoverOpen=(v.State&4)!=0; Water.Dirty=(v.State&8)!=0;break;
                case 1: Water.Volume=v.State/100f;break;case 2:Water.Load=v.State/100f;break;case 3:Spilled=v.State/100f;break;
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
            if (!Authority || Repairer != 0 || new[]{InletRepair,FloatRepair,HandleRepair,DrainRepair,RegulatorRepair}.Any(r=>r!=null && r.State==RepairState.Repairing) || !target.CanWork(c.Player)) return false;
            worker=c.Player;port=target;Repairer=c.ClientId+1;Progress=0;WorkingAction=target.Action;return true;
        }
        public void ReleaseOwner(ulong id) { if (Repairer==id+1) Interrupt(); }
        private void Interrupt() { worker=null;port=null;Repairer=0;Progress=0; }
        private void Update()=>Advance(Time.deltaTime);
        public void Advance(float seconds)
        {
            if (!Authority || Repairer==0) return;
            if(worker==null){Interrupt();return;}
            if (!Map.MapRules.Current.Network || Map.PalaceRound.Current?.Ended == true || !port.CanWork(worker)) { Interrupt();return; }
            Progress=Mathf.Clamp01(Progress+Mathf.Max(0,seconds)/Mathf.Max(.1f,port.Duration));
            if (Progress<1) return;
            port.Complete();Interrupt();
        }
    }
    public enum PipeAction { Valve, DrainStopper, Cover, Clear, Float, Inlet, Regulator, Filter, Handle, Inspect }
}
