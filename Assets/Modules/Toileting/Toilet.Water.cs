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
        internal static float StrokeInterval => Map.MapRules.Current.Palace ? Mathf.Max(0, PalaceItemConfig.Current.strokeInterval) : .65f;
        private float lastStroke = -999;

        public void SetAuthority(bool value) => waterAuthority = value;

        private void Start() { if (Map.MapRules.Current.Network) gameObject.AddComponent<WaterView>(); }

        private void Update()
        {
            TickSeat();
            if (waterAuthority && Map.MapRules.Current.Network && !NatureCalls.Map.Match.Frozen && Plumbing == null && !IsBroken && (pipe == null || pipe.HasSupply)) Water.Refill(Time.deltaTime);
        }

        public bool Flush(float held)
        {
            if (!waterAuthority || Clogged || !Map.MapRules.Current.Network || NatureCalls.Map.Match.Frozen || IsBroken || Plumbing != null && Plumbing.HandleFault) return false;
            // The prison has no wait between two flushes.
            if (Map.MapRules.Current.Prison) Water.Tank = PlumbingConstants.ToiletTankLitres;
            float pollution = Water.Pollution;
            if (bowl.Count > 0) Water.Pollution = 0;
            float initialLoad = Water.Load;
            if (!Water.Flush(held, out _)) { Water.Pollution = pollution; return false; }
            Discharge();
            // Only the number of deposits blocks a toilet in Prison.
            if (Map.MapRules.Current.Prison) Water.Load = initialLoad;
            if (FlushState.Tier(held) == 2) StrongFlushSerial = (StrongFlushSerial + 1) & 65535;
            FlushCount = (FlushCount + 1) & 15; PlayFlush();
            if (Water.Pollution <= .001f) { BowlStools = 0; BowlPaper = 0; bowlColors = 0; }
            RefreshBowl();
            Map.PalaceRound.Current?.RecordUse(this);
            return true;
        }

        public bool Plunge(Movement player)
        {
            if (!waterAuthority || !Map.MapRules.Current.Network || NatureCalls.Map.Match.Frozen || !Blocked || Item.FindCarriedBy(player) is not Plunger ||
                !Interaction.InReach(player, transform) || Time.time - lastStroke < StrokeInterval) return false;
            lastStroke = Time.time;
            Archive.ArchiveTracker.Report(player, "Plunger");
            if (++plungerStrokes >= RequiredStrokes)
            {
                Unclog();
                Water.Extra=0;
                plungerStrokes=0;
            }
            return true;
        }

        public float FillFrom(Bucket bucket, float seconds)
        {
            if (!waterAuthority || !LidOpen || bucket == null) return 0;
            float amount=Mathf.Min(Mathf.Max(0,seconds),bucket.WaterLitres,PlumbingConstants.ToiletTankLitres-Water.Tank);
            if(amount<=0f) return 0f;
            bucket.TakeWater(amount); Water.Tank += amount; return amount;
        }

        private SharedFacilityValue WaterShared(int index) => new((ushort)Mathf.RoundToInt(index switch
        { 2 => Water.Tank * 100, 3 => Water.Pollution * 100, 4 => Water.Load * 100, 5 => Water.Extra * 100, 6 => LidOpen ? 1 : 0, 7 => StrongFlushSerial, _ => plungerStrokes }));
        private void ApplyWaterShared(int index, ushort value)
        {
            switch(index) { case 2: Water.Tank=value/100f;break; case 3:Water.Pollution=value/100f;break;case 4:Water.Load=value/100f;break;
            case 5:Water.Extra=value/100f;break;case 6:LidOpen=value!=0;break;case 7:StrongFlushSerial=value;break;case 8:plungerStrokes=value;break; }
        }
        public string WaterPrompt => Blocked ? $"堵塞 · 压拔 {plungerStrokes}/{RequiredStrokes}" : $"碗内残留 {Water.Pollution:0}%";
    }
}
