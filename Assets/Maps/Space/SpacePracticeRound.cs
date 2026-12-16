using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using NatureCalls.Facility;
using NatureCalls.Player;

namespace NatureCalls.Map
{
    /// <summary>Local space prototype; values are temporary and are not multiplayer-authoritative.</summary>
    public sealed class SpacePracticeRound : MonoBehaviour
    {
        public const float Duration = 600f;
        public const float MaximumAir = 100f;
        // Temporary tuning values, in air points per second.
        public const float BaseAirPerSecond = .1f;
        public const float LeakAirPerSecond = .5f;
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
        public float Air { get; private set; } = MaximumAir;
        public float CollectedUrine { get; private set; }
        public const float AirPerUrine = .2f;
        public const float OxygenProcessSeconds = 3f;
        public float OxygenProcessRemaining { get; private set; }
        private float urineReserved;
        public bool OxygenProcessing => OxygenProcessRemaining > 0f;
        public float AvailableOxygen => CollectedUrine * AirPerUrine;
        public bool StartOxygenProduction()
        {
            if (OxygenProcessing || Remaining <= 0f || AvailableOxygen <= .0001f || Air >= MaximumAir) return false;
            urineReserved = CollectedUrine;
            OxygenProcessRemaining = OxygenProcessSeconds;
            return true;
        }
        public void AddCollectedUrine(float amount)
        {
            if (!float.IsNaN(amount) && !float.IsInfinity(amount) && amount > 0f) CollectedUrine += amount;
        }
        public float Remaining { get; private set; } = Duration;
        public int LeakCount => repairs == null ? 0 : repairs.Count(item => item != null && item.Preview != null &&
            item.Preview.Broken != null && item.Preview.Broken.activeInHierarchy);
        public int WastePieceCount => FindObjectsByType<SpaceWaste>(FindObjectsSortMode.None)
            .Where(waste => waste.gameObject.scene == gameObject.scene)
            .Sum(waste => waste.GetComponentsInChildren<Rigidbody>().Count(piece => !piece.isKinematic));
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
        private void Update()
        {
            if (Keyboard.current?.f6Key.wasPressedThisFrame == true) world?.OfflinePlayer?.GetComponent<SpacePracticeNeeds>()?.ApplyDamage(SpacePracticeNeeds.MaximumHealth);
            if (Keyboard.current?.f9Key.wasPressedThisFrame == true) StartRadiation();
            if (Keyboard.current?.f10Key.wasPressedThisFrame == true && !StartMeteor())
                world?.OfflinePlayer?.GetComponent<SpacePracticeNeeds>()?.Notify("无法触发撞击：请先处理破洞或重新进入场景");
            Advance(Time.deltaTime);
        }

        public bool StartRadiation()
        {
            if (Radiation != RadiationStage.Idle || Meteor != MeteorStage.Idle || Remaining <= 0f || shelter == null || shelterDoor == null) return false;
            Radiation = RadiationStage.Warning;
            RadiationRemaining = RadiationWarningSeconds;
            RadiationClearedUntil = 0f;
            MeteorResultUntil = 0f;
            return true;
        }

        public bool StartMeteor()
        {
            if (Meteor != MeteorStage.Idle || Radiation != RadiationStage.Idle || Remaining <= 0f || shelter == null || shelterDoor == null || !SpaceWallDamagePreview.CanTriggerRandom()) return false;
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

        public bool IsSheltered(Movement player)
        {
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

        public void Advance(float seconds)
        {
            float elapsed = Mathf.Min(Mathf.Max(0, seconds), Remaining);
            float unprocessed = elapsed;
            while (unprocessed > 0f)
            {
                float step = Meteor == MeteorStage.Idle ? unprocessed : Mathf.Min(unprocessed, MeteorRemaining);
                if (OxygenProcessing) step = Mathf.Min(step, OxygenProcessRemaining);
                AdvanceRadiation(step);
                if (Meteor == MeteorStage.Impact && world != null && world.OfflinePlayer != null && !IsSheltered(world.OfflinePlayer))
                    world.OfflinePlayer.GetComponent<SpacePracticeNeeds>()?.ApplyDamage(step * MeteorDamagePerSecond);
                Air = Mathf.Max(0f, Air - (BaseAirPerSecond + LeakCount * LeakAirPerSecond + WastePieceCount * WasteAirPerSecond) * step);
                Remaining = Mathf.Max(0f, Remaining - step);
                unprocessed -= step;
                if (OxygenProcessing)
                {
                    OxygenProcessRemaining = Mathf.Max(0f, OxygenProcessRemaining - step);
                    if (!OxygenProcessing)
                    {
                        float used = Mathf.Min(urineReserved, CollectedUrine, Mathf.Max(0f, MaximumAir - Air) / AirPerUrine);
                        CollectedUrine -= used; Air = Mathf.Min(MaximumAir, Air + used * AirPerUrine);
                        urineReserved = 0f;
                    }
                }
                if (Meteor == MeteorStage.Idle) continue;
                MeteorRemaining -= step;
                if (MeteorRemaining <= 0f) FinishMeteorPhase();
            }
        }

    }
}
