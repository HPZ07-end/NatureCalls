using NatureCalls.Input;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Player;
using UnityEngine;
using UnityEngine.UI;

namespace NatureCalls.UI
{
    /// <summary>Local hand-slot HUD: active slot, Empty/Holding state and the reason the crosshair cannot act.</summary>
    public sealed class HandHud : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => Hud.Register<HandHud>("Hand HUD", rules => true);

        private GUIStyle text, hint, title;

        private void OnGUI()
        {
            var world = Hud.World;
            var player = world != null && world.Camera != null ? world.Camera.Target : null;
            var input = player != null ? player.GetComponent<PlayerInput>() : null;
            if (Match.Frozen || input == null || !input.isActiveAndEnabled || player == null || !player.Controlled) return;
            if (input.ShowingControls || input.MapChooser != null) return;
            if (input.CaptureMouse && !input.Captured) return;
            if (text == null)
            {
                var font = HandwritingFont.Shared;
                text = new GUIStyle(GUI.skin.label) { font = font, fontSize = 18, wordWrap = true };
                hint = new GUIStyle(GUI.skin.label) { font = font, fontSize = 19, wordWrap = true, alignment = TextAnchor.MiddleCenter };
                title = new GUIStyle(GUI.skin.label) { font = font, fontSize = 15 };
            }
            var theme = HudTheme.Current;
            var avatar = player.GetComponent<NatureCalls.Network.Avatar>();
            if (avatar != null && avatar.IsStunned)
            {
                if (hint == null)
                {
                    hint = new GUIStyle(GUI.skin.label) { font = HandwritingFont.Shared, fontSize = 26, wordWrap = true, alignment = TextAnchor.MiddleCenter };
                }
                var stunRect = new Rect(Screen.width * .5f - 230f, 54f, 460f, 54f);
                theme.Box(stunRect);
                hint.normal.textColor = theme.Accent;
                GUI.Label(new Rect(stunRect.x + 10f, stunRect.y + 7f, stunRect.width - 20f, stunRect.height - 14f),
                    $"被砸晕了  ·  {avatar.StunRemaining:0.0} 秒后恢复", hint);
            }
            const float height = 52f;
            float width = Mathf.Min(148f, Screen.width * .31f);
            float x = Screen.width * .5f - width - 5;
            float y = Screen.height - height - 18f;
            title.normal.textColor = theme.Paper;
            title.alignment = TextAnchor.MiddleLeft;
            Slot(theme, input, true, x, y, width, height);
            Slot(theme, input, false, x + width + 10f, y, width, height);
            if (MapRules.Current.Palace)
            {
                var effects = player.GetComponent<Movement>().PalaceEffects;
                float move = effects.Move(Time.time), release = effects.Release(Time.time);
                if (move != 1 || release != 1)
                    GUI.Label(new Rect(x, y - 48f, 360f, 24f), $"移动 {move:P0} · 排泄 {release:P0}", title);
            }
            var target = input.SelectedItem;
            if (target != null && input.CrosshairHighlight && !input.AimingThrow)
            {
                hint.normal.textColor = theme.Paper;
                ShadowText(new Rect(Screen.width * .5f - 150, Screen.height * .5f + 18, 300, 34),
                    PlayerInput.PalaceItemName(target), hint);
            }
            else if (!input.AimingThrow && input.Focus is Tasks.PalaceTaskObject)
            {
                hint.normal.textColor = theme.Paper;
                string status = ReferenceEquals(input.HoldTarget, input.Focus) && input.HoldProgress > 0
                    ? $"  {input.HoldProgress:P0}" : "";
                ShadowText(new Rect(Screen.width * .5f - 220, Screen.height * .5f + 18, 440, 48),
                    input.FocusPrompt + status, hint);
            }
            var held = input.HeldItem;
            if (held == null)
            {
                if (input.ItemInHand(input.ActiveHand != HandSide.Left) != null)
                {
                    title.alignment = TextAnchor.MiddleRight;
                    ShadowText(new Rect(Screen.width - 206, Screen.height - (Screen.width < 900 ? 110 : 58), 186, 34), "Tab 切换到持物手", title);
                }
                return;
            }
            string use = input.AimingThrow ? "松开 E 投出 · Esc 取消" :
                Mop.IsMop(held) ? input.Phase == PlayerInput.Stage.Cleaning
                    ? $"清理中  {input.CleaningProgress:P0}" : "按住 F 移动鼠标 · 大范围清理" :
                held is PaperRoll ? "长按 F 擦拭" :
                held is Bucket ? "长按 F 接水 · F 倒水" :
                held is Wrench or Plunger or Tasks.PalaceTaskTool ? "对准目标 · 长按 F 使用" :
                held is PalaceItem prop ? prop.Spec.model == "Weight" ? "长按 E 瞄准 · 松开投掷" : "G 使用" : "";
            title.alignment = TextAnchor.MiddleRight;
            var help = new Rect(Screen.width - 276, Screen.height - (Screen.width < 900 ? 128 : 72), 256, 52);
            ShadowText(help, use + (input.AimingThrow ? "" : "\nE 放下 · Tab 换手"), title);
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

        private void Slot(HudTheme theme, PlayerInput input, bool left, float x, float y, float width, float height)
        {
            bool active = input.ActiveHand == (left ? HandSide.Left : HandSide.Right);
            var rect = new Rect(x, y, width, height);
            if (active)
            {
                var previous = GUI.color;
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(rect.x - 3f, rect.y - 3f, rect.width + 6f, rect.height + 6f),
                    Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, theme.Accent, 0f, 10f);
                GUI.color = previous;
            }
            theme.Box(rect);
            var item = input.ItemInHand(left);
            text.normal.textColor = active ? theme.Accent : theme.Paper;
            text.alignment = TextAnchor.MiddleCenter;
            text.fontStyle = FontStyle.Bold;
            GUI.Label(new Rect(x + 4, y, 26, height), left ? "L" : "R", text);
            text.fontStyle = FontStyle.Normal;
            text.normal.textColor = theme.Paper;
            GUI.Label(new Rect(x + 30, y, width - 35, height),
                item == null ? "—" : MapRules.Current.Palace && item is not NatureCalls.Facility.PalaceItem
                    ? PlayerInput.PalaceItemName(item)
                    : string.IsNullOrEmpty(item.PromptLabel) ? item.name : item.PromptLabel, text);
        }
    }
}
