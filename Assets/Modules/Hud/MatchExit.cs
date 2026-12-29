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
    /// holding avoids leaving by a stray key press, and a bar fills meanwhile.
    /// MatchHud supplies the button on prefab maps. Prison and Space use a compact overlay.
    /// </summary>
    public sealed class MatchExit : MonoBehaviour
    {
        public const Key ExitKey = Key.Q;
        public const float HoldSeconds = 1f;
        private const string Caption = "退出  Q";

        [SerializeField] private Button button;
        private Text label;
        private RectTransform fill;
        private bool leaving;
        private float held;

        /// <summary>How far the hold has got, 0..1.</summary>
        public float HoldProgress => Mathf.Clamp01(held / HoldSeconds);

        internal static void Ensure(Playground world)
        {
            if (Archive.TutorialJourney.Playing) return;
            foreach (var root in world.gameObject.scene.GetRootGameObjects())
                if (root.GetComponentInChildren<MatchExit>(true)) return;

            var panel = new GameObject("Exit overlay", typeof(RectTransform), typeof(Canvas));
            panel.SetActive(false);
            panel.transform.SetParent(world.transform, false);
            var canvas = panel.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 155;
            var scaler = panel.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920,1080);
            scaler.matchWidthOrHeight = .5f;
            panel.AddComponent<GraphicRaycaster>();
            if (!UnityEngine.EventSystems.EventSystem.current)
            {
                panel.AddComponent<UnityEngine.EventSystems.EventSystem>();
                panel.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            }
            var face = new GameObject("Exit",typeof(RectTransform),typeof(Image),typeof(Button));
            face.transform.SetParent(panel.transform,false);
            var rect = (RectTransform)face.transform;
            bool space = MapRules.Current.Space || Hud.World?.SpacePractice == true;
            if (space)
            {
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            }
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(24, -22);
            rect.sizeDelta = new Vector2(260,52);
            var caption = new GameObject("Caption",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
            caption.transform.SetParent(rect,false);
            caption.rectTransform.anchorMin = Vector2.zero;
            caption.rectTransform.anchorMax = Vector2.one;
            caption.rectTransform.sizeDelta = Vector2.zero;
            caption.font = HandwritingFont.Shared;
            caption.fontSize = 23;
            caption.alignment = TextAnchor.MiddleCenter;
            caption.raycastTarget = false;
            var exit = panel.AddComponent<MatchExit>();
            exit.button = face.GetComponent<Button>();
            exit.button.targetGraphic = face.GetComponent<Image>();
            panel.SetActive(true);
        }

        private void Awake()
        {
            button.onClick.AddListener(Exit);
            label = button.GetComponentInChildren<Text>(true);
            var theme = HudTheme.For(gameObject.scene.name);
            if (button.image) theme.Frame(button.image);
            if (label != null) { label.text = MapRules.Current.Space || Hud.World?.SpacePractice == true ? "退出（按住 Q）" : Caption; label.color = theme.Paper; }
            var rect = (RectTransform)button.transform;
            var bar = new GameObject("Hold progress", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            bar.color = theme.Accent;
            bar.raycastTarget = false;
            fill = bar.rectTransform;
            fill.SetParent(rect, false);
            fill.anchorMin = fill.anchorMax = Vector2.zero;
            fill.pivot = Vector2.zero;
            fill.anchoredPosition = Vector2.zero;
            fill.sizeDelta = new Vector2(0, 7);
            if (rect.sizeDelta.x < 260) rect.sizeDelta = new Vector2(260, rect.sizeDelta.y);
        }

        private void Update()
        {
            if (Archive.TutorialJourney.Playing) {button.gameObject.SetActive(false);return;}
            Hold(!Archive.ArchiveController.Reading && Input.InputReader.ExitHeld, Time.unscaledDeltaTime);
        }

        /// <summary>Advances (or resets) the hold-to-exit timer; leaves once it is full.</summary>
        public void Hold(bool pressed, float seconds)
        {
            if (leaving) return;
            held = pressed ? held + seconds : 0f;
            if (fill != null) fill.anchorMax = new Vector2(HoldProgress, 0);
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
