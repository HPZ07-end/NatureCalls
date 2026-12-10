using NatureCalls.Core;
using NatureCalls.Player;
using UnityEngine;
namespace NatureCalls.Facility
{
    public sealed partial class Toilet
    {
        public readonly PalaceFlushState Water = new();
        public bool LidOpen { get; private set; }
        public int StrongFlushSerial { get; private set; }
        private bool waterAuthority = true;
        private int plungerStrokes;
        private float lastStroke = -999;
        public void SetAuthority(bool value) => waterAuthority = value;
        private void Start() { if (Map.PalaceRound.Current != null) gameObject.AddComponent<PalaceWaterView>(); }
        private void Update()
        {
            TickSeat();
            if (waterAuthority && Map.PalaceRound.Current is { Ended: false } && !IsBroken && (pipe == null || pipe.HasSupply)) Water.Refill(Time.deltaTime);
        }
        public bool PalaceFlush(float held)
        {
            if (!waterAuthority || Map.PalaceRound.Current == null || Map.PalaceRound.Current.Ended || IsBroken || !Water.Flush(held, out float spill)) return false;
            if (PalaceFlushState.Tier(held) == 2) StrongFlushSerial = (StrongFlushSerial + 1) & 65535;
            FlushCount = (FlushCount + 1) & 15; PlayFlush();
            if (Water.Pollution <= .001f) { BowlStools = 0; BowlUrine = false; BowlPaper = 0; }
            RefreshBowl();
            if (spill > 0)
            {
                var at=transform.position+transform.forward*.65f;
                Mess existing=null;
                foreach(var mess in Object.FindObjectsByType<Mess>(FindObjectsSortMode.None)) if(mess.Kind==MessKind.Backflow && Vector3.Distance(mess.transform.position,at)<.65f){existing=mess;break;}
                if(existing!=null)existing.Rinse(false);else MessSinkRegistry.Current?.AddMess(MessKind.Backflow,at,-1);
            }
            Map.PalaceRound.Current.RecordUse(this);
            return true;
        }
        public bool Plunge(Movement player)
        {
            if (!waterAuthority || Map.PalaceRound.Current?.Ended != false || !Water.Blocked || Item.FindCarriedBy(player) is not Plunger ||
                !Interaction.InReach(player, transform) || Time.time - lastStroke < .65f) return false;
            lastStroke = Time.time;
            if (++plungerStrokes >= 4) { Water.Load = 0; Water.Extra = 0; plungerStrokes = 0; }
            return true;
        }
        public float FillFrom(Bucket bucket, float seconds)
        {
            if (!waterAuthority || !LidOpen || bucket == null) return 0;
            float amount = Mathf.Min(Mathf.Max(0, seconds), bucket.WaterLitres, 6 - Water.Tank);
            bucket.TakeWater(amount); Water.Tank += amount; return amount;
        }
        private SharedFacilityValue WaterShared(int index) => new((ushort)Mathf.RoundToInt(index switch
        { 2 => Water.Tank * 100, 3 => Water.Pollution * 100, 4 => Water.Load * 100, 5 => Water.Extra * 100, 6 => LidOpen ? 1 : 0, 7 => StrongFlushSerial, _ => plungerStrokes }));
        private void ApplyWaterShared(int index, ushort value)
        {
            switch(index) { case 2: Water.Tank=value/100f;break; case 3:Water.Pollution=value/100f;break;case 4:Water.Load=value/100f;break;
            case 5:Water.Extra=value/100f;break;case 6:LidOpen=value!=0;break;case 7:StrongFlushSerial=value;break;case 8:plungerStrokes=value;break; }
        }
        public string WaterPrompt => $"水箱 {Water.Tank:0.0}/6 L · {(Water.Blocked ? "堵塞 · 压拔 " + plungerStrokes + "/4" : "排水正常")} · 碗内残留 {Water.Pollution:0}%";
    }
}
