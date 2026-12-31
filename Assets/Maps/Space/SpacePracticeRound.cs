using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using Hazard = NatureCalls.Network.Facilities.Hazard;
using NatureCalls.Facility;
using NatureCalls.Player;

namespace NatureCalls.Map
{
    internal enum SpaceOutcome : byte { Playing, Survived, OutOfAir, CrewDown }

    internal readonly struct SpaceResult
    {
        internal readonly SpaceOutcome Outcome;
        internal readonly int Active, Total;
        internal readonly float Air, Elapsed;
        internal readonly double ReturnAt;
        internal bool Ended => Outcome != SpaceOutcome.Playing;
        internal string Reason => Outcome switch
        {
            SpaceOutcome.Survived => "时间结束，剩余粪便面积最少者获胜",
            SpaceOutcome.OutOfAir => "空间站空气储备耗尽",
            SpaceOutcome.CrewDown => "全员失去行动能力，无法继续救援",
            _ => ""
        };

        internal static SpaceOutcome Evaluate(float air, int active, int total, double remaining)
        {
            if (total <= 0) return SpaceOutcome.Playing;
            if (air <= 0) return SpaceOutcome.OutOfAir;
            if (active == 0) return SpaceOutcome.CrewDown;
            if (remaining > 0) return SpaceOutcome.Playing;
            return SpaceOutcome.Survived;
        }

        internal SpaceResult(SpaceOutcome outcome, int active, int total, float air, float elapsed, double returnAt)
        {
            Outcome = outcome;
            Active = active;
            Total = total;
            Air = air;
            Elapsed = elapsed;
            ReturnAt = returnAt;
        }
    }

    /// <summary>Local space prototype; values are temporary and are not multiplayer-authoritative.</summary>
    public sealed class SpacePracticeRound : MonoBehaviour
    {
        internal SpaceResult Result { get; private set; }
        internal double FinalArea { get; private set; }
        public const float Duration = Core.RoundClock.MapSeconds;
        public const float MaximumAir = 100f;
        // Temporary tuning values, in air points per second.
        public const float BaseAirPerSecond = .1f;
        public const float LeakAirPerSecond = .5f;
        public const float ThrustAirPerSecond = .02f;
        internal int ThrustCount { get; private set; }
        internal static float AirRate(float pollution, int leaks, int jets) =>
            BaseAirPerSecond + pollution * WasteAirPerSecond + leaks * LeakAirPerSecond + jets * ThrustAirPerSecond;
        public const float WasteAirPerSecond = .1f;
        public const float RadiationWarningSeconds = 15f;
        public const float RadiationStormSeconds = 10f;
        public const float RadiationDamagePerSecond = 2f;
        public const float MeteorWarningSeconds = 15f;
        public const float MeteorImpactSeconds = 5f;
        public const float MeteorDamagePerSecond = 3f;
        public enum MeteorStage { Idle, Warning, Impact }
        public MeteorStage Meteor { get; private set; }
        public float MeteorRemaining { get; private set; }
        public string MeteorResult { get; private set; }
        public float MeteorResultUntil { get; private set; }
        public enum RadiationStage { Idle, Warning, Storm }
        public RadiationStage Radiation { get; private set; }
        public float RadiationRemaining { get; private set; }
        public float RadiationClearedUntil { get; private set; }
        internal readonly SpacePower Power = new();
        internal double PowerTime => Archive.TutorialJourney.Playing ? Time.timeAsDouble : Duration - Remaining;
        internal string RoutePower(SpaceDevice from, SpaceDevice to)
        {
            var error = Power.Transfer(from, to, PowerTime, SpacePower.Occupied(), OxygenProcessing);
            if (error == null)
            {
                Archive.ArchiveTracker.Report(world.OfflinePlayer, "spacePanel");
                if (to == SpaceDevice.Purifier) Archive.ArchiveTracker.Report(world.OfflinePlayer, "spaceFilter");
            }
            if (error != null || to >= SpaceDevice.Oxygen) return error;
            foreach (var waste in FindObjectsByType<SpaceWaste>(FindObjectsSortMode.None))
            {
                if (waste.gameObject.scene != gameObject.scene) continue;
                foreach (var piece in waste.GetComponentsInChildren<Rigidbody>())
                    if (waste.CanFlush(piece, to, out var drain)) waste.Flush(piece.transform, drain);
            }
            return null;
        }
        private readonly SpaceAirSupply supply = new();
        public const float AirPerUrine = .2f;
        public const float OxygenProcessSeconds = 3f;
        public float Air => supply.Air;
        public float CollectedUrine => supply.CollectedUrine;
        public float OxygenProcessRemaining => supply.OxygenProcessRemaining;
        public bool OxygenProcessing => supply.OxygenProcessing;
        public float AvailableOxygen => supply.AvailableOxygen;
        public bool StartOxygenProduction()
        {
            if (Remaining <= 0 || !Power.On(SpaceDevice.Oxygen) || !supply.StartOxygenProduction()) return false;
            if (world) supply.Operator = world.OfflinePlayer;
            return true;
        }
        public void AddCollectedUrine(float amount) => supply.AddCollectedUrine(amount);
        private double remaining = Duration;
        public float Remaining => (float)remaining;
        public int LeakCount => repairs == null ? 0 : repairs.Count(item => item != null && item.Preview != null &&
            item.Preview.Broken != null && item.Preview.Broken.activeInHierarchy);
        internal float Pollution => FindObjectsByType<SpaceWasteBounce>(FindObjectsSortMode.None)
            .Where(piece => piece.gameObject.scene == gameObject.scene).Sum(piece => piece.Pollution);
        public int WastePieceCount => FindObjectsByType<SpaceWaste>(FindObjectsSortMode.None)
            .Where(waste => waste.gameObject.scene == gameObject.scene)
            .Sum(waste => waste.GetComponentsInChildren<Rigidbody>().Count(piece => !piece.isKinematic));
        private readonly SpaceHazardSchedule schedule = new();
        private SpaceWallRepair[] repairs;
        private Transform shelter;
        private Door shelterDoor;
        private Playground world;

        private void Awake()
        {
            repairs = FindObjectsByType<SpaceWallRepair>(FindObjectsSortMode.None);
            world = GetComponent<Playground>();
            var shelterObject = GameObject.Find("Emergency shelter");
            shelter = shelterObject != null ? shelterObject.transform : null;
            shelterDoor = shelterObject != null ? shelterObject.GetComponent<Door>() : null;
        }
        private readonly System.Collections.Generic.HashSet<Item> looseTools = new();
        internal void Released(Item tool) => looseTools.Add(tool);
        private void FixedUpdate()
        {
            var maneuver = SpaceManeuver.At(Remaining);
            if (Result.Ended) return;
            var pull = new SpaceLeakPull(System.Array.Find(repairs, wall => wall && wall.Leaking));
            if (!maneuver.Active && !pull.Active) return;
            foreach (var tool in looseTools)
            {
                if (maneuver.Active) maneuver.PushTool(tool, Time.fixedDeltaTime);
                else pull.Pull(tool);
            }
            foreach (var piece in FindObjectsByType<SpaceWasteBounce>(FindObjectsSortMode.None))
            {
                if (piece.gameObject.scene != gameObject.scene) continue;
                if (maneuver.Active) piece.Push(maneuver.Direction);
                else pull.Pull(piece);
            }
        }

        internal void TrainingAir(float air){if(Archive.TutorialJourney.Playing)supply.SetInitialAir(air);}
        private void LateUpdate()
        {
            if(Archive.TutorialJourney.Playing)
            {
                if (OxygenProcessing) supply.Advance(Time.deltaTime, Power.Filter(Pollution), LeakCount, 0);
                if (Radiation!=RadiationStage.Idle && (RadiationRemaining>1 || IsSheltered(world.OfflinePlayer)))
                    AdvanceRadiation(IsSheltered(world.OfflinePlayer)?Time.deltaTime*8:Time.deltaTime);
                return;
            }
            if (Result.Ended)
            {
                if (Time.unscaledTimeAsDouble >= Result.ReturnAt) Match.ReturnToDressingRoom();
                return;
            }
            if (Keyboard.current?.f6Key.wasPressedThisFrame == true) world?.OfflinePlayer?.GetComponent<SpacePracticeNeeds>()?.ApplyDamage(SpacePracticeNeeds.MaximumHealth);
            if (Keyboard.current?.f9Key.wasPressedThisFrame == true) StartRadiation();
            if (Keyboard.current?.f10Key.wasPressedThisFrame == true && !StartMeteor())
                world?.OfflinePlayer?.GetComponent<SpacePracticeNeeds>()?.Notify("无法触发撞击：请先处理破洞或重新进入场景");
            var pilot = world?.OfflinePlayer;
            ThrustCount = pilot && pilot.GetComponent<NatureCalls.Input.PlayerInput>().Thrusting ? 1 : 0;
            Advance(Time.deltaTime);
            if (!pilot) return;
            var needs = pilot.GetComponent<SpacePracticeNeeds>();
            int active = needs.Incapacitated ? 0 : 1;
            var outcome = SpaceResult.Evaluate(Air, active, 1, Remaining);
            if (outcome == SpaceOutcome.Playing) return;
            var rows = new System.Collections.Generic.List<Standing> { new() { Author = StoolOutput.AuthorOf(pilot) } };
            var groups = FindObjectsByType<SpaceWaste>(FindObjectsSortMode.None).Where(w => w.gameObject.scene == gameObject.scene);
            FinalArea = Standings.CalculateSpace(groups, rows)[0].Tiles * Standings.SpaceAreaUnit;
            Result = new SpaceResult(outcome, active, 1, Air, Duration - Remaining,
                Time.unscaledTimeAsDouble + Core.MatchRules.SettlementSeconds);
            needs.FinishRound();
        }

        public bool StartRadiation()
        {
            if (Radiation != RadiationStage.Idle || Meteor != MeteorStage.Idle || Remaining <= 0f || shelter == null || shelterDoor == null) return false;
            schedule.RecordStart(Duration - remaining);
            Radiation = RadiationStage.Warning;
            RadiationRemaining = RadiationWarningSeconds;
            RadiationClearedUntil = 0f;
            MeteorResultUntil = 0f;
            return true;
        }

        public bool StartMeteor()
        {
            if (Meteor != MeteorStage.Idle || Radiation != RadiationStage.Idle || Remaining <= 0f || shelter == null || shelterDoor == null || !SpaceWallDamagePreview.CanTriggerRandom()) return false;
            schedule.RecordStart(Duration - remaining);
            Meteor = MeteorStage.Warning;
            MeteorRemaining = MeteorWarningSeconds;
            MeteorResult = null; MeteorResultUntil = 0f;
            RadiationClearedUntil = 0f;
            return true;
        }

        private void FinishMeteorPhase()
        {
            if (Meteor == MeteorStage.Warning) { Meteor = MeteorStage.Impact; MeteorRemaining = MeteorImpactSeconds; return; }
            Meteor = MeteorStage.Idle;
            MeteorResult = SpaceWallDamagePreview.TryTriggerRandom(out var cabin) ? $"撞击结束，{cabin} 舱损坏！请前往维修" : "撞击结束，未能生成新的破洞";
            MeteorResultUntil = Time.unscaledTime + 6f;
        }

        public bool IsSheltered(Movement player) => IsSheltered(player, shelterDoor);

        internal static bool IsSheltered(Movement player, Door shelterDoor)
        {
            var shelter = shelterDoor ? shelterDoor.transform : null;
            if (player == null || shelter == null || shelterDoor == null || shelterDoor.IsOpen) return false;
            var point = shelter.InverseTransformPoint(player.ViewOrigin);
            return point.y >= .1f && point.y <= 2.6f && Mathf.Abs(point.x) <= 1.15f &&
                Mathf.Abs(point.z) <= 1.1f && Mathf.Abs(point.x) + Mathf.Abs(point.z) <= 1.95f;
        }

        private void AdvanceRadiation(float seconds)
        {
            while (seconds > 0f && Radiation != RadiationStage.Idle)
            {
                float step = Mathf.Min(seconds, RadiationRemaining);
                if (Radiation == RadiationStage.Storm && world != null && world.OfflinePlayer != null && !IsSheltered(world.OfflinePlayer))
                    world.OfflinePlayer.GetComponent<SpacePracticeNeeds>()?.ApplyDamage(step * RadiationDamagePerSecond);
                seconds -= step;
                RadiationRemaining -= step;
                if (RadiationRemaining > 0f) break;
                if (Radiation == RadiationStage.Warning) { Radiation = RadiationStage.Storm; RadiationRemaining = RadiationStormSeconds; }
                else { Radiation = RadiationStage.Idle; RadiationClearedUntil = Time.unscaledTime + 4f; }
            }
        }

        public void Advance(float seconds) => AdvanceClock(seconds);

        // Jump to a scheduled instant without subtracting a rounded HUD value.
        internal void AdvanceTo(double elapsed) => AdvanceClock(remaining - (Duration - elapsed));

        private void AdvanceClock(double seconds)
        {
            if (Result.Ended || !(seconds > 0) || double.IsInfinity(seconds)) return;
            // Event slices use floats. Keep the clock independent of their rounding.
            double endRemaining = System.Math.Max(0, remaining - seconds);
            float unprocessed = (float)System.Math.Min(seconds, remaining);
            while (unprocessed > 0f)
            {
                float step = Meteor == MeteorStage.Idle ? unprocessed : Mathf.Min(unprocessed, MeteorRemaining);
                step = Mathf.Min(step, (float)schedule.UntilNext(Duration - remaining));
                if (OxygenProcessing) step = Mathf.Min(step, OxygenProcessRemaining);
                AdvanceRadiation(step);
                if (Meteor == MeteorStage.Impact && world != null && world.OfflinePlayer != null && !IsSheltered(world.OfflinePlayer))
                    world.OfflinePlayer.GetComponent<SpacePracticeNeeds>()?.ApplyDamage(step * MeteorDamagePerSecond);
                supply.Advance(step, Power.Filter(Pollution), LeakCount, ThrustCount);
                remaining = step >= unprocessed ? endRemaining : System.Math.Max(endRemaining, remaining - step);
                unprocessed -= step;
                if (Meteor != MeteorStage.Idle)
                {
                    MeteorRemaining -= step;
                    if (MeteorRemaining <= 0f) FinishMeteorPhase();
                }
                switch (schedule.TakeDue(Duration - remaining, remaining))
                {
                    case Hazard.Radiation: StartRadiation(); break;
                    case Hazard.Meteor: StartMeteor(); break;
                }
            }
            remaining = endRemaining;
        }

    }

    // Elapsed round seconds at the start of each warning. Each slot is consumed once,
    // even when a manual event or a missing repair plate prevents it from starting.
    internal sealed class SpaceHazardSchedule
    {
        private static readonly (double Time, Hazard Kind)[] Slots =
        {
            (90, Hazard.Radiation), (240, Hazard.Meteor),
            (390, Hazard.Radiation), (510, Hazard.Radiation)
        };
        internal static System.Collections.Generic.IEnumerable<float> EventTimes => System.Array.ConvertAll(Slots, slot => (float)slot.Time +
            (slot.Kind == Hazard.Meteor ? SpacePracticeRound.MeteorWarningSeconds : SpacePracticeRound.RadiationWarningSeconds));
        private int next;
        private double earliest;
        internal void RecordStart(double elapsed) => earliest = elapsed + 60;
        internal double UntilNext(double elapsed) => next < Slots.Length
            ? System.Math.Max(0, Slots[next].Time - elapsed) : double.PositiveInfinity;

        internal Hazard TakeDue(double elapsed, double remaining)
        {
            if (next >= Slots.Length || elapsed < Slots[next].Time) return Hazard.None;
            var slot = Slots[next++];
            double duration = slot.Kind == Hazard.Meteor
                ? SpacePracticeRound.MeteorWarningSeconds + SpacePracticeRound.MeteorImpactSeconds
                : SpacePracticeRound.RadiationWarningSeconds + SpacePracticeRound.RadiationStormSeconds;
            return slot.Time < earliest || remaining <= duration ? Hazard.None : slot.Kind;
        }
    }

    // One calculation for local practice and the authoritative network round.
    internal sealed class SpaceAirSupply
    {
        private const float MaximumAir = SpacePracticeRound.MaximumAir;
        public float Air { get; private set; } = MaximumAir;
        public float CollectedUrine { get; private set; }
        private const float AirPerUrine = SpacePracticeRound.AirPerUrine;
        private const float OxygenProcessSeconds = SpacePracticeRound.OxygenProcessSeconds;
        public float OxygenProcessRemaining { get; private set; }
        internal Movement Operator;
        internal void SetInitialAir(float value) => Air = Mathf.Clamp(value, 0, MaximumAir);
        private float urineReserved;
        public bool OxygenProcessing => OxygenProcessRemaining > 0f;
        public float AvailableOxygen => CollectedUrine * AirPerUrine;
        public bool StartOxygenProduction()
        {
            if (OxygenProcessing || AvailableOxygen <= .0001f || Air >= MaximumAir) return false;
            urineReserved = CollectedUrine;
            OxygenProcessRemaining = OxygenProcessSeconds;
            return true;
        }
        public void AddCollectedUrine(float amount)
        {
            if (!float.IsNaN(amount) && !float.IsInfinity(amount) && amount > 0f) CollectedUrine += amount;
        }

        public void Advance(float seconds, float pollution, int leaks = 0, int jets = 0)
        {
            float rate = SpacePracticeRound.AirRate(pollution, leaks, jets);
            float step = OxygenProcessing ? Mathf.Min(seconds, OxygenProcessRemaining) : seconds;
            Air = Mathf.Max(0, Air - rate * step);
            if (!OxygenProcessing) return;
            OxygenProcessRemaining -= step;
            if (OxygenProcessing) return;
            float used = Mathf.Min(urineReserved, CollectedUrine, (MaximumAir - Air) / AirPerUrine);
            CollectedUrine -= used;
            if (Operator && used > 0) Archive.ArchiveTracker.Report(Operator, "oxygen", used * AirPerUrine);
            Operator = null;
            Air = Mathf.Clamp(Air + used * AirPerUrine - rate * (seconds - step), 0, MaximumAir);
            urineReserved = 0;
        }
    }
}
