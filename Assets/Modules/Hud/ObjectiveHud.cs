using System;
using System.Linq;
using NatureCalls.Map;
using NatureCalls.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NatureCalls.UI
{
    // Palace supplies its own journal and map. The other maps read live objectives
    // without persisting completion or changing any round rules.
    internal sealed class ObjectiveHud : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => Hud.Register<ObjectiveHud>("Objectives",
            rules => rules.Prison || rules.Space || Hud.World.SpacePractice);

        internal static void ReadKeys(int count, Action toggle, Action<int> select, Action locate)
        {
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.jKey.wasPressedThisFrame) toggle();
            for (int i = 0; i < count; i++)
                if (keys[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) select(i);
            if (keys.lKey.wasPressedThisFrame) locate();
            if (keys.backspaceKey.wasPressedThisFrame) select(-1);
        }

        readonly (string text, Transform anchor)[] rows = new (string, Transform)[4];
        bool folded, locating, visible;
        int selected = -1;
        float refresh;
        Movement player;
        GUIStyle label;

        void Update()
        {
            visible = false;
            var world = Hud.World;
            if (!world || !world.Camera || Match.Frozen) return;
            var target = world.Camera.Target;
            if (!target || !target.Controlled || target.GetComponent<Input.PlayerInput>()?.Rescue != null) return;
            if (target != player) { player = target; refresh = 0; }
            if (MapRules.Current.Prison)
            {
                var prison = Prison.Current;
                var cell = prison ? prison.Find(player) : null;
                if (cell == null || cell.Escaped || prison.Ended) return;
                var state = new PrisonModel(prison, cell);
                rows[0] = (state.Calling ? "立即归队点名" : "留意下次点名", cell.Line);
                rows[1] = ($"挖通牢墙  {state.Wall}/{state.WallGoal}", cell.Wall.transform);
                rows[2] = ($"疏通主管  {state.Main}/{state.MainGoal}", prison.Main.transform);
                rows[3] = ($"爬出下水道  {state.Escaped}/{state.Players}", prison.ExitPoint);
            }
            else
            {
                var round = world.GetComponent<SpacePracticeRound>();
                var shared = Network.Facilities.Current;
                if (round ? round.Result.Ended : !shared || shared.Result.Ended) return;
                if (Time.unscaledTime >= refresh)
                {
                    refresh = Time.unscaledTime + .5f;
                    var wall = FindObjectsByType<SpaceWallRepair>(FindObjectsSortMode.None)
                        .FirstOrDefault(w => w.Leaking);
                    var crew = FindObjectsByType<SpacePracticeNeeds>(FindObjectsSortMode.None)
                        .FirstOrDefault(p => p.Incapacitated && p.transform != player.transform);
                    var pieces = FindObjectsByType<SpaceWasteBounce>(FindObjectsSortMode.None);
                    var waste = pieces.FirstOrDefault(piece => !piece.Dry) ?? pieces.FirstOrDefault();
                    rows[0] = ("回收尿液制氧", FindFirstObjectByType<SpaceOxygenStation>()?.transform);
                    rows[1] = (wall ? $"修补漏气  {wall.Progress:P0}" : "无漏气", wall?.transform);
                    string cleanup = !waste ? "舱内洁净" : waste.Dry ? "污渍已干，无法清理" :
                        waste.Attached ? "用清洁刷刷洗污渍" :
                        waste.GetComponentInParent<SpaceWaste>() is { IsUrine: true } ? "吸取漂浮尿液" : "吸取漂浮粪便";
                    rows[2] = (cleanup, waste?.transform);
                    rows[3] = (crew ? "携带 AED 救援队友" : round ? "AED 救援（单人练习）" : "AED 救援 · 暂无伤员", crew?.transform);
                }
            }
            visible = true;
            ReadKeys(rows.Length, () => { folded = !folded; locating = false; },
                i => { selected = i; folded = locating = false; }, () => { if (!folded && selected >= 0) locating = !locating; });
            if (selected < 0 || !rows[selected].anchor) locating = false;
        }

        void OnGUI()
        {
            if (!visible || !player) return;
            label ??= new GUIStyle(GUI.skin.label) { font = HandwritingFont.Shared, fontSize = 24 };
            var theme = HudTheme.Current;
            var previous = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
            if (scale <= 0) return;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            theme.Box(new Rect(24, 22, 412, folded ? 52 : 202));
            label.normal.textColor = theme.Paper;
            GUI.Label(new Rect(40, 30, 390, 38), folded ? "任务   J 展开" : "任务   1–4 选择   L 定位   J 收起", label);
            var center = new Vector2(Screen.width / scale - 130, 106);
            theme.Box(new Rect(center.x - 106, 16, 212, 180));
            GUI.Label(new Rect(center.x - 12, center.y - 19, 40, 40), "我", label);
            for (int i = 0; i < rows.Length; i++)
            {
                var (text, anchor) = rows[i];
                label.normal.textColor = selected == i ? theme.Accent : theme.Paper;
                if (!folded) GUI.Label(new Rect(40, 68 + 36*i, 390, 36), $"{i+1}   {text}", label);
                if (!anchor) continue;
                var delta = anchor.position - player.transform.position;
                var local = Quaternion.Inverse(player.transform.rotation) * delta;
                var point = center + Vector2.ClampMagnitude(new Vector2(local.x, -local.z)*6, 68);
                GUI.Label(new Rect(point.x - 8, point.y - 18, 40, 36), (i+1).ToString(), label);
                if (!locating || selected != i) continue;
                if (!MapRules.Current.Prison)
                {
                    var distance = new Rect(center.x - 106, 204, 212, 46);
                    theme.Box(distance);
                    GUI.Label(new Rect(distance.x + 12, distance.y + 4, 194, 38),
                        $"任务 {i+1} · {delta.magnitude:0.0} m", label);
                    continue;
                }
                var screen = Hud.World.Camera.Output.WorldToScreenPoint(anchor.position);
                float x = screen.z > 0 ? screen.x / scale : local.x < 0 ? 0 : Screen.width / scale;
                float y = screen.z > 0 ? (Screen.height - screen.y) / scale : Screen.height / scale / 2;
                var pin = new Rect(Mathf.Clamp(x - 90, 16, Screen.width / scale - 196),
                    Mathf.Clamp(y, 230, Screen.height / scale - 180), 180, 42);
                theme.Box(pin);
                GUI.Label(pin, $"  {i+1}   {delta.magnitude:0.0} m", label);
            }
            GUI.matrix = previous;
        }
    }
}
