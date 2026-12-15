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
                if (!member || !member.sync || !member.sync.IsSpawned || !member.Incapacitated ||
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
            if (!sync || !sync.IsSpawned || !Incapacitated || !player || player.transform == transform) return false;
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
        private void OnDestroy() { if (markerMaterial != null) Destroy(markerMaterial); }
        private PlayerNeeds needs;
        private MeshCollider[] capsules;
        private float bladderFullSeconds, bowelFullSeconds, noticeUntil;
        public string Notice { get; private set; } = "";
        public bool NoticeVisible => !string.IsNullOrEmpty(Notice) && Time.unscaledTime < noticeUntil;
        internal int SuctionCount { get; set; }
        public int Accidents { get; private set; }

        private void Awake()
        {
            needs = GetComponent<PlayerNeeds>();
            var holder = GameObject.Find("Toilet capsules");
            capsules = holder == null ? Array.Empty<MeshCollider>() : holder.GetComponentsInChildren<MeshCollider>()
                .Where(c => c.name.StartsWith("Capsule_HollowShell", StringComparison.Ordinal)).ToArray();
            needs.SetVersusState(0, 0);
        }

        internal void FinishRound()
        {
            GetComponent<Movement>().Immobile = true;
            GetComponent<SpaceHandrailFlight>()?.Stop();
            var input = GetComponent<NatureCalls.Input.PlayerInput>();
            if (input && input.enabled) input.enabled = false;
            enabled = false;
        }

        private void Update()
        {
            if (sync == null) Advance(Time.deltaTime);
        }

        public void Advance(float seconds)
        {
            if (sync != null && (!sync.IsServer || Incapacitated)) return;
            seconds = Mathf.Max(0, seconds);
            float bladderBefore = needs.Bladder, bowelBefore = needs.Bowel;
            float bladder = NeedsRules.TickBladder(bladderBefore, seconds);
            float bowel = NeedsRules.TickBowel(bowelBefore, seconds);
            bladderFullSeconds = bladder >= NeedsRules.UrgencyMax ? bladderFullSeconds + Mathf.Max(0, seconds - (NeedsRules.UrgencyMax - bladderBefore) / NeedsRules.BladderPerSecond) : 0;
            bowelFullSeconds = bowel >= NeedsRules.UrgencyMax ? bowelFullSeconds + Mathf.Max(0, seconds - (NeedsRules.UrgencyMax - bowelBefore) / NeedsRules.BowelPerSecond) : 0;
            if (bladderFullSeconds >= AccidentDelay) { bladder = 0; bladderFullSeconds = 0; Accident(true); }
            if (bowelFullSeconds >= AccidentDelay) { bowel = 0; bowelFullSeconds = 0; Accident(false); }
            needs.SetVersusState(bladder, bowel);
        }

        public bool InsideCapsule()
        {
            var point = GetComponent<Movement>().ViewOrigin;
            return capsules.Any(c => c != null && c.gameObject.activeInHierarchy && c.sharedMesh != null &&
                c.sharedMesh.bounds.Contains(c.transform.InverseTransformPoint(point)));
        }

        public bool Relieve(bool urine)
        {
            if (sync != null && (!sync.IsServer || Incapacitated || (urine ? needs.Bladder : needs.Bowel) <= .001f)) return false;
            bool safe = InsideCapsule();
            float amount = urine ? needs.Bladder : 0f;
            if (urine && amount <= .001f) { Show("尿量不足"); return false; }
            EmitWaste(urine, safe, false, amount);
            needs.SetVersusState(urine ? 0 : needs.Bladder, urine ? needs.Bowel : 0);
            if (urine) bladderFullSeconds = 0; else bowelFullSeconds = 0;
            return true;
        }

        private void Accident(bool urine)
        {
            Accidents++;
            bool safe = InsideCapsule();
            EmitWaste(urine, safe, true, urine ? NeedsRules.UrgencyMax : 0f);
            if (!safe) ApplyDamage(AccidentDamage);
        }
        private void EmitWaste(bool urine, bool safe, bool accident, float amount)
        {
            var kind = StoolRules.Roll(false, needs.Bowel / NeedsRules.UrgencyMax, accident, 0f, UnityEngine.Random.value);
            if (sync != null) sync.PublishSpaceRelief(urine, safe, accident, kind, amount);
            else PresentRelief(urine, safe, accident, kind, amount);
        }

        internal void PresentRelief(bool urine, bool safe, bool accident, StoolKind kind, float amount)
        {
            var player = GetComponent<Movement>();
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
