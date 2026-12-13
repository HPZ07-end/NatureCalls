using System.Collections.Generic;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Plumbing;
using UnityEngine;

namespace NatureCalls.Facility
{
    /// <summary>
    /// Palace 供排水的编排者。运行时按现有 PalacePipe 层级建立 <see cref="PlumbingNetwork"/>，
    /// 由网络负责供水、排水与堵塞，再把结果镜像回 PalacePipe.Water，供尚未迁移的洗手台、浴缸、
    /// 维修点和表现读取；建立失败时退回旧的逐管模拟。
    /// </summary>
    public sealed class PalacePlumbing : MonoBehaviour, ISharedFacilityAuthority
    {
        private PalacePipe[] pipes;
        private bool authority=true;
        private float clock;
        public float SuppliedLitres { get; private set; }
        public float DischargedLitres { get; private set; }
        /// <summary>统一管网数据层；建网失败时为 null。</summary>
        public PlumbingNetwork Network { get; private set; }

        private readonly Dictionary<string, PalacePipe> pipeByNode = new Dictionary<string, PalacePipe>();
        private readonly Dictionary<PalacePipe, float> mirroredLoad = new Dictionary<PalacePipe, float>();
        private readonly Dictionary<PalacePipe, float> mirroredVolume = new Dictionary<PalacePipe, float>();
        private readonly Dictionary<PalacePipe, bool> mirroredDirty = new Dictionary<PalacePipe, bool>();
        private readonly List<PlumbingDemand> demands = new List<PlumbingDemand>(8);

        public void SetAuthority(bool value)=>authority=value;
        private void Awake()=>authority=Map.Match.Mode!=Map.MatchMode.Networked;
        private void Start(){pipes=Collect();Build();}
        private void Update()
        {
            if(!authority || !Map.MapRules.Current.Network || Map.MapRules.Current.Palace && Map.PalaceRound.Current?.Phase!=Map.PalaceRoundPhase.Playing)return;
            clock+=Time.deltaTime;
            while(clock>=.05f){clock-=.05f;Step(.05f);}
        }

        public void Step(float dt)
        {
            if(!authority || !float.IsFinite(dt) || dt<=0)return;
            if(pipes==null)pipes=Collect();
            if(dt>.051f){for(float left=dt;left>.00001f;left-=.05f)Step(Mathf.Min(.05f,left));return;}
            if(Network!=null){StepNetwork(dt);return;}
            StepLegacy(dt);
        }

        // ———————————————— 建网 ————————————————

        private PalacePipe[] Collect()=>GetComponentsInChildren<PalacePipe>(true).OrderBy(p=>p.Level).ToArray();

        private void Build()
        {
            var network=new PlumbingNetwork();
            for(int i=0;i<pipes.Length;i++)
            {
                PalacePipe pipe=pipes[i];
                pipe.Water.Capacity=pipe.Capacity;pipe.Water.Rate=pipe.DrainRate;
                string parentId=pipe.Parent!=null&&pipe.Parent.Segment!=null?pipe.Parent.Segment.Id:string.Empty;
                if(pipe.Level<=1)
                {
                    var segment=new PipeSegment("seg"+i,pipe.Level==0?PipeSegmentKind.Main:PipeSegmentKind.Branch,pipe.Capacity,pipe.DrainRate,pipe.name);
                    if(!network.AddSegment(segment,parentId,out string error)){Fail(error);return;}
                    network.AddLoad(segment,pipe.Water.Load);
                    segment.SetDrainOpen(pipe.DrainOpen);
                    segment.SetSupplyScale(pipe.RegulatorRepair!=null && pipe.RegulatorRepair.State!=RepairState.Normal?PlumbingConstants.RegulatorSupplyScale:1f);
                    pipe.Segment=segment;
                    pipeByNode[segment.Id]=pipe;
                }
                else
                {
                    float capacity=pipe.Toilet!=null
                        ?PlumbingConstants.ToiletTankLitres+PlumbingConstants.ToiletBowlExtraLitres
                        :pipe.Capacity;
                    var fixture=new Fixture("fix"+i,capacity,pipe.name);
                    var local=new LocalPipe("loc"+i,pipe.DrainRate,pipe.name);
                    string error;
                    if(!network.AddLocalPipe(local,parentId,out error)){Fail(error);return;}
                    if(!network.AddFixture(fixture,local.Id,out error)){Fail(error);return;}
                    network.AddLoad(local,pipe.Water.Load);
                    local.SetDrainOpen(pipe.DrainOpen);
                    float seed=pipe.Toilet!=null?pipe.Toilet.Water.Tank+pipe.Toilet.Water.Extra:pipe.Water.Volume;
                    if(seed>0f)fixture.Accept(seed,pipe.Water.Dirty);
                    pipe.Fixture=fixture;pipe.Local=local;
                    pipeByNode[fixture.Id]=pipe;
                }
                pipe.PlumbingSystem=this;
            }
            var problems=network.Validate();
            if(problems.Count>0){Fail(string.Join("; ",problems));return;}
            network.MarkBaseline();
            Network=network;
            mirroredLoad.Clear();mirroredDirty.Clear();mirroredVolume.Clear();
            foreach(var pipe in pipes){mirroredLoad[pipe]=LoadOf(pipe);mirroredDirty[pipe]=pipe.Water.Dirty;mirroredVolume[pipe]=pipe.Water.Volume;}
            Debug.Log($"PALACE_PLUMBING_NETWORK_OK：{network.Segments.Count} 段管、{network.LocalPipes.Count} 根局部管、{network.Fixtures.Count} 个容器");
        }

        private void Fail(string error)
        {
            Network=null;
            if(pipes!=null)foreach(var pipe in pipes){pipe.PlumbingSystem=null;pipe.Segment=null;pipe.Local=null;pipe.Fixture=null;}
            pipeByNode.Clear();
            Debug.LogError("PALACE_PLUMBING_NETWORK_FAIL："+error+"（改回旧逐管模拟）");
        }

        // ———————————————— 网络模式 ————————————————

        private void StepNetwork(float dt)
        {
            AbsorbLegacy();
            demands.Clear();
            foreach(var pipe in pipes)
                if(pipe.Level==2 && pipe.Fixture!=null && pipe.Demand>0f)
                    demands.Add(new PlumbingDemand(pipe.Fixture.Id,pipe.Demand));

            PlumbingTick tick=Network.Distribute(demands,dt);
            SuppliedLitres+=tick.SuppliedLitres;
            DischargedLitres+=tick.DrainedLitres;

            for(int i=0;i<tick.Supplies.Length;i++)
                if(pipeByNode.TryGetValue(tick.Supplies[i].FixtureId,out PalacePipe target) && target.Toilet!=null)
                    target.Toilet.ApplySupplied(tick.Supplies[i].Litres);

            // 管段溢流在对应溢出口留下污物；水量已由账本记过，这里只做表现与计数。
            for(int i=0;i<tick.Spills.Length;i++)
                if(pipeByNode.TryGetValue(tick.Spills[i].NodeId,out PalacePipe spilledPipe))
                    spilledPipe.Spill(tick.Spills[i].Litres,tick.Spills[i].Dirty);

            // 洗手台盆、浴缸这类容器按旧规则持续排水；马桶由冲水显式驱动。
            foreach(var pipe in pipes)
            {
                if(pipe.Level!=2 || pipe.Toilet!=null || pipe.Fixture==null || pipe.RetainWater) continue;
                if(pipe.Fixture.StoredLitres>0f) Network.Drain(pipe.Fixture,dt);
            }
            MirrorBack();
        }

        /// <summary>把尚未迁移的设备（洗手台加 10 堵塞、浴缸加 20、维修清堵等）对 PalacePipe.Water 的改动并入网络。</summary>
        private void AbsorbLegacy()
        {
            foreach(var pipe in pipes)
            {
                // 旧设备仍直接改 PalacePipe.Water 与阀门；每步把改动并入网络，再统一镜像回去。
                if(pipe.Local!=null)pipe.Local.SetDrainOpen(pipe.DrainOpen);
                else if(pipe.Segment!=null)pipe.Segment.SetDrainOpen(pipe.DrainOpen);

                float current=LoadOf(pipe);
                mirroredLoad.TryGetValue(pipe,out float previous);
                float delta=pipe.Water.Load-previous;
                if(pipe.DrainRepair!=null && pipe.DrainRepair.State!=RepairState.Normal) delta=PlumbingConstants.LoadBlocked-current;
                if(Mathf.Abs(delta)>.0001f) AddNodeLoad(pipe,delta);
                if(pipe.Water.Dirty && (!mirroredDirty.TryGetValue(pipe,out bool was) || !was))
                    pipe.Fixture?.MarkDirty(true);

                mirroredVolume.TryGetValue(pipe,out float previousVolume);
                float volumeDelta=pipe.Water.Volume-previousVolume;
                if(Mathf.Abs(volumeDelta)>.0001f) ApplyVolumeDelta(pipe,volumeDelta);

                mirroredLoad[pipe]=LoadOf(pipe);
                mirroredDirty[pipe]=pipe.Water.Dirty;
                mirroredVolume[pipe]=pipe.Water.Volume;
            }
        }

        private void MirrorBack()
        {
            foreach(var pipe in pipes)
            {
                if(pipe.Segment!=null)
                {
                    pipe.Water.Volume=pipe.Segment.StoredLitres;
                    pipe.Water.Load=pipe.Segment.Load;
                    pipe.Water.Dirty=pipe.Segment.IsDirty;
                }
                else if(pipe.Local!=null)
                {
                    pipe.Water.Volume=pipe.Toilet!=null?0f:(pipe.Fixture!=null?pipe.Fixture.StoredLitres:0f);
                    pipe.Water.Load=pipe.Local.Load;
                    pipe.Water.Dirty=pipe.Fixture!=null && pipe.Fixture.IsDirty;
                }
                mirroredLoad[pipe]=LoadOf(pipe);
                mirroredDirty[pipe]=pipe.Water.Dirty;
                mirroredVolume[pipe]=pipe.Water.Volume;
            }
        }

        /// <summary>旧代码绕过网络直接加/减管内存水时，把差值并入网络；减少的部分按溢出记账，保证守恒。</summary>
        private void ApplyVolumeDelta(PalacePipe pipe,float delta)
        {
            if(delta>0f)
            {
                if(pipe.Fixture!=null)pipe.Fixture.Accept(delta,pipe.Water.Dirty);
                else if(pipe.Segment!=null)pipe.Segment.Accept(delta,pipe.Water.Dirty);
            }
            else
            {
                float litres=-delta;
                if(pipe.Fixture!=null)Network.Spill(pipe.Fixture,litres);
                else if(pipe.Segment!=null)Network.Spill(pipe.Segment,litres);
            }
        }

        private static float LoadOf(PalacePipe pipe)
        {
            if(pipe.Local!=null)return pipe.Local.Load;
            if(pipe.Segment!=null)return pipe.Segment.Load;
            return pipe.Water.Load;
        }

        private void AddNodeLoad(PalacePipe pipe,float delta)
        {
            if(pipe.Local!=null)Network.AddLoad(pipe.Local,delta);
            else if(pipe.Segment!=null)Network.AddLoad(pipe.Segment,delta);
            else pipe.Water.Load=Mathf.Clamp(pipe.Water.Load+delta,0f,PlumbingConstants.LoadBlocked);
        }

        // ———————————————— 退路：旧逐管模拟 ————————————————

        private void StepLegacy(float dt)
        {
            var fixtures=pipes.Where(p=>p.Level==2).ToArray();
            float total=fixtures.Sum(p=>p.Demand*p.Efficiency);
            float global=PalacePipeState.SupplyScale(total,4);
            foreach(var p in fixtures)
            {
                float demand=p.Demand*p.Efficiency;
                float zoneDemand=fixtures.Where(q=>q.Parent==p.Parent).Sum(q=>q.Demand*q.Efficiency);
                float scale=Mathf.Min(global,PalacePipeState.SupplyScale(zoneDemand,3));
                float litres=demand*scale*dt; p.ReceiveSupply(litres);SuppliedLitres+=litres;
            }
            // Empty downstream first; upstream cannot transfer into unavailable capacity.
            foreach(var p in pipes)
            {
                p.Water.Capacity=p.Capacity;p.Water.Rate=p.DrainRate;
                if(p.DrainRepair!=null && p.DrainRepair.State!=RepairState.Normal)p.Water.Load=100;
                if(p.Toilet!=null){p.Toilet.Water.Load=p.Water.Load;continue;} // Toilet flush owns the local bowl state.
                if(!p.RetainWater)
                {
                    float drained=p.Water.DrainTo(p.Parent?.Water,dt);
                    if(p.Parent==null)DischargedLitres+=drained;
                }
                bool dirty=p.Water.Dirty || p.Parent!=null && p.Parent.HasDownstreamBlock && p.Parent.Water.Dirty;
                float overflow=p.Water.Overflow();
                if(overflow>0)
                {
                    var outlet=p.Level==2?p:fixtures.Where(f=>IsBelow(f,p)).OrderBy(f=>f.SpillPoint.position.y).FirstOrDefault();
                    (outlet??p).Spill(overflow,dirty);
                }
            }
        }

        private static bool IsBelow(PalacePipe f,PalacePipe parent) {for(var p=f.Parent;p!=null;p=p.Parent)if(p==parent)return true;return false;}
    }
}
