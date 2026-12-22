using NatureCalls.Core;
using NatureCalls.Player;
using NatureCalls.Plumbing;
using UnityEngine;
namespace NatureCalls.Facility
{
    public sealed partial class Toilet
    {
        public readonly FlushState Water = new();
        public PipeNode Plumbing;
        public bool LidOpen { get; private set; }
        public int StrongFlushSerial { get; private set; }
        private bool waterAuthority = true;
        private int plungerStrokes;
        private static int RequiredStrokes => Map.MapRules.Current.Palace ? Mathf.Max(1, PalaceItemConfig.Current.strokes) : 4;
        private static float StrokeInterval => Map.MapRules.Current.Palace ? Mathf.Max(0, PalaceItemConfig.Current.strokeInterval) : .65f;
        private float lastStroke = -999;

        private PlumbingNetwork Network => Plumbing != null && Plumbing.PlumbingSystem != null ? Plumbing.PlumbingSystem.Network : null;
        private Fixture Container => Plumbing != null ? Plumbing.Fixture : null;
        private LocalPipe Pipe => Plumbing != null ? Plumbing.Local : null;
        private PipeSegment Branch => Network != null && Pipe != null ? Network.SegmentOf(Pipe) : null;
        private PipeSegment Mains => Branch != null ? Network.ParentOf(Branch) : null;

        public void SetAuthority(bool value) => waterAuthority = value;

        private void Start() { if (Map.MapRules.Current.Network) gameObject.AddComponent<WaterView>(); }

        private void Update()
        {
            if(Plumbing!=null)
            {
                if(waterAuthority && Pipe!=null) Water.Load=Pipe.Load;
                if(waterAuthority && !Water.Blocked && Water.Extra>0)
                {
                    if(Network!=null && Container!=null)
                    {
                        PlumbingMove move=Network.DrainVolume(Container,Water.Extra);
                        Water.Extra-=move.Granted;
                    }
                    else if(Plumbing.Parent!=null)
                    {
                        float amount=Mathf.Min(Water.Extra,4*Time.deltaTime,Mathf.Max(0,Plumbing.Parent.Capacity-Plumbing.Parent.Water.Volume));
                        Water.Extra-=amount;Plumbing.Parent.Water.Add(amount,true);
                    }
                }
            }
            TickSeat();
            if (waterAuthority && Map.MapRules.Current.Network && !NatureCalls.Map.Match.Frozen && Plumbing == null && !IsBroken && (pipe == null || pipe.HasSupply)) Water.Refill(Time.deltaTime);
        }

        /// <summary>统一管网补水到账后同步水箱刻度；容器存水由 PlumbingNetwork 记账。</summary>
        public void ApplySupplied(float litres)
        {
            if(litres<=0f) return;
            Water.Tank=Mathf.Min(PlumbingConstants.ToiletTankLitres,Water.Tank+litres);
        }

        public bool Flush(float held)
        {
            if (!waterAuthority || Clogged || !Map.MapRules.Current.Network || NatureCalls.Map.Match.Frozen || IsBroken || Plumbing != null && Plumbing.HandleFault) return false;
            PlumbingNetwork network=Network;
            if(Plumbing!=null && Pipe!=null) Water.Load=Pipe.Load;
            float before=Water.Tank+Water.Extra;
            // Deposits are resolved once by the two stacks. Water still accounts for tank and overflow volume.
            float pollution = Water.Pollution;
            if (bowl.Count > 0) Water.Pollution = 0;
            bool dirty=Water.Pollution>0;
            float initialLoad = Water.Load;
            if (!Water.Flush(held, out float spill)) { Water.Pollution = pollution; return false; }
            Discharge();
            // Only a strong flush adds hydraulic load in Prison.
            if (Map.MapRules.Current.Prison && FlushState.Tier(held) != 2) Water.Load = initialLoad;
            if(Plumbing!=null && network!=null && Pipe!=null && Container!=null)
            {
                // 强冲先降低局部堵塞，再排水：满水强冲要能自己把管子冲开。
                network.AddLoad(Pipe,Water.Load-Pipe.Load);
                if(Water.Load<100)Plumbing.DrainRepair?.CompleteFromPipe();
                float discharged=Mathf.Max(0,before-Water.Tank-Water.Extra-spill);
                PlumbingMove move=network.DrainVolume(Container,discharged);
                float backedUp=discharged-move.Granted;
                if(backedUp>0f)
                {
                    Water.Extra+=backedUp;
                    if(Water.Extra>PlumbingConstants.ToiletBowlExtraLitres)
                    {
                        float overflow=Water.Extra-PlumbingConstants.ToiletBowlExtraLitres;
                        Water.Extra=PlumbingConstants.ToiletBowlExtraLitres;
                        network.Spill(Container,overflow);
                        Plumbing.OverflowMess(true);
                    }
                }
                if(dirty && Branch!=null)
                {
                    float factor=FlushState.Tier(held)==0?.5f:1f;
                    network.AddLoad(Branch,PlumbingConstants.BranchWasteLoad*factor);
                    network.AddLoad(Mains,PlumbingConstants.MainWasteLoad*factor);
                }
                if(spill>0){network.Spill(Container,spill);Plumbing.OverflowMess(true);}
                Water.Load=Pipe.Load;
            }
            else if(Plumbing!=null)
            {
                Plumbing.Water.Load = Water.Load;
                if(Water.Load<100)Plumbing.DrainRepair?.CompleteFromPipe();
                float discharged=Mathf.Max(0,before-Water.Tank-Water.Extra-spill);
                Plumbing.Parent?.Water.Add(discharged,dirty);
                if(dirty && Plumbing.Parent!=null) {Plumbing.Parent.Water.Load=Mathf.Min(100,Plumbing.Parent.Water.Load+(FlushState.Tier(held)==0?5:10));
                    if(Plumbing.Parent.Parent!=null)Plumbing.Parent.Parent.Water.Load=Mathf.Min(100,Plumbing.Parent.Parent.Water.Load+(FlushState.Tier(held)==0?2.5f:5));}
                if(spill>0)Plumbing.Spill(spill,true);
            }
            if (FlushState.Tier(held) == 2) StrongFlushSerial = (StrongFlushSerial + 1) & 65535;
            FlushCount = (FlushCount + 1) & 15; PlayFlush();
            if (Water.Pollution <= .001f) { BowlStools = 0; BowlPaper = 0; bowlColors = 0; }
            RefreshBowl();
            if (spill > 0 && Plumbing == null)
            {
                var at=transform.position+transform.forward*.65f;
                Mess existing=null;
                foreach(var mess in Object.FindObjectsByType<Mess>(FindObjectsSortMode.None)) if(mess.Kind==MessKind.Backflow && Vector3.Distance(mess.transform.position,at)<.65f){existing=mess;break;}
                if(existing!=null)existing.Rinse(false);else MessSinkRegistry.Current?.AddMess(MessKind.Backflow,at,-1);
            }
            Map.PalaceRound.Current?.RecordUse(this);
            return true;
        }

        public bool Plunge(Movement player)
        {
            if (!waterAuthority || !Map.MapRules.Current.Network || NatureCalls.Map.Match.Frozen || !Blocked || Item.FindCarriedBy(player) is not Plunger ||
                !Interaction.InReach(player, transform) || Time.time - lastStroke < StrokeInterval) return false;
            lastStroke = Time.time;
            if (++plungerStrokes >= RequiredStrokes)
            {
                Unclog();
                Water.Load=0;
                if(Plumbing!=null)
                {
                    if(Network!=null && Pipe!=null) Network.ClearLoad(Pipe);
                    else Plumbing.Water.Clear();
                    Plumbing.DrainRepair?.CompleteFromPipe();
                }
                else Water.Extra=0;
                plungerStrokes=0;
            }
            return true;
        }

        public float FillFrom(Bucket bucket, float seconds)
        {
            if (!waterAuthority || !LidOpen || bucket == null) return 0;
            float amount=Mathf.Min(Mathf.Max(0,seconds),bucket.WaterLitres,PlumbingConstants.ToiletTankLitres-Water.Tank);
            if(amount<=0f) return 0f;
            if(Network!=null && Container!=null)
            {
                PlumbingMove move=Network.Return(Container,amount,false);
                amount=move.Granted;
            }
            bucket.TakeWater(amount); Water.Tank += amount; return amount;
        }

        private SharedFacilityValue WaterShared(int index) => new((ushort)Mathf.RoundToInt(index switch
        { 2 => Water.Tank * 100, 3 => Water.Pollution * 100, 4 => Water.Load * 100, 5 => Water.Extra * 100, 6 => LidOpen ? 1 : 0, 7 => StrongFlushSerial, _ => plungerStrokes }));
        private void ApplyWaterShared(int index, ushort value)
        {
            switch(index) { case 2: Water.Tank=value/100f;break; case 3:Water.Pollution=value/100f;break;case 4:Water.Load=value/100f;break;
            case 5:Water.Extra=value/100f;break;case 6:LidOpen=value!=0;break;case 7:StrongFlushSerial=value;break;case 8:plungerStrokes=value;break; }
        }
        public string WaterPrompt => (Plumbing!=null?Plumbing.Diagnosis+" · "+Plumbing.DrainDiagnosis+" · ":"") + $"水箱 {Water.Tank:0.0}/6 L · {(Blocked ? "堵塞 · 压拔 " + plungerStrokes + "/" + RequiredStrokes : "排水正常")} · 碗内残留 {Water.Pollution:0}%";
    }
}
