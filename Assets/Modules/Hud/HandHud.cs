using NatureCalls.Input;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Player;
using UnityEngine;
using UnityEngine.UI;

namespace NatureCalls.UI
{
    /// <summary>Stun banner, timed Palace effects and the Esc controls page. The hands themselves are <see cref="HandBar"/>.</summary>
    public sealed class HandHud : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => Hud.Register<HandHud>("Hand HUD", rules => true);

        private GUIStyle hint, title;

        private void OnGUI()
        {
            var world = Hud.World;
            var player = world != null && world.Camera != null ? world.Camera.Target : null;
            var input = player != null ? player.GetComponent<PlayerInput>() : null;
            if (Match.Frozen || input == null || !input.isActiveAndEnabled || player == null || !player.Controlled) return;
            if (input.ShowingControls || input.MapChooser != null) return;
            if (input.CaptureMouse && !input.Captured) return;
            if (hint == null)
            {
                var font = HandwritingFont.Shared;
                hint = new GUIStyle(GUI.skin.label) { font = font, fontSize = 19, wordWrap = true, alignment = TextAnchor.MiddleCenter };
                title = new GUIStyle(GUI.skin.label) { font = font, fontSize = 15 };
            }
            var theme = HudTheme.Current;
            var avatar = player.GetComponent<NatureCalls.Network.Avatar>();
            if (avatar != null && avatar.IsStunned)
            {
                var stunRect = new Rect(Screen.width * .5f - 230f, 54f, 460f, 54f);
                theme.Box(stunRect);
                hint.normal.textColor = theme.Accent;
                GUI.Label(new Rect(stunRect.x + 10f, stunRect.y + 7f, stunRect.width - 20f, stunRect.height - 14f),
                    $"被砸晕了  ·  {avatar.StunRemaining:0.0} 秒后恢复", hint);
            }
            if (!MapRules.Current.Palace) return;
            var effects = player.GetComponent<Movement>().PalaceEffects;
            float move = effects.Move(Time.time), release = effects.Release(Time.time);
            if (move == 1 && release == 1) return;
            title.normal.textColor = theme.Paper;
            title.alignment = TextAnchor.MiddleCenter;
            float scale = Mathf.Sqrt(Screen.width / 1280f * Screen.height / 720f); // the hand bar's canvas scale
            ShadowText(new Rect(Screen.width * .5f - 180f, Screen.height - (HandBar.Top + 32f) * scale - 24f, 360f, 24f),
                $"移动 {move:P0} · 排泄 {release:P0}", title);
        }

        private static void ShadowText(Rect rect, string value, GUIStyle style)
        {
            Color original = style.normal.textColor;
            style.normal.textColor = Color.black;
            GUI.Label(new Rect(rect.x+1,rect.y+1,rect.width,rect.height), value, style);
            style.normal.textColor = original;
            GUI.Label(rect, value, style);
        }

        private GameObject menu;

        private void LateUpdate()
        {
            var world = Hud.World;
            var player = world != null && world.Camera != null ? world.Camera.Target : null;
            bool show = player != null && player.Controlled && !Match.Frozen &&
                player.GetComponent<PlayerInput>()?.ShowingControls == true;
            if (show && menu == null) BuildControls();
            if (menu != null && menu.activeSelf != show) menu.SetActive(show);
        }

        private void BuildControls()
        {
            menu = new GameObject("Controls", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            menu.transform.SetParent(transform, false);
            var canvas = menu.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            var scaler = menu.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1100,650);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var backdrop = new GameObject("Backdrop", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            backdrop.transform.SetParent(menu.transform, false);
            backdrop.rectTransform.anchorMin = Vector2.zero;
            backdrop.rectTransform.anchorMax = Vector2.one;
            backdrop.rectTransform.sizeDelta = Vector2.zero;
            backdrop.color = new Color(.075f,.055f,.05f,.96f);
            void Line(string value, float x, float y, int size, TextAnchor anchor)
            {
                var line = new GameObject(value, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                line.transform.SetParent(menu.transform, false);
                line.rectTransform.sizeDelta = new Vector2(410,74);
                line.rectTransform.anchoredPosition = new Vector2(x+205,-y-37);
                line.fontSize = size;
                line.font = HandwritingFont.Shared;
                line.fontStyle = size >= 30 || anchor == TextAnchor.MiddleRight ? FontStyle.Bold : FontStyle.Normal;
                line.alignment = anchor;
                line.color = new Color(1,.94f,.82f);
                line.raycastTarget = false;
                line.text = value;
            }
            Line("操作",-205,-303,60,TextAnchor.MiddleCenter);
            Line("键盘",-480,-205,33,TextAnchor.MiddleLeft);
            Line("鼠标",60,-205,33,TextAnchor.MiddleLeft);
            void Row(int i, string action, string key, bool mouse = false)
            {
                float x = mouse ? 60 : -480;
                Line(action,x,-142+i*42,23,TextAnchor.MiddleLeft);
                Line(key,x,-142+i*42,23,TextAnchor.MiddleRight);
            }
            bool space = MapRules.Current.Space;
            Row(0,"移动","W A S D");
            Row(1,space ? "上升 / 下降" : "跳跃 / 下蹲","空格 / Ctrl");
            Row(2,"交互 / 蓄力投掷","短按 / 长按 E");
            Row(3,"使用工具","F");
            Row(4,"切换手","Tab");
            Row(5,"如厕","C");
            Row(6,space ? "排尿" : "憋便",space ? "V" : "左 Shift");
            Row(7,"退出对局","长按 Q");
            Row(0,"环顾四周","移动鼠标",true);
            Row(1,"缩放视角","滚轮",true);
            Row(2,"脱裤 / 提裤","双键下拉 / 上拉",true);
            Line("任务",60,8,33,TextAnchor.MiddleLeft);
            Row(5,"任务手记","J",true);
            Row(6,"任务定位","L",true);
            Line("按 Esc 继续",-205,235,32,TextAnchor.MiddleCenter);
        }
    }
}
