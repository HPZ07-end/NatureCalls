using System.Linq;
using UnityEngine;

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
        public float Air { get; private set; } = MaximumAir;
        public float Remaining { get; private set; } = Duration;
        public int LeakCount => repairs == null ? 0 : repairs.Count(item => item != null && item.Preview != null &&
            item.Preview.Broken != null && item.Preview.Broken.activeInHierarchy);
        private SpaceWallRepair[] repairs;

        private void Awake() => repairs = FindObjectsByType<SpaceWallRepair>(FindObjectsSortMode.None);
        private void Update() => Advance(Time.deltaTime);

        public void Advance(float seconds)
        {
            float elapsed = Mathf.Min(Mathf.Max(0, seconds), Remaining);
            Air = Mathf.Max(0f, Air - (BaseAirPerSecond + LeakCount * LeakAirPerSecond) * elapsed);
            Remaining = Mathf.Max(0f, Remaining - elapsed);
        }

        private void OnGUI()
        {
            float x = Mathf.Max(0, Screen.width - 280f);
            GUI.Box(new Rect(x, 18, 260, 82), "");
            var seconds = Mathf.CeilToInt(Remaining);
            GUI.Label(new Rect(x + 12, 23, 235, 24), $"空气  {Air:0.0} / {MaximumAir:0}");
            GUI.Box(new Rect(x + 12, 47, 155, 14), "");
            var color = GUI.color;
            GUI.color = LeakCount > 0 ? new Color(1f, .45f, .22f) : new Color(.38f, .8f, .95f);
            GUI.Box(new Rect(x + 12, 47, 155 * Mathf.Clamp01(Air / MaximumAir), 14), "");
            GUI.color = color;
            GUI.Label(new Rect(x + 175, 42, 72, 25), LeakCount > 0 ? "漏气中" : "正常");
            GUI.Label(new Rect(x + 12, 67, 235, 25), Remaining > 0 ? $"剩余时间  {seconds / 60:00}:{seconds % 60:00}" : "时间到");
        }
    }
}
