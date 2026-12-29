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

        internal static void ReadKeys(int count, Action toggle, Action<int> select)
        {
            var keys = Keyboard.current;
            if (keys == null || Hud.ControlsOpen) return;
            if (keys.jKey.wasPressedThisFrame) toggle();
            for (int i = 0; i < count; i++)
                if (keys[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) select(i);
            if (keys.backspaceKey.wasPressedThisFrame) select(-1);
        }

        readonly (string text, Transform anchor)[] rows = new (string, Transform)[4];
        bool folded, visible;
        int selected = -1;
        float refresh;
        Movement player;
        GUIStyle label;

        readonly Bounds[] decks = new Bounds[4];
        Bounds station;
        CabinDoorTransit[] doors;
        Transform shelter;
        SpacePracticeNeeds[] teammates = Array.Empty<SpacePracticeNeeds>();
        GUIStyle caption;
        static readonly Color Cyan = new(.36f, .91f, .94f);
        static readonly Color Gold = new(1f, .81f, .28f);

        internal bool ReadDecks()
        {
            var root = GameObject.Find("Cabin collisions");
            if (!root) return false;
            for (int i = 0; i < decks.Length; i++)
            {
                var floor = root.transform.Find("ABCD"[i] + "_Floor");
                if (!floor || !floor.TryGetComponent<MeshCollider>(out var mesh) || !mesh.enabled) return false;
                decks[i] = mesh.bounds;
                if (i == 0) station = decks[i];
                else station.Encapsulate(decks[i]);
            }
            doors = FindObjectsByType<CabinDoorTransit>(FindObjectsSortMode.None);
            shelter = GameObject.Find("Emergency shelter")?.transform;
            return true;
        }

        static void Fill(Rect rect, Color color, float radius = 0) =>
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius);

        void TextAt(Vector2 point, string text, Color color, float width = 30)
        {
            caption.normal.textColor = color;
            GUI.Label(new Rect(point.x - width/2, point.y - 14, width, 28), text, caption);
        }

        void DrawStation(float edge)
        {
            if (station.size.x <= 0) return;
            caption ??= new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, fontSize = 19, wordWrap = false };
            var panel = new Rect(edge - 392, 18, 368, 224);
            HudTheme.Current.Frame(panel);
            float zoom = Mathf.Min(334 / station.size.x, 172 / station.size.z);
            Vector2 Project(Vector3 p) => panel.center + new Vector2(
                (p.x - station.center.x) * zoom, 13 - (p.z - station.center.z) * zoom);
            int current = 0;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < decks.Length; i++)
            {
                var p = player.transform.position;
                p.y = decks[i].center.y;
                float distance = decks[i].SqrDistance(p);
                if (distance < nearest) { nearest = distance; current = i; }
            }
            TextAt(new Vector2(panel.center.x, 38), $"当前位置  ·  {"ABCD"[current]} 舱", Cyan, 320);
            var ink = new Color(.045f, .11f, .15f);
            for (int i = 0; i < decks.Length; i++)
            {
                var b = decks[i];
                var size = new Vector2(b.size.x, b.size.z) * zoom;
                var rect = new Rect(Project(b.center) - size/2, size);
                bool leak = rows[1].anchor && rows[1].anchor.name.StartsWith("ABCD"[i].ToString(), StringComparison.Ordinal);
                Color rim = leak ? Color.Lerp(Color.red, Color.yellow, Mathf.PingPong(Time.unscaledTime, 1))
                    : i == current ? Cyan : new Color(.36f, .54f, .61f);
                Fill(rect, rim, 6);
                Fill(new Rect(rect.x+2, rect.y+2, rect.width-4, rect.height-4),
                    i == current ? new Color(.09f,.30f,.35f) : ink, 5);
                TextAt(rect.position + new Vector2(14, 14), "ABCD"[i].ToString(), rim);
            }
            foreach (var door in doors)
                if (door) Fill(new Rect(Project(door.AimPoint) - Vector2.one*4, Vector2.one*8), Cyan, 2);
            if (shelter)
            {
                var p = Project(shelter.position);
                Fill(new Rect(p - Vector2.one*11, Vector2.one*22), new Color(.13f,.42f,.8f), 5);
                TextAt(p, "盾", Color.white);
            }
            foreach (var mate in teammates)
            {
                if (!mate || mate.transform == player.transform || !mate.TryGetComponent<Movement>(out var pilot)) continue;
                var p = Project(pilot.transform.position);
                Fill(new Rect(p - Vector2.one*6, Vector2.one*12),
                    LobbyPalette.ForAuthor(Facility.StoolOutput.AuthorOf(pilot)), 6);
            }
            var self = Project(player.transform.position);
            for (int i = 0; i < rows.Length; i++)
            {
                var anchor = rows[i].anchor;
                if (!anchor) continue;
                var p = Project(anchor.position);
                if ((p-self).sqrMagnitude < 400) p = self + new Vector2(self.x > panel.center.x ? -23 : 23, 0);
                Fill(new Rect(p - Vector2.one*11, Vector2.one*22), selected == i ? Gold : i == 1 || i == 3 ? new Color(1,.43f,.36f) : Cyan, 11);
                TextAt(p, (i+1).ToString(), ink);
                if (folded || selected != i) continue;
                var d = anchor.position - player.transform.position;
                var bar = new Rect(panel.x, panel.yMax + 8, panel.width, 42);
                HudTheme.Current.Box(bar);
                string elevation = Mathf.Abs(d.y) < 1 ? "同层" : d.y > 0 ? "上方" : "下方";
                TextAt(bar.center, $"任务 {i+1}   ·   {d.magnitude:0.0} m   ·   {elevation}", Gold, 340);
            }
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(player.transform.eulerAngles.y, self);
            Fill(new Rect(self.x-3, self.y-7, 6, 15), Color.white, 2);
            for (int j = 0; j < 8; j++)
                Fill(new Rect(self.x-j-1, self.y-13+j, 2*j+2, 1.5f), Color.white);
            GUI.matrix = matrix;
        }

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
                    if (station.size.x <= 0) ReadDecks();
                    var wall = FindObjectsByType<SpaceWallRepair>(FindObjectsSortMode.None)
                        .FirstOrDefault(w => w.Leaking);
                    teammates = FindObjectsByType<SpacePracticeNeeds>(FindObjectsSortMode.None);
                    var crew = teammates
                        .FirstOrDefault(p => p.Incapacitated && p.transform != player.transform);
                    var pieces = FindObjectsByType<SpaceWasteBounce>(FindObjectsSortMode.None);
                    var waste = pieces.FirstOrDefault(piece => !piece.Dry) ?? pieces.FirstOrDefault();
                    var grid = round ? round.Power : shared.Power;
                    rows[0] = grid.On(SpaceDevice.Oxygen) || !SpacePowerConsole.Current
                        ? ("回收尿液制氧", FindFirstObjectByType<SpaceOxygenStation>()?.transform)
                        : ("B 舱 · 接通制氧机", SpacePowerConsole.Current.transform);
                    rows[1] = (wall ? $"修补漏气  {wall.Progress:P0}" : "无漏气", wall?.transform);
                    string cleanup = !waste ? "舱内洁净" : waste.Dry ? "污渍已干，无法清理" :
                        waste.Attached ? "用清洁刷刷洗污渍" :
                        waste.GetComponentInParent<SpaceWaste>() is { IsUrine: true } ? "吸取漂浮尿液" : "吸取漂浮粪便";
                    rows[2] = (cleanup, waste?.transform);
                    rows[3] = (crew ? "携带 AED 救援队友" : round ? "AED 救援（单人练习）" : "AED 救援 · 暂无伤员", crew?.transform);
                }
            }
            visible = true;
            ReadKeys(rows.Length, () => folded = !folded, i => { selected = i; folded = false; });
        }

        void OnGUI()
        {
            if (!visible || !player || Hud.ControlsOpen) return;
            label ??= new GUIStyle(GUI.skin.label) { font = HandwritingFont.Shared, fontSize = 24 };
            var theme = HudTheme.Current;
            var previous = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
            if (scale <= 0) return;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            bool prisonMap = MapRules.Current.Prison;
            float top = prisonMap ? 22 : 92;
            if (prisonMap) theme.Box(new Rect(24, top, 412, folded ? 52 : 202));
            else theme.Frame(new Rect(24, top, 412, folded ? 52 : 202));
            label.normal.textColor = theme.Paper;
            GUI.Label(new Rect(40, top + 8, 390, 38), folded ? "任务   J 展开" : "任务   1–4 选择   J 收起", label);
            var center = new Vector2(Screen.width / scale - 130, 106);
            if (!prisonMap) DrawStation(Screen.width / scale);
            else
            {
                theme.Box(new Rect(center.x - 106, 16, 212, 180));
                GUI.Label(new Rect(center.x - 12, center.y - 19, 40, 40), "我", label);
            }
            for (int i = 0; i < rows.Length; i++)
            {
                var (text, anchor) = rows[i];
                label.normal.textColor = selected == i ? theme.Accent : theme.Paper;
                if (!folded) GUI.Label(new Rect(40, top + 46 + 36*i, 390, 36), $"{i+1}   {text}", label);
                if (!prisonMap || !anchor) continue;
                var delta = anchor.position - player.transform.position;
                var local = Quaternion.Inverse(player.transform.rotation) * delta;
                var point = center + Vector2.ClampMagnitude(new Vector2(local.x, -local.z)*6, 68);
                GUI.Label(new Rect(point.x - 8, point.y - 18, 40, 36), (i+1).ToString(), label);
                if (folded || selected != i) continue;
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
