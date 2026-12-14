using System;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>Temporary local-only needs for the space prototype; no network authority or air/health rules.</summary>
    public sealed class SpacePracticeNeeds : MonoBehaviour
    {
        public const float AccidentDelay = 10f;
        private PlayerNeeds needs;
        private MeshCollider[] capsules;
        private float bladderFullSeconds, bowelFullSeconds, noticeUntil;
        public string Notice { get; private set; } = "";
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
            if (bladderFullSeconds >= AccidentDelay) { bladder = 0; bladderFullSeconds = 0; Accident(); }
            if (bowelFullSeconds >= AccidentDelay) { bowel = 0; bowelFullSeconds = 0; Accident(); }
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
            if (!InsideCapsule()) { Show("请先进入厕所胶囊"); return false; }
            needs.SetVersusState(urine ? 0 : needs.Bladder, urine ? needs.Bowel : 0);
            if (urine) bladderFullSeconds = 0; else bowelFullSeconds = 0;
            Show(urine ? "已安全小便" : "已安全大便");
            return true;
        }

        private void Accident()
        {
            Accidents++;
            Show("失禁了（空气和生命值系统尚未接入）");
        }
        private void Show(string message) { Notice = message; noticeUntil = Time.unscaledTime + 3f; }
        private void OnGUI()
        {
            if (Time.unscaledTime < noticeUntil)
                GUI.Box(new Rect(Screen.width * .5f - 220, 80, 440, 34), Notice);
        }
    }
}
