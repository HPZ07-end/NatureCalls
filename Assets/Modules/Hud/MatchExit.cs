using System.Threading.Tasks;
using NatureCalls.Map;
using NatureCalls.Network;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NatureCalls.UI
{
    /// <summary>
    /// Top-left exit on a map: leaves the room when connected, then returns to the DressingRoom.
    /// Click it (press Esc first to free the mouse) or hold <see cref="ExitKey"/> for <see cref="HoldSeconds"/>;
    /// holding avoids leaving by a stray key press, and the label shows the countdown.
    /// Layout lives in MatchHud.prefab.
    /// </summary>
    public sealed class MatchExit : MonoBehaviour
    {
        public const Key ExitKey = Key.Q;
        public const float HoldSeconds = 1f;
        private const string Caption = "退出（按住 Q）";

        [SerializeField] private Button button;
        private Text label;
        private bool leaving;
        private float held;

        /// <summary>How far the hold has got, 0..1.</summary>
        public float HoldProgress => Mathf.Clamp01(held / HoldSeconds);

        private void Awake()
        {
            button.onClick.AddListener(Exit);
            label = button.GetComponentInChildren<Text>(true);
            var theme = HudTheme.For(gameObject.scene.name);
            if (button.image) theme.Frame(button.image);
            if (label != null) { label.text = Caption; label.color = theme.Paper; }
            var rect = (RectTransform)button.transform;
            if (rect.sizeDelta.x < 260) rect.sizeDelta = new Vector2(260, rect.sizeDelta.y);
        }

        private void Update()
        {
            Hold(Input.InputReader.ExitHeld, Time.unscaledDeltaTime);
        }

        /// <summary>Advances (or resets) the hold-to-exit timer; leaves once it is full.</summary>
        public void Hold(bool pressed, float seconds)
        {
            if (leaving) return;
            held = pressed ? held + seconds : 0f;
            if (label != null) label.text = held > 0 ? $"松开取消… {Mathf.Max(0, HoldSeconds - held):0.0}s" : Caption;
            if (held >= HoldSeconds) Exit();
        }

        public void Exit()
        {
            if (!leaving) _ = ExitAsync();
        }

        private async Task ExitAsync()
        {
            leaving = true;
            button.interactable = false;
            if (label != null) label.text = "退出中…";
            var session = Session.Instance;
            if (session != null && session.Active) await session.LeaveAsync();
            Match.ReturnToDressingRoom();
        }
    }
}
