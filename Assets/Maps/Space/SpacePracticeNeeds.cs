using System;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>Temporary local-only needs and health for the space prototype; no network authority.</summary>
    public sealed class SpacePracticeNeeds : MonoBehaviour
    {
        public const float AccidentDelay = 10f;
        public const float MaximumHealth = 100f;
        public const float AccidentDamage = 10f;
        public float Health { get; private set; } = MaximumHealth;
        public bool Incapacitated => Health <= 0f;
        public void ApplyDamage(float amount)
        {
            bool wasActive = !Incapacitated;
            Health = Mathf.Max(0f, Health - Mathf.Max(0f, amount));
            if (!wasActive || !Incapacitated) return;
            GetComponent<Movement>().Immobile = true;
            GetComponent<SpaceHandrailFlight>()?.Stop();
            ShowEmergencyMarker();
        }
        private Material markerMaterial;
        private void ShowEmergencyMarker()
        {
            var marker = new GameObject("Space emergency marker");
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
        public int Accidents { get; private set; }

        private void Awake()
        {
            needs = GetComponent<PlayerNeeds>();
            var holder = GameObject.Find("Toilet capsules");
            capsules = holder == null ? Array.Empty<MeshCollider>() : holder.GetComponentsInChildren<MeshCollider>()
                .Where(c => c.name.StartsWith("Capsule_HollowShell", StringComparison.Ordinal)).ToArray();
            needs.SetVersusState(0, 0);
        }

        private void Update() => Advance(Time.deltaTime);

        public void Advance(float seconds)
        {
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
            bool safe = InsideCapsule();
            float amount = urine ? needs.Bladder : 0f;
            if (urine && amount <= .001f) { Show("尿量不足"); return false; }
            EmitWaste(urine, safe, false, amount);
            needs.SetVersusState(urine ? 0 : needs.Bladder, urine ? needs.Bowel : 0);
            if (urine) bladderFullSeconds = 0; else bowelFullSeconds = 0;
            Show(safe ? (urine ? "已安全小便" : "已安全大便") : (urine ? "舱内出现尿液" : "舱内出现排泄物"));
            return true;
        }

        private void Accident(bool urine)
        {
            Accidents++;
            bool safe = InsideCapsule();
            EmitWaste(urine, safe, true, urine ? NeedsRules.UrgencyMax : 0f);
            if (!safe) ApplyDamage(AccidentDamage);
            Show(safe ? "胶囊已自动处理" : "失禁了，舱内出现污染 · 生命值 -10");
        }
        private void EmitWaste(bool urine, bool safe, bool accident, float amount)
        {
            var player = GetComponent<Movement>();
            var kind = StoolRules.Roll(false, needs.Bowel / NeedsRules.UrgencyMax, accident, 0f, UnityEngine.Random.value);
            if (safe)
            {
                if (urine) FindObjectsByType<SpacePracticeRound>(FindObjectsSortMode.None).FirstOrDefault(round => round.gameObject.scene == gameObject.scene)?.AddCollectedUrine(amount);
                StartCoroutine(SpaceWaste.PlaySuction(player, urine, kind));
            }
            else SpaceWaste.Spawn(player, urine, kind, amount);
        }
        private void Show(string message) { Notice = message; noticeUntil = Time.unscaledTime + 3f; }
        public void Notify(string message) => Show(message);
    }
}
