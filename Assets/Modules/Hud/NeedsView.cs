using NatureCalls.Core;
using NatureCalls.Map;
using NatureCalls.Player;
using UnityEngine;
using UnityEngine.UI;

namespace NatureCalls.UI
{
    /// <summary>Map HUD bars for the local player's Urgency and Disgust (layout in MatchHud.prefab).</summary>
    public sealed class NeedsView : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => Hud.Register<NeedsView>(rules => !rules.Space && !rules.Palace && Hud.World?.SpacePractice != true && Hud.ShowBars);

        /// <summary>Hides only the legacy urgency/disgust bars (the versus HUD replaces them).</summary>
        public void SetBarsHidden(bool hidden)
        {
            foreach (var graphic in new Graphic[] { urgencyLabel, urgencyFill, disgustLabel, disgustFill })
            {
                if (graphic == null) continue;
                graphic.enabled = !hidden;
                var back = graphic.transform.parent;
                if (back != null && back != transform && back.TryGetComponent<Graphic>(out var frame)) frame.enabled = !hidden;
            }
        }
        [SerializeField] private Text urgencyLabel;
        [SerializeField] private Image urgencyFill;
        [SerializeField] private Text disgustLabel;
        [SerializeField] private Image disgustFill;
        private Playground world;

        private void Start()
        {
            var theme = HudTheme.Current;
            if (urgencyLabel) urgencyLabel.color = theme.Paper;
            if (disgustLabel) disgustLabel.color = theme.Paper;
            if (urgencyFill) urgencyFill.color = theme.Accent;
            if (disgustFill) disgustFill.color = IntestineGauge.AlarmColor;
        }

        private void Update()
        {
            SetBarsHidden(!Hud.Visible<NeedsView>());
            if (!Hud.Visible<NeedsView>()) return;
            if (world == null) world = Hud.World;
            var target = world != null && world.Camera != null ? world.Camera.Target : null;
            var needs = target != null ? target.GetComponent<PlayerNeeds>() : null;
            var urgency = needs != null ? needs.Urgency : 0;
            var disgust = needs != null ? needs.Disgust : 0;
            urgencyFill.fillAmount = urgency / NeedsRules.UrgencyMax;
            disgustFill.fillAmount = disgust / NeedsRules.DisgustThreshold;
            urgencyLabel.text = $"急迫值  {Mathf.FloorToInt(urgency)}/{NeedsRules.UrgencyMax:0}";
            disgustLabel.text = $"恶心值  {Mathf.FloorToInt(disgust)}/{NeedsRules.DisgustThreshold:0}";
        }
    }
}
