using System;
using System.Collections.Generic;
using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    public enum PalaceRoundPhase : ushort { Waiting, Playing, Succeeded, Failed }
    public sealed class PalaceRound : MonoBehaviour, ISharedFacilityState, ISharedFacilityAuthority
    {
        public static PalaceRound Current {get;private set;}
        public const float Duration=600;
        // First-pass tuning, exposed independently of the approved duration and failure limits.
        public float SuspicionPerMeter=5;
        public float CollapsePerMess=5;
        public float WearLimit=8;
        public float FrequentUseWindow=12;
        public PalaceRoundPhase Phase {get;private set;}
        public float Elapsed {get;private set;}
        public float Remaining=>Mathf.Max(0,Duration-Elapsed);
        public float Suspicion {get;private set;}
        public float Collapse {get;private set;}
        public float EyeAlpha {get;private set;}
        public int PlannedVisits {get;private set;}
        public int VisitsStarted {get;private set;}
        public ushort FailureReason {get;private set;}
        public bool Ended=>Phase==PalaceRoundPhase.Failed || Phase==PalaceRoundPhase.Succeeded;
        public bool IsAuthority {get;private set;}
        public int SharedEntryCount=>8;
        public string ResultText=>Phase==PalaceRoundPhase.Succeeded ? "十分钟已结束，展馆守护成功。" : FailureReason==1 ? "怀疑值达到 100%。" : "崩坏值达到 100%。";
        private sealed class WearEntry
        {
            public RepairPoint Point;public float FirstAt;public bool FirstFault;public float Wear;public float LastUse=-1000;
        }
        private readonly List<WearEntry> wear=new();
        private readonly Dictionary<Movement,Vector3> positions=new();
        private float[] visits=Array.Empty<float>();
        private float[] visitDurations=Array.Empty<float>();
        public IReadOnlyList<float> ObserverStarts=>visits;
        public IReadOnlyList<float> ObserverDurations=>visitDurations;
        private void Awake(){Current=this;IsAuthority=Match.Mode!=MatchMode.Networked;}
        private void Start(){if(Match.Mode!=MatchMode.Networked)BeginRound();}
        private void OnDestroy(){foreach(var entry in wear)if(entry.Point!=null)entry.Point.Completed-=OnRepaired;if(Current==this)Current=null;}
        public void SetAuthority(bool value)=>IsAuthority=value;
        public void BeginRound(int seed=0)
        {
            if(!IsAuthority || Phase!=PalaceRoundPhase.Waiting)return;
            var random=new System.Random(seed==0?Environment.TickCount:seed);
            var starts=new List<float>();var durations=new List<float>();float next=0;
            while(true)
            {
                next+=25+(float)random.NextDouble()*15;
                if(next>=Duration)break;
                float open=6+(float)random.NextDouble()*4;
                starts.Add(next);durations.Add(open);next+=open;
            }
            visits=starts.ToArray();visitDurations=durations.ToArray();PlannedVisits=visits.Length;
            wear.Clear();positions.Clear();
            foreach(var point in FindObjectsByType<RepairPoint>(FindObjectsSortMode.None))
            {
                point.ApplyShared(0,new SharedFacilityValue((ushort)RepairState.Normal));
                point.ApplyShared(1,new SharedFacilityValue(0));point.ApplyShared(2,new SharedFacilityValue(0));
                wear.Add(new WearEntry{Point=point,FirstAt=20+(float)random.NextDouble()*(Duration-65)});
                point.Completed+=OnRepaired;
            }
            Phase=PalaceRoundPhase.Playing;Elapsed=Suspicion=Collapse=EyeAlpha=0;FailureReason=0;VisitsStarted=0;
            MatchContext.Phase=MatchPhase.Playing;MatchContext.Schedule=Core.UrgeSchedule.None;
            RoleRegistry.Clear();
        }
        private void OnRepaired(RepairPoint point)
        {
            var entry=wear.FirstOrDefault(e=>e.Point==point);if(entry!=null){entry.Wear=0;entry.LastUse=-1000;entry.FirstFault=true;}
        }
        public void RecordUse(Component used)
        {
            if(!IsAuthority || Phase!=PalaceRoundPhase.Playing || used==null)return;
            var target=used is ToiletFlushButton flush ? flush.Toilet.transform : used.transform;
            var explicitPoint=used is FixtureSwitch toggle ? toggle.Repair : null;
            foreach(var entry in wear)
            {
                if(entry.Point==null || !entry.FirstFault || entry.Point.State!=RepairState.Normal)continue;
                if(entry.Point!=explicitPoint && !entry.Point.transform.IsChildOf(target))continue;
                entry.Wear+=Elapsed-entry.LastUse<FrequentUseWindow ? 2 : 1;entry.LastUse=Elapsed;
                if(entry.Wear>=WearLimit){entry.Point.Break();entry.Wear=0;}
            }
        }
        public void RecordMess()
        {
            if(!IsAuthority || Phase!=PalaceRoundPhase.Playing)return;
            Collapse=Mathf.Clamp(Collapse+CollapsePerMess,0,100);CheckFailure();
        }
        public void RecordTravel(float meters)
        {
            if(!IsAuthority || Phase!=PalaceRoundPhase.Playing || EyeAlpha<=0)return;
            Suspicion=Mathf.Clamp(Suspicion+Mathf.Max(0,meters)*SuspicionPerMeter,0,100);CheckFailure();
        }
        private void Update()=>Advance(Time.deltaTime);
        public void Advance(float seconds)
        {
            if(!IsAuthority || Phase!=PalaceRoundPhase.Playing)return;
            float previous=Elapsed;Elapsed=Mathf.Min(Duration,Elapsed+Mathf.Max(0,seconds));EyeAlpha=0;VisitsStarted=0;
            for(int i=0;i<visits.Length;i++)
            {
                float start=visits[i],duration=visitDurations[i];
                if(Elapsed>=start)VisitsStarted++;
                float age=Elapsed-start;
                if(age>=0 && age<duration)EyeAlpha=Mathf.Max(EyeAlpha,Mathf.SmoothStep(0,1,Mathf.Min(age/2,(duration-age)/2)));
            }
            foreach(var player in FindObjectsByType<Movement>(FindObjectsSortMode.None))
            {
                if(positions.TryGetValue(player,out var before))
                {
                    float moved=Vector3.ProjectOnPlane(player.transform.position-before,Vector3.up).magnitude;
                    RecordTravel(Mathf.Min(moved,player.Speed*Mathf.Max(0,Elapsed-previous)*1.5f));
                }
                positions[player]=player.transform.position;
            }
            foreach(var entry in wear)
            {
                if(entry.Point==null || entry.FirstFault || Elapsed<entry.FirstAt)continue;
                entry.FirstFault=true;entry.Point.Break();
            }
            CheckFailure();
            if(Phase==PalaceRoundPhase.Playing && Elapsed>=Duration){Phase=PalaceRoundPhase.Succeeded;EyeAlpha=0;}
            if(Ended)FreezePlayers();
        }
        private void CheckFailure()
        {
            if(Suspicion<100 && Collapse<100)return;
            FailureReason=(ushort)(Suspicion>=100?1:2);Phase=PalaceRoundPhase.Failed;EyeAlpha=0;FreezePlayers();
        }
        private void FreezePlayers()
        {
            foreach(var movement in FindObjectsByType<Movement>(FindObjectsSortMode.None))movement.Immobile=true;
            if(!Core.RuntimeMode.Dedicated){Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
        }
        public SharedFacilityValue ReadShared(int index)=>new((ushort)(index switch
        {
            0=>(int)Phase,1=>Mathf.RoundToInt(Elapsed*10),2=>Mathf.RoundToInt(Suspicion*100),3=>Mathf.RoundToInt(Collapse*100),
            4=>Mathf.RoundToInt(EyeAlpha*10000),5=>FailureReason,6=>PlannedVisits,_=>VisitsStarted
        }));
        public void ApplyShared(int index,SharedFacilityValue value)
        {
            switch(index)
            {
                case 0:Phase=(PalaceRoundPhase)value.State;break;case 1:Elapsed=value.State/10f;break;
                case 2:Suspicion=value.State/100f;break;case 3:Collapse=value.State/100f;break;
                case 4:EyeAlpha=value.State/10000f;break;case 5:FailureReason=value.State;break;
                case 6:PlannedVisits=value.State;break;case 7:VisitsStarted=value.State;break;
            }
            if(Ended)FreezePlayers();
        }
        public void ReleaseOwner(ulong clientId){}
    }
}
