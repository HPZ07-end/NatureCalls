using System.Collections.Generic;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Player;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace NatureCalls.UI
{
    public sealed class PalaceRoundView : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => Hud.Register<PalaceRoundView>(rules => rules.Palace);

        public const float MapWidth = 260, MapHeight = 198;
        private PalaceRound round;
        private Playground world;
        private Canvas canvas;
        private RoundDial dial;
        private Text controls;
        private ResultCard result;
        private RectTransform map;
        private Sprite circle;
        private Texture2D coverage;
        private readonly List<(Vector3 position, Portion portion, Color color)> deposits = new();
        private readonly List<Vector2Int> painted = new();
        private readonly Dictionary<Movement, Image> players = new();
        private readonly Dictionary<RepairPoint, Text> faults = new();
        public int PlayerMarkers => players.Count;
        public int FaultMarkers => faults.Count(pair => pair.Key != null && pair.Key.State != RepairState.Normal);
        public bool ResultVisible => result != null && result.Root.activeSelf;
        private const int Width = 40, Depth = 40, South = -5;
        public static Vector2 MapPosition(Vector3 world) => new((world.x + Width / 2) / Width * MapWidth, (world.z - South) / Depth * MapHeight);

        private void Start()
        {
            round = GetComponent<PalaceRound>();
            world = Hud.World;
            if (RuntimeMode.Dedicated || !Hud.Visible<PalaceRoundView>()) { enabled = false; return; }
            var hud = new GameObject("Palace runtime HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            hud.transform.SetParent(transform, false);
            canvas = hud.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = world.Camera.Output;
            canvas.planeDistance = .5f;
            canvas.sortingOrder = 150;
            var scaler = hud.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .5f;
            var root = hud.GetComponent<RectTransform>();

            // The top-left area is reserved for the five-task PalaceTaskView checklist.
            edges = Image(Rect(root, "Warning edges", Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, Vector2.zero), Color.white);
            edges.sprite = Edges();
            edges.enabled = false;
            edges.transform.SetAsFirstSibling();
            dial = new RoundDial(root, HudTheme.For("Palace"),
                Enumerable.Range(1, PalaceRound.Bells).Select(i => i * PalaceRound.BellInterval / PalaceRound.Duration).ToArray());
            var bottom = new Vector2(.5f, 0);
            controls = Label(root, "Palace controls", bottom, bottom, new Vector2(0, HandBar.Top + 2), new Vector2(680, 26), 16);
            controls.alignment = TextAnchor.MiddleCenter;
            var panel = Rect(root, "Live map", Vector2.one, Vector2.one, new Vector2(-18, -18), new Vector2(280, 244));
            HudTheme.For("Palace").Frame(Image(panel, Color.white));
            Label(panel, "Map legend", new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -5), new Vector2(260, 27), 16).text = "PALACE   ○ 玩家   × 维修";
            map = Rect(panel, "Map", new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -34), new Vector2(MapWidth, MapHeight));
            foreach (Transform room in transform)
            {
                var floor = room.Find("Floor");
                if (floor == null || floor.GetComponent<Renderer>() == null) continue;
                var b = floor.GetComponent<Renderer>().bounds;
                var min = MapPosition(b.min);
                var max = MapPosition(b.max);
                var area = Rect(map, room.name, Vector2.zero, Vector2.zero, min + Vector2.one * .5f, max - min - Vector2.one);
                Image(area, new Color(.81f, .68f, .49f));
            }
            coverage = new Texture2D(Width * Footprint.TilesPerMetre, Depth * Footprint.TilesPerMetre,
                TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            coverage.SetPixels32(new Color32[coverage.width * coverage.height]);
            coverage.Apply();
            var layer = Rect(map, "Remaining area", Vector2.zero, Vector2.zero, Vector2.zero, map.sizeDelta).gameObject.AddComponent<RawImage>();
            layer.texture = coverage;
            layer.raycastTarget = false;
            circle = HudKit.Dot();
            result = new ResultCard(root, HudTheme.For("Palace"), () =>
            {
                if (Network.LobbyRoom.Current != null && Match.Mode == MatchMode.Networked) Network.LobbyRoom.Current.ReturnFromPalace();
                else FindFirstObjectByType<MatchExit>()?.Exit();
            });
        }

        private Image edges;

        private static Sprite Edges()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float r = new Vector2(x - 63.5f, y - 63.5f).magnitude / 64;
                    pixels[y * size + x] = new Color(.16f, .07f, .02f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.5f, 1.1f, r)));
                }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect);
        }

        private void ShowBells()
        {
            var player = world.Camera.Target;
            bool playing = player != null && round.Phase == PalaceRoundPhase.Playing;
            dial.Show(round.Remaining, round.Elapsed / PalaceRound.Duration);
            int owed = playing ? round.Owed(player) : 0;
            float hurry = owed > 0 ? Mathf.InverseLerp(30, 5, round.NextBellIn) : 0;
            for (int i = 0; i < dial.Notches.Length; i++)
                dial.ShowBell(i, i < round.BellsRung, playing && i == round.BellsRung, owed > 0, hurry);
            var spray = playing ? player.GetComponent<Spray>() : null;
            float build = spray == null ? 0 : spray.Phase == SprayPhase.Spraying ? .55f : spray.Build;
            edges.enabled = build > 0;
            if (!edges.enabled) return;
            float beat = .06f * Mathf.Sin(Time.unscaledTime * 16) * build;
            edges.color = new Color(1, 1, 1, Mathf.Clamp01(build * 1.6f));
            edges.rectTransform.sizeDelta = ((RectTransform)canvas.transform).rect.size * (1.9f - .75f * build + beat);
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size) =>
            HudKit.Rect(parent, name, anchor, pivot, position, size);
        private static Image Image(RectTransform rect, Color color) => HudKit.Image(rect, color);
        private static Text Label(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size, int fontSize) =>
            HudKit.Label(parent, name, anchor, pivot, position, size, fontSize, HudTheme.For("Palace").Paper);

        private readonly List<Image> depositMarkers = new();
        private int markers;
        private float nextCoverage;

        // A sprayed floor holds hundreds of patches: new ones are added to the picture, and only a removal redraws it.
        private void DrawCoverage()
        {
            if (deposits.Count > 100 && Time.unscaledTime < nextCoverage) return;
            nextCoverage = Time.unscaledTime + .2f;
            int count = 0, known = deposits.Count;
            bool changed = false;
            var messes = world.Messes;
            for (int i = 0; i < messes.Count; i++)
            {
                var mess = messes[i];
                if (!mess || !mess.Portion.Present) continue;
                var deposit = (mess.transform.position, mess.Portion, LobbyPalette.ForAuthor(mess.Portion.Author));
                if (count == deposits.Count) deposits.Add(deposit);
                else if (!deposits[count].Equals(deposit)) { deposits[count] = deposit; changed = true; }
                count++;
            }
            changed |= count < known;
            if (!changed && count == known) return;
            deposits.RemoveRange(count, deposits.Count - count);
            if (changed)
            {
                foreach (var pixel in painted) coverage.SetPixel(pixel.x, pixel.y, Color.clear);
                painted.Clear();
                known = markers = 0;
            }
            for (int i = known; i < count; i++) Paint(deposits[i]);
            for (int i = markers; i < depositMarkers.Count; i++) depositMarkers[i].enabled = false;
            coverage.Apply();
        }

        // One texel per scoring tile. Replace pixels so repeated snapshots never blend twice.
        private void Paint((Vector3 at, Portion portion, Color color) deposit)
        {
            var (at, portion, color) = deposit;
            // A marker for each of a trail's hundreds of patches would only hide the line.
            if (!portion.Trail)
            {
                if (markers == depositMarkers.Count)
                {
                    var dot = Image(Rect(map, "Deposit", Vector2.zero, Vector2.one * .5f, Vector2.zero, Vector2.zero), color);
                    dot.sprite = circle;
                    depositMarkers.Add(dot);
                }
                var marker = depositMarkers[markers++];
                marker.enabled = true;
                marker.color = color;
                marker.rectTransform.anchoredPosition = MapPosition(at);
                marker.rectTransform.sizeDelta = Vector2.one * Mathf.Clamp(3 + 12 * Mathf.Sqrt((float)portion.Area), 4, 24);
            }
            var area = new Footprint();
            area.Cover(at.x, at.y, at.z, portion);
            foreach (var cell in area.Cells)
            {
                int x = cell.x + coverage.width / 2, y = cell.z - South * Footprint.TilesPerMetre;
                if (x < 0 || x >= coverage.width || y < 0 || y >= coverage.height) continue;
                coverage.SetPixel(x, y, color);
                painted.Add(new Vector2Int(x, y));
            }
        }

        private void LateUpdate()
        {
            if (canvas == null || !world || !round) return;
            DrawCoverage();
            var target = world.Camera.Target;
            var input = !round.Ended && target != null ? target.GetComponent<Input.PlayerInput>() : null;
            controls.enabled = input != null;
            if (input == null) return;
            var gait = target.GetComponent<Gait>();
            controls.text = gait != null && gait.Prompt.Length > 0 ? gait.Prompt : input.ToiletPrompt.Length > 0 ? input.ToiletPrompt : input.HoldingBowel
                ? "正在憋便"
                : "";
        }

        private void Update()
        {
            if (canvas == null || round == null) return;
            canvas.worldCamera = world.Camera.Output;
            ShowBells();
            foreach (var p in FindObjectsByType<Movement>(FindObjectsSortMode.None))
            {
                if (!players.TryGetValue(p, out var marker))
                {
                    marker = Image(Rect(map, p.name, Vector2.zero, Vector2.one * .5f, Vector2.zero, Vector2.one * 9), p.Controlled ? Color.cyan : Color.white);
                    marker.sprite = circle;
                    players[p] = marker;
                }
                marker.rectTransform.anchoredPosition = MapPosition(p.transform.position);
                marker.color = p.Controlled ? Color.cyan : Color.white;
            }
            foreach (var dead in players.Keys.Where(p => p == null).ToArray())
            {
                if (players[dead] != null) Object.Destroy(players[dead].gameObject);
                players.Remove(dead);
            }
            foreach (var point in FindObjectsByType<RepairPoint>(FindObjectsSortMode.None))
            {
                if (!faults.TryGetValue(point, out var marker))
                {
                    marker = Label(map, point.name, Vector2.zero, Vector2.one * .5f, Vector2.zero, new Vector2(18, 21), 20);
                    marker.text = "×";
                    marker.alignment = TextAnchor.MiddleCenter;
                    faults[point] = marker;
                }
                marker.rectTransform.anchoredPosition = MapPosition(point.AimPoint);
                marker.color = point.State == RepairState.Repairing ? new Color(1, .7f, .1f) : new Color(.95f, .12f, .15f);
                marker.gameObject.SetActive(point.State != RepairState.Normal);
            }
            result.Show(round.Ended);
        }

        private void OnDestroy()
        {
            if (coverage) Object.Destroy(coverage);
            if (edges)
            {
                Object.Destroy(edges.sprite.texture);
                Object.Destroy(edges.sprite);
            }
            HudKit.Release(circle);
        }
    }
}
