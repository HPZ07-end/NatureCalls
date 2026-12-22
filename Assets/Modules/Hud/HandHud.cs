using NatureCalls.Input;
using NatureCalls.Map;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.UI
{
    /// <summary>Local hand-slot HUD: active slot, Empty/Holding state and the reason the crosshair cannot act.</summary>
    public sealed class HandHud : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() => Hud.Register<HandHud>("Hand HUD", rules => !rules.Space && Hud.World?.SpacePractice != true);

        private GUIStyle text, hint, title;

        private void OnGUI()
        {
            var world = Hud.World;
            var player = world != null && world.Camera != null ? world.Camera.Target : null;
            var input = player != null ? player.GetComponent<PlayerInput>() : null;
            if (input == null || !input.isActiveAndEnabled || player == null || !player.Controlled) return;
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
            const float height = 70f, x = 18f;
            float width = MapRules.Current.Palace ? 182f : 150f;
            float y = Screen.height - height - 18f;
            title.normal.textColor = theme.Paper;
            GUI.Label(new Rect(x, y - 24f, 320f, 22f), MapRules.Current.Palace
                ? "滚轮缩放 · Tab 切换激活手" : "滚轮 / Tab 切换激活手", title);
            Slot(theme, input, true, x, y, width, height);
            Slot(theme, input, false, x + width + 10f, y, width, height);
            if (MapRules.Current.Palace)
            {
                var effects = player.GetComponent<Movement>().PalaceEffects;
                float move = effects.Move(Time.time), release = effects.Release(Time.time);
                if (move != 1 || release != 1)
                    GUI.Label(new Rect(x, y - 48f, 360f, 24f), $"移动 {move:P0} · 排泄 {release:P0}", title);
            }
            var message = input.HandHint;
            if (!string.IsNullOrEmpty(message))
            {
                var rect = new Rect(Screen.width * .5f - 380f, Screen.height - 150f, 760f, 42f);
                if (MapRules.Current.Palace)
                {
                    var content = new GUIContent(message);
                    float w = Mathf.Min(Screen.width - 32f, 760f, hint.CalcSize(content).x + 32f);
                    float h = Mathf.Max(42f, hint.CalcHeight(content, w - 24f) + 12f);
                    rect = new Rect((Screen.width - w) * .5f, Screen.height * .5f + 38f, w, h);
                }
                theme.Box(rect);
                hint.normal.textColor = input.AimingThrow ? theme.Accent : theme.Paper;
                GUI.Label(new Rect(rect.x + 12f, rect.y + 4f, rect.width - 24f, rect.height - 8f), message, hint);
            }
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
            string state = item == null ? "Empty" : "Holding";
            if (MapRules.Current.Palace) state = item == null ? "空手" : "持有";
            GUI.Label(new Rect(rect.x + 10f, rect.y + 7f, rect.width - 20f, 24f),
                (active ? "▶ " : "") + (left ? "左手" : "右手") + " · " + state, text);
            text.normal.textColor = theme.Paper;
            GUI.Label(new Rect(rect.x + 10f, rect.y + 34f, rect.width - 20f, 28f),
                item == null ? "—" : MapRules.Current.Palace && item is not NatureCalls.Facility.PalaceItem
                    ? PlayerInput.PalaceItemName(item)
                    : string.IsNullOrEmpty(item.PromptLabel) ? item.name : item.PromptLabel, text);
        }
    }
}
