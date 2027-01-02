using System;
using System.Linq;
using NatureCalls.Map;
using NatureCalls.Facility;
using UnityEngine.UI;
using NatureCalls.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NatureCalls.UI
{
    // Palace and Prison supply their own journal and map. Space reads live objectives
    // without persisting completion or changing any round rules.
    internal sealed class ObjectiveHud : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => Hud.Register<ObjectiveHud>("Objectives",
            rules => rules.Space || Hud.World.SpacePractice);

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

        readonly string[] titles = { "维持空气储备", "修复舱壁", "清理污染", "保障船员安全" };
        readonly bool[] clear = new bool[4];
        string breachCabin;
        RoundDial dial;
        Canvas overlay;
        float[] times;
        GUIStyle instruction;
        internal static float[] Events() => SpaceHazardSchedule.EventTimes.OrderBy(t => t).ToArray();

        void Clock(float remaining)
        {
            if (!overlay)
            {
                var layer = new GameObject("Station clock", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                layer.transform.SetParent(transform, false);
                overlay = layer.GetComponent<Canvas>();
                overlay.renderMode = RenderMode.ScreenSpaceOverlay;
                overlay.sortingOrder = 80;
                var scaler = layer.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1280,720);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            }
            if (dial == null)
            {
                times = Events();
                dial = new RoundDial(overlay.transform, HudTheme.Current,
                    times.Select(t => t / SpacePracticeRound.Duration).ToArray());
            }
            if (!overlay.enabled) overlay.enabled = true;
            float elapsed = SpacePracticeRound.Duration - remaining;
            dial.Show(remaining, Mathf.Clamp01(elapsed / SpacePracticeRound.Duration));
            for (int i=0; i<times.Length; i++)
            {
                bool next = elapsed < times[i] && (i == 0 || elapsed >= times[i-1]);
                dial.ShowBell(i, elapsed >= times[i], next, next, Mathf.InverseLerp(10,0,times[i]-elapsed));
            }
        }

        void OnDisable() { if (overlay) overlay.enabled = false; }

        (string text, Transform anchor) TaskWith(Item tool, Transform goal, string action, string name)
        {
            if (!tool) return ("等待设备就绪", null);
            if (tool.PickedUpBy == player)
                return (Item.FindInSlot(player,player.ActiveHand) == tool ? action : "Tab 换到" + name, goal);
            if (tool.PickedUpBy) return ("队友携带" + name, tool.PickedUpBy.transform);
            var cabinet = tool.PickupContainer;
            if (cabinet && !cabinet.IsOpen && tool.transform.IsChildOf(cabinet.transform))
                return ("E 开柜取" + name, cabinet.transform);
            return ("E 拿起" + name, tool.transform);
        }

        string Deck(Transform target)
        {
            if (!target || station.size.x <= 0) return "";
            float best = float.PositiveInfinity;
            int index = 0;
            for (int i=0; i<decks.Length; i++)
            {
                var point = target.position;
                point.y = decks[i].center.y;
                float distance = decks[i].SqrDistance(point);
                if (distance < best) { best = distance; index = i; }
            }
            return "ABCD"[index] + " 舱 · ";
        }

        readonly Bounds[] decks = new Bounds[4];
        Bounds station;
        CabinDoorTransit[] doors;
        Transform shelter;
        Facility.Door[] capsules;
        SpacePracticeNeeds[] teammates = Array.Empty<SpacePracticeNeeds>();
        SpaceWasteBounce[] pollution = Array.Empty<SpaceWasteBounce>();
        internal enum Mark { None, Urine, Floating, Wall, Floor, Ceiling }
        internal static Mark Marker(SpaceWasteBounce piece, out Color color, out float size)
        {
            color = Gold;
            size = 8;
            if (!piece || piece.AirWeight <= 0) return Mark.None;
            var waste = piece.GetComponentInParent<SpaceWaste>();
            if (!waste) return Mark.None;
            if (waste.IsUrine) return Mark.Urine;
            if (!waste.Portion.Present) return Mark.None;
            color = LobbyPalette.ForAuthor(waste.Portion.Author);
            color.a = piece.Dry ? .55f : 1;
            size = Mathf.Clamp(4 + 11 * Mathf.Sqrt(waste.StoolArea(piece.transform)), 5, 24);
            if (!piece.Attached) return Mark.Floating;
            // Attach aligns local forward with the inward surface normal.
            float y = piece.transform.forward.y;
            return Mathf.Abs(y) < .7071f ? Mark.Wall : y > 0 ? Mark.Floor : Mark.Ceiling;
        }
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
            capsules = FindObjectsByType<Facility.Door>(FindObjectsSortMode.None)
                .Where(SpacePracticeNeeds.IsCapsuleDoor).ToArray();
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
            TextAt(new Vector2(panel.x + 45, 38), $"{"ABCD"[current]} 舱", Cyan, 68);
            void Key(float x, string title, Color color)
            {
                Fill(new Rect(panel.x+x, 33, 10, 10), color, 5);
                TextAt(new Vector2(panel.x+x+39, 38), title, color, 55);
            }
            Key(92, "自己", Color.cyan);
            Key(182, "队友", Color.white);
            Key(272, "尿液", Gold);
            var ink = new Color(.045f, .11f, .15f);
            for (int i = 0; i < decks.Length; i++)
            {
                var b = decks[i];
                var size = new Vector2(b.size.x, b.size.z) * zoom;
                var rect = new Rect(Project(b.center) - size/2, size);
                bool leak = breachCabin != null && breachCabin.StartsWith("ABCD"[i].ToString(), StringComparison.Ordinal);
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
            void Dot(Vector2 p, float radius, Color color)
            {
                Fill(new Rect(p - Vector2.one*(radius+2), Vector2.one*(2*radius+4)), ink, radius+2);
                Fill(new Rect(p - Vector2.one*radius, Vector2.one*(2*radius)), color, radius);
            }
            var eye = player.ViewOrigin;
            foreach (var piece in pollution)
            {
                var mark = Marker(piece, out var color, out float size);
                if (mark == Mark.None) continue;
                var at = piece.transform.position;
                var point = Project(at);
                float radius = size / 2;
                if (mark == Mark.Wall)
                {
                    var normal = piece.transform.forward;
                    var saved = GUI.matrix;
                    GUIUtility.RotateAroundPivot(Mathf.Atan2(normal.x, normal.z) * Mathf.Rad2Deg, point);
                    Fill(new Rect(point.x-radius-3, point.y-2, size+6, 4), color, 2);
                    GUI.matrix = saved;
                    radius += 3;
                }
                else if (mark == Mark.Urine) Dot(point, radius, color);
                else Fill(new Rect(point - Vector2.one*radius, Vector2.one*size), color,
                    mark == Mark.Floating ? radius : 0);
                float dy = at.y - eye.y;
                int arrow = mark == Mark.Floor ? -1 : mark == Mark.Ceiling ? 1 :
                    Mathf.Abs(dy) < 1 ? 0 : dy > 0 ? 1 : -1;
                if (arrow != 0)
                    for (int j=0; j<4; j++)
                        Fill(new Rect(point.x-j-1, point.y-arrow*(radius+6-j), 2*j+2, 1.5f), color);
            }
            var self = Project(player.transform.position);
            for (int i = 0; i < rows.Length; i++)
            {
                if (!folded && selected >= 0 && selected != i && rows[selected].anchor) continue;
                var anchor = rows[i].anchor;
                if (!anchor) continue;
                var p = Project(anchor.position);
                if (anchor.GetComponent<SpaceWasteBounce>()) p.x += p.x > panel.center.x ? -28 : 28;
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
            foreach (var mate in teammates)
                if (mate && mate.transform != player.transform)
                    Dot(Project(mate.transform.position), 6, Color.white);
            Dot(self, 8, Color.cyan);
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(player.transform.eulerAngles.y, self);

            for (int j = 0; j < 8; j++)
                Fill(new Rect(self.x-j-1, self.y-17+j, 2*j+2, 1.5f), Color.cyan);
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
            var round = world.GetComponent<SpacePracticeRound>();
            var shared = Network.Facilities.Current;
            if (round ? round.Result.Ended : !shared || shared.Result.Ended) return;
            if (!round && !Network.LobbyRoom.Current) return;
            float remaining = round ? round.Remaining : (float)Network.LobbyRoom.Current.RoundRemaining;
            if (!Hud.ControlsOpen && !Archive.TutorialJourney.Playing && remaining >= 0)
                Clock(remaining);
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
                pollution = pieces;
                var waste = pieces.Where(piece => !piece.Dry)
                    .OrderBy(piece => (piece.transform.position-player.transform.position).sqrMagnitude).FirstOrDefault();
                var grid = round ? round.Power : shared.Power;
                var stationControl = FindFirstObjectByType<SpaceOxygenStation>();
                float stored = round ? round.CollectedUrine : shared.SpaceUrine;
                bool producing = round ? round.OxygenProcessing : shared.SpaceProcessing > 0;
                clear[0] = (round ? round.Air : shared.SpaceAir) >= SpacePracticeRound.MaximumAir;
                rows[0] = clear[0] ? ("空气已满", null) :
                    producing ? ("正在制氧", stationControl?.transform) :
                    stored <= 0 ? ("在通电胶囊排尿或吸取漂浮尿液", null) :
                    !grid.On(SpaceDevice.Oxygen) && SpacePowerConsole.Current
                        ? ("在驾驶台接通制氧机", SpacePowerConsole.Current.transform)
                        : (stationControl && stationControl.Confirming ? "再次按 E 确认制氧" : "E 查看制氧站", stationControl?.transform);
                if (stored <= 0 && !producing && !clear[0] && capsules != null)
                {
                    int occupied = SpacePower.Occupied();
                    var capsule = capsules.Where(c => c && grid.On(SpacePower.Capsule(c.transform)) &&
                        (occupied & (1 << (int)SpacePower.Capsule(c.transform))) == 0)
                        .OrderBy(c => (c.transform.position-player.transform.position).sqrMagnitude).FirstOrDefault();
                    if (capsule) rows[0] = ("进胶囊，尿意满 30 按 V", capsule.transform);
                }
                breachCabin = wall ? wall.name : null;
                clear[1] = !wall;
                rows[1] = !wall ? ("舱壁完好", null) : !wall.PlateAligned
                    ? TaskWith(wall.Plate, wall.transform, "F 安装钢板", "钢板")
                    : TaskWith(wall.Hammer, wall.transform, $"按住 F 维修 {wall.Progress:P0}", "锤子");
                clear[2] = pieces.Length == 0;
                titles[2] = clear[2] ? "清理污染" : $"清理污染   还剩 {pieces.Length} 片";
                rows[2] = !waste ? (clear[2] ? "舱内洁净" : "污渍已干，无法清理", null) :
                    waste.Attached ? TaskWith(FindFirstObjectByType<SpaceBrush>(), waste.transform, "按住 F 刷洗", "清洁刷")
                    : TaskWith(FindFirstObjectByType<SpaceVacuum>(), waste.transform, "按住 F 吸取漂浮物", "吸尘器");
                clear[3] = !crew;
                rows[3] = crew ? TaskWith(FindFirstObjectByType<SpaceAED>(), crew.transform, "对准队友按 E 救援", "AED")
                    : ("暂无需要救援的队友", null);
            }
            visible = true;
            ReadKeys(rows.Length, () => folded = !folded, i => { selected = i; folded = false; });
        }

        void LateUpdate()
        {
            if (overlay && (!visible || Hud.ControlsOpen || Archive.TutorialJourney.Playing))
                overlay.enabled = false;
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
            if(Archive.TutorialJourney.Playing)
            {
                DrawStation(Screen.width / scale);
                GUI.matrix=previous;
                return;
            }
            const float top = 92;
            instruction ??= new GUIStyle(label) { fontSize = 20, wordWrap = false };
            theme.Frame(new Rect(24, top, 390, folded ? 52 : 318));
            label.normal.textColor = theme.Paper;
            GUI.Label(new Rect(42, top+7, 358, 36), folded ? "船员日志    J 展开" : "船员日志    1–4 定位    J 收起", label);
            DrawStation(Screen.width / scale);
            for (int i = 0; !folded && i < rows.Length; i++)
            {
                float y = top + 51 + i*64;
                Color tint = selected == i ? Gold : clear[i] ? theme.Accent : theme.Paper;
                Fill(new Rect(42,y-3,352,1),new Color(.6f,.9f,.9f,.2f));
                if (selected == i) Fill(new Rect(33,y,4,55), Gold);
                Fill(new Rect(45,y+9,19,19),tint,4);
                Fill(new Rect(47,y+11,15,15),theme.Ink,3);
                if (clear[i]) Fill(new Rect(50,y+14,9,9),tint,2);
                label.normal.textColor = tint;
                GUI.Label(new Rect(74,y,328,34),$"{i+1}   {titles[i]}",label);
                instruction.normal.textColor = clear[i] ? theme.Accent : theme.Paper;
                GUI.Label(new Rect(74,y+30,332,29),Deck(rows[i].anchor)+rows[i].text,instruction);
            }
            GUI.matrix = previous;
        }
    }
}
