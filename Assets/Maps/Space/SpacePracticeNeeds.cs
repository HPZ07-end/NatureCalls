using System;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Player;
using NatureCalls.Network;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>The same needs rules run in offline practice or on the server for each space player.</summary>
    public sealed class SpacePracticeNeeds : MonoBehaviour
    {
        public const float AccidentDelay = 10f;
        public const float MaximumHealth = 100f;
        public const float AccidentDamage = 10f;
        private NeedsSync sync;
        internal bool TrainingPatient;
        internal bool LocalPatient => TrainingPatient && Archive.TutorialJourney.Playing;
        private static readonly System.Collections.Generic.List<SpacePracticeNeeds> crew = new();
        private void OnEnable() => crew.Add(this);
        private void OnDisable() => crew.Remove(this);

        // Remote avatars disable their CharacterController. Aim against the body without adding physical colliders.
        internal static SpacePracticeNeeds RescueTarget(Movement player)
        {
            var ray = player.ViewRay;
            float nearest = Facility.Interaction.ReachDistance;
            SpacePracticeNeeds result = null;
            foreach (var member in crew)
            {
                if (!member || (!member.LocalPatient && (!member.sync || !member.sync.IsSpawned)) || !member.Incapacitated ||
                    member.transform == player.transform) continue;
                var body = new Bounds(member.transform.position + Vector3.up * .93f, new Vector3(.84f, 1.86f, .84f));
                if (!body.IntersectRay(ray, out float distance) || distance > nearest) continue;
                if (Physics.Raycast(ray, out var hit, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && !hit.transform.IsChildOf(member.transform)) continue;
                nearest = distance;
                result = member;
            }
            return result;
        }
        internal uint Emergency { get; private set; }
        internal bool InRescueRange(Movement player)
        {
            if ((!LocalPatient && (!sync || !sync.IsSpawned)) || !Incapacitated || !player || player.transform == transform) return false;
            var origin = player.ViewOrigin;
            var point = transform.position + Vector3.up * Mathf.Clamp(origin.y - transform.position.y, .25f, 1.65f);
            return Vector3.Distance(origin, point) <= Facility.Interaction.ReachDistance + .42f &&
                (!Physics.Linecast(origin, point, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                 || hit.transform.IsChildOf(transform));
        }

        internal void Bind(NeedsSync owner) => sync = owner;
        internal static bool IsCapsuleDoor(Facility.Door door) =>
            door.transform.parent != null && door.transform.parent.name == "Toilet capsules";

        public float Health { get; private set; } = MaximumHealth;
        public bool Incapacitated => Health <= 0f;
        public void ApplyDamage(float amount)
        {
            if (sync != null) { sync.ApplySpaceDamage(amount); return; }
            SetHealth(Health - Mathf.Max(0, amount));
        }
        internal void SetHealth(float health)
        {
            bool wasIncapacitated = Incapacitated;
            Health = Mathf.Clamp(health, 0, MaximumHealth);
            if (wasIncapacitated == Incapacitated) return;
            if (!Incapacitated)
            {
                GetComponent<Movement>().Immobile = false;
                if (marker) { marker.SetActive(false); Destroy(marker); }
                if (markerMaterial) Destroy(markerMaterial);
                Notify("队友已完成救援 · 已恢复行动");
                return;
            }
            Emergency++;
            GetComponent<Movement>().Immobile = true;
            GetComponent<SpaceHandrailFlight>()?.Stop();
            ShowEmergencyMarker();
        }
        private GameObject marker;
        private Material markerMaterial;
        private void ShowEmergencyMarker()
        {
            marker = new GameObject("Space emergency marker");
            marker.transform.SetParent(transform, false);
            marker.transform.localPosition = new Vector3(0, Movement.StandingEyeHeight + .4f, 0);
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (shader != null)
            {
                markerMaterial = new Material(shader);
                markerMaterial.color = new Color(1f, .1f, .08f);
            }
            void Bar(string name, Vector3 size)
            {
                var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                part.name = name; part.transform.SetParent(marker.transform, false);
                part.transform.localScale = size;
                var collider = part.GetComponent<Collider>(); collider.enabled = false; Destroy(collider);
                if (markerMaterial != null) part.GetComponent<Renderer>().sharedMaterial = markerMaterial;
            }
            Bar("Vertical", new Vector3(.09f, .4f, .06f));
            Bar("Horizontal", new Vector3(.4f, .09f, .06f));
        }
        private void OnDestroy()
        {
            if (markerMaterial != null) Destroy(markerMaterial);
            if (needs) needs.AccidentOutput = null;
        }
        private PlayerNeeds needs;
        private MeshCollider[] capsules;
        private float bladderFullSeconds, noticeUntil;
        public const float BladderFullSeconds = 70f;
        private float bladder;
        public float Bladder => sync != null && !sync.IsServer ? sync.SpaceBladder.Value : bladder;
        public string Notice { get; private set; } = "";
        public bool NoticeVisible => !string.IsNullOrEmpty(Notice) && Time.unscaledTime < noticeUntil;
        internal int SuctionCount { get; set; }
        public int UrineCountdown => sync != null && !sync.IsServer
            ? sync.SpaceUrineCountdown.Value
            : bladder < NeedsRules.UrgencyMax ? 0 : Mathf.Max(1, Mathf.CeilToInt(AccidentDelay - bladderFullSeconds));

        public int Accidents { get; private set; }

        private void Awake()
        {
            needs = GetComponent<PlayerNeeds>();
            var holder = GameObject.Find("Toilet capsules");
            capsules = holder == null ? Array.Empty<MeshCollider>() : holder.GetComponentsInChildren<MeshCollider>()
                .Where(c => c.name.StartsWith("Capsule_HollowShell", StringComparison.Ordinal)).ToArray();
            needs.BeginRound(0);
            needs.AccidentOutput = ForcedRelief;
        }

        internal void FinishRound()
        {
            GetComponent<Movement>().Immobile = true;
            GetComponent<SpaceHandrailFlight>()?.Stop();
            var input = GetComponent<NatureCalls.Input.PlayerInput>();
            if (input && input.enabled) input.enabled = false;
            enabled = false;
        }

        private SpacePracticeRound localRound;
        internal bool Secured => GetComponent<SpaceHandrailFlight>()?.Holding == true || InsideCapsule();

        private Vector3 pushing;
        private Vector3 lastImpact;
        private float freeTravel;
        private bool wallContact;

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            // Solid cabin fittings can stop a pilot even when they cannot hold a stain.
            if (pushing == Vector3.zero || Vector3.Dot(hit.normal, pushing) >= -.5f) return;
            if (hit.collider.GetComponentInParent<Movement>() ||
                hit.collider.GetComponentInParent<NatureCalls.Facility.Item>() ||
                hit.collider.GetComponentInParent<SpaceWasteBounce>() ||
                hit.collider.attachedRigidbody is { isKinematic: false }) return;
            wallContact = true;
        }

        private void LateUpdate()
        {
            if (Incapacitated) return;
            double remaining;
            if (sync)
            {
                if (!sync.IsSpawned || !sync.IsOwner || !LobbyRoom.Current || !Facilities.Current ||
                    !Facilities.Current.HasSpacePower || Facilities.Current.Result.Ended) return;
                remaining = LobbyRoom.Current.RoundRemaining;
            }
            else
            {
                if (!localRound) localRound = FindFirstObjectByType<SpacePracticeRound>();
                if (!localRound || localRound.Result.Ended) return;
                remaining = localRound.Remaining;
            }
            var maneuver = SpaceManeuver.At(remaining);
            if (!maneuver.Active || Secured || !TryGetComponent<CharacterController>(out var controller) || !controller.enabled)
            {
                freeTravel = 0;
                return;
            }
            var before = transform.position;
            pushing = maneuver.Direction;
            wallContact = false;
            controller.Move(pushing * (maneuver.Speed * Time.deltaTime));
            freeTravel += Mathf.Max(0, Vector3.Dot(transform.position - before, pushing));
            pushing = Vector3.zero;
            if (!wallContact) return;
            bool hit = freeTravel >= .35f && maneuver.Speed >= 3f && lastImpact != maneuver.Direction;
            freeTravel = 0;
            if (!hit) return;
            lastImpact = maneuver.Direction;
            if (sync) sync.ManeuverImpactRpc(maneuver.Direction);
            else ApplyDamage(SpaceManeuver.Damage);
            Notify("变轨撞墙 · 生命值 -5");
        }

        private void Update()
        {
            if (sync == null && !Archive.TutorialJourney.Playing) Advance(Time.deltaTime);
        }

        internal void Advance(float seconds)
        {
            // Needs continue while incapacitated, but only the server advances networked players.
            if (sync != null && !sync.IsServer) return;
            if (!float.IsFinite(seconds) || seconds <= 0) return;
            const float rate = NeedsRules.UrgencyMax / BladderFullSeconds;
            float untilFull = (NeedsRules.UrgencyMax - Bladder) / rate;
            bladder = Mathf.Min(NeedsRules.UrgencyMax, Bladder + seconds * rate);
            bladderFullSeconds += Mathf.Max(0f, seconds - untilFull);
            if (bladderFullSeconds >= AccidentDelay) Urinate(true);
        }

        internal MeshCollider CurrentShell
        {
            get
            {
                var point = GetComponent<Movement>().ViewOrigin;
                foreach (var c in capsules)
                    if (SpacePower.Contains(c, point)) return c;
                return null;
            }
        }
        internal SpaceDevice CapsuleDevice => CurrentShell is MeshCollider shell
            ? SpacePower.Capsule(shell.transform) : SpaceDevice.None;

        public bool InsideCapsule() => CapsuleDevice != SpaceDevice.None;
        private bool SafeRelief()
        {
            var device = CapsuleDevice;
            if (device == SpaceDevice.None) return false;
            var grid = sync ? Facilities.Current?.Power : localRound?.Power;
            if (grid == null) grid = SpacePowerConsole.Current?.Grid;
            return grid != null && grid.On(device);
        }

        internal bool ReadyForRelief() => !Incapacitated;

        internal const int MinimumUrine = 30;

        internal bool ReadyToUrinate()
        {
            if (!ReadyForRelief()) return false;
            if (Bladder >= MinimumUrine) return true;
            Show("尿意不足");
            return false;
        }

        public bool Urinate() => ReadyToUrinate() && Urinate(false);

        private bool Urinate(bool accident)
        {
            bool safe = SafeRelief();
            EmitWaste(true, safe, default, Bladder, accident);
            bladder = bladderFullSeconds = 0;
            if (accident) Accident(safe);
            return true;
        }

        public bool Relieve()
        {
            if (!ReadyForRelief()) return false;
            if (!needs.Reserve()) { Show("便意不足"); return false; }
            bool safe = SafeRelief();
            var kind = needs.NextStoolKind;
            if (!needs.Settle(!safe)) return false;
            needs.CompleteRelief();
            needs.MarkUnwiped(null);
            needs.SetPaperRequired(2);
            EmitWaste(false, safe, kind, needs.ReleasedAmount);
            return true;
        }

        private bool ForcedRelief(StoolKind kind)
        {
            bool safe = SafeRelief();
            EmitWaste(false, safe, kind, needs.Transit.AtOutlet, accident: true);
            Accident(safe);
            return !safe;
        }

        private void Accident(bool safe)
        {
            Accidents++;
            if (!safe) ApplyDamage(AccidentDamage);
        }

        private void EmitWaste(bool urine, bool safe, StoolKind kind, float amount = 0, bool accident = false)
        {
            if (safe && !accident) Archive.ArchiveTracker.Report(GetComponent<Movement>(), "capsule");
            if (sync != null) sync.PublishSpaceRelief(urine, safe, accident, kind, amount);
            else PresentRelief(urine, safe, accident, kind, amount);
        }

        internal void PresentRelief(bool urine, bool safe, bool accident, StoolKind kind, float amount)
        {
            var player = GetComponent<Movement>();
            Audio.GameAudio.SpaceDrop(player, safe);
            Show(accident ? (safe ? "胶囊已自动处理" : "失禁了，舱内出现污染 · 生命值 -10")
                : safe ? (urine ? "已安全小便" : "已安全大便") : (urine ? "舱内出现尿液" : "舱内出现排泄物"));
            if (safe)
            {
                if (urine && sync == null) FindObjectsByType<SpacePracticeRound>(FindObjectsSortMode.None).FirstOrDefault(round => round.gameObject.scene == gameObject.scene)?.AddCollectedUrine(amount);
                StartCoroutine(SpaceWaste.PlaySuction(player, urine, kind));
            }
            else if (sync == null) SpaceWaste.Spawn(player, urine, kind, amount);
        }
        private void Show(string message) { Notice = message; noticeUntil = Time.unscaledTime + 3f; }
        public void Notify(string message) => Show(message);
    }
}
