using NatureCalls.Core;
using NatureCalls.Map;
using NatureCalls.Network;
using UnityEngine;
using UnityEngine.UI;

namespace NatureCalls.UI
{
    /// <summary>
    /// Shows the time left in the round on the map HUD. A networked round is timed by the host's
    /// <see cref="LobbyRoom"/>; an offline round by <see cref="Match"/>. Hidden when a map is opened directly.
    /// </summary>
    public sealed class MatchClock : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => Hud.Register<MatchClock>(rules => rules.Versus || rules.Space);

        [SerializeField] private Text label;

        public static double Remaining => Match.Mode == MatchMode.Networked
            ? LobbyRoom.Current != null ? LobbyRoom.Current.RoundRemaining : -1
            : Match.OfflineRemaining;

        private void Start() { if (label) label.color = HudTheme.Current.Paper; }

        private void Update()
        {
            if (MapRules.Current.Space || Hud.World?.SpacePractice == true || !Hud.Visible<MatchClock>()) { label.enabled = false; return; }
            if (!TryGetComponent<CanvasGroup>(out var group)) group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = Hud.ShowBars ? 1 : 0;
            var remaining = Remaining;
            label.enabled = remaining >= 0;
            if (remaining >= 0) label.text = "剩余时间  " + RoundClock.Format(remaining);
        }
    }
}
