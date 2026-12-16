using NatureCalls.Core;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.UI
{
    /// <summary>Connects <see cref="VersusHudFeed"/> to the match (MatchContext) and body (PlayerNeeds) read-only state.</summary>
    internal static class VersusHudWiring
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Wire()
        {
            VersusHudFeed.LatestEvent = () => (MatchContext.LastEventText, MatchContext.EventSerial);
            VersusHudFeed.Blackout = () => Mathf.Clamp01(MatchContext.BlackoutRemaining);
            VersusHudFeed.Transit = p => Needs(p) is { } n ? n.Transit : default;
            VersusHudFeed.NextStool = p => Needs(p) is { } n ? n.NextStoolKind : StoolKind.Soft;
            VersusHudFeed.Composure = p => Needs(p) is { } n ? n.Composure / 100f : 1f;
            VersusHudFeed.Endurance = p => Needs(p) is { } n && n.InEndurance ? Mathf.Clamp01(.55f + .45f * n.AimJitterIntensity) : 0f;
            VersusHudFeed.LostControl = p => Needs(p) is { } n && n.IsOutOfControl;
            VersusHudFeed.Vomit = p => Needs(p) is { } n && n.Vomiting ? Mathf.Max(.05f, n.VomitCountdownProgress) : 0f;
            VersusHudFeed.Narrow = p => Needs(p) is { } n ? n.NarrowingIntensity : 0f;
            VersusHudFeed.Comfort = p => Needs(p) is { } n ? Mathf.Max(n.Toileting ? n.ComfortPresentationIntensity : 0f, Mathf.Clamp01(n.ComfortBoostRemaining / 15f) * .6f) : 0f;
        }

        private static PlayerNeeds Needs(Movement player) => player != null && player.TryGetComponent<PlayerNeeds>(out var needs) ? needs : null;
    }
}
