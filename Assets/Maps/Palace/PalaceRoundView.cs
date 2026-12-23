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
        private Font font;
        private Text timer, resultTitle, resultReason;
        private Text controls;
        private GameObject result;
        private RectTransform map;
        private Sprite circle;
        private Texture2D coverage;
        private readonly List<(Vector3 position, Portion portion, Color color)> deposits = new();
        private readonly List<Vector2Int> painted = new();
        private readonly Dictionary<Movement, Image> players = new();
        private readonly Dictionary<RepairPoint, Text> faults = new();
        public int PlayerMarkers => players.Count;
        public int FaultMarkers => faults.Count(pair => pair.Key != null && pair.Key.State != RepairState.Normal);
        private Button button;
        public bool ResultVisible => result != null && result.activeSelf;
        private const int Width = 40, Depth = 40, South = -5;
        public static Vector2 MapPosition(Vector3 world) => new((world.x + Width / 2) / Width * MapWidth, (world.z - South) / Depth * MapHeight);

        private void Start()
        {
            round = GetComponent<PalaceRound>();
            world = Hud.World;
            if (RuntimeMode.Dedicated || !Hud.Visible<PalaceRoundView>()) { enabled = false; return; }
            font = NatureCalls.UI.HandwritingFont.Shared;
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
            timer = Label(root, "Timer", new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -18), new Vector2(240, 40), 30);
            timer.alignment = TextAnchor.MiddleCenter;
            BuildDial(root);
            timer.color=HudTheme.For("Palace").Paper;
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
            var tex = new Texture2D(24, 24, TextureFormat.RGBA32, false);
            var pixels = new Color[24 * 24];
            for (int y = 0; y < 24; y++)
                for (int x = 0; x < 24; x++)
                    pixels[y * 24 + x] = new Color(1, 1, 1, Mathf.Clamp01((11.5f - Vector2.Distance(new Vector2(x, y), Vector2.one * 11.5f)) * 2));
            tex.SetPixels(pixels);
            tex.Apply();
            circle = Sprite.Create(tex, new Rect(0, 0, 24, 24), Vector2.one * .5f);
            result = Rect(root, "Round result", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero).gameObject;
            var stretch = result.GetComponent<RectTransform>();
            stretch.anchorMax = Vector2.one;
            stretch.offsetMin = stretch.offsetMax = Vector2.zero;
            Image(stretch, new Color(.015f, .025f, .04f, .93f));
            var card = Rect(stretch, "Result card", Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, new Vector2(520, 316));
            HudTheme.For("Palace").Frame(Image(card,Color.white));
            resultTitle = Label(card, "Title", Vector2.one * .5f, Vector2.one * .5f, new Vector2(0, 112), new Vector2(460, 60), 38);
            resultTitle.alignment = TextAnchor.MiddleCenter;
            resultReason = Label(card, "Reason", Vector2.one * .5f, Vector2.one * .5f, new Vector2(0, 4), new Vector2(460, 142), 22);
            resultReason.alignment = TextAnchor.MiddleCenter;
            var buttonRect = Rect(card, "Return", Vector2.one * .5f, Vector2.one * .5f, new Vector2(0, -112), new Vector2(220, 42));
            HudTheme.For("Palace").Frame(Image(buttonRect,Color.white));
            buttonRect.GetComponent<Image>().raycastTarget = true;
            button = buttonRect.gameObject.AddComponent<Button>();
            button.onClick.AddListener(() =>
            {
                if (!round || !round.Ended || !button.interactable) return;
                button.interactable = false;
                if (Network.LobbyRoom.Current != null && Match.Mode == MatchMode.Networked) Network.LobbyRoom.Current.ReturnFromPalace();
                else FindFirstObjectByType<MatchExit>()?.Exit();
            });
            var caption = Label(buttonRect, "Caption", Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, new Vector2(220, 42), 20);
            caption.text = "返回准备房";
            caption.alignment = TextAnchor.MiddleCenter;
            result.SetActive(false);
        }

        private const float DialSize = 104;
        private RectTransform dial;
        private Image passed, edges;
        private readonly Image[] notches = new Image[PalaceRound.Bells];

        // A round clock: the ring fills over the ten minutes, and each bell is a mark on it.
        private void BuildDial(RectTransform root)
        {
            edges = Image(Rect(root, "Warning edges", Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, Vector2.zero), Color.white);
            edges.sprite = Edges();
            edges.enabled = false;
            edges.transform.SetAsFirstSibling();
            dial = Rect(root, "Clock", new Vector2(.5f, 1), Vector2.one * .5f, new Vector2(0, -DialSize * .5f - 6), Vector2.one * DialSize);
            Image Ring(string name, string glyph, float size, Color color)
            {
                var image = Image(Rect(dial, name, Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, Vector2.one * size), color);
                image.sprite = ItemIcons.Glyph(glyph);
                return image;
            }
            var theme = HudTheme.For("Palace");
            Ring("Face", "disc", DialSize, new Color(theme.Ink.r, theme.Ink.g, theme.Ink.b, .9f));
            Ring("Track", "ring", DialSize * 1.05f, new Color(1, .95f, .85f, .22f));
            passed = Ring("Passed", "ring", DialSize * 1.05f, theme.Accent);
            passed.type = UnityEngine.UI.Image.Type.Filled;
            passed.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
            passed.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
            for (int i = 0; i < notches.Length; i++)
            {
                float angle = (i + 1) * PalaceRound.BellInterval / PalaceRound.Duration * 2 * Mathf.PI;
                notches[i] = Ring("Bell " + (i + 1), "bell", 27, Color.white);
                notches[i].rectTransform.anchoredPosition = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * DialSize * .435f;
            }
            timer.transform.SetParent(dial, false);
            timer.rectTransform.anchorMin = timer.rectTransform.anchorMax = timer.rectTransform.pivot = Vector2.one * .5f;
            timer.rectTransform.anchoredPosition = Vector2.zero;
            timer.fontSize = 24;
        }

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
            passed.fillAmount = round.Elapsed / PalaceRound.Duration;
            int owed = playing ? round.Owed(player) : 0;
            float hurry = owed > 0 ? Mathf.InverseLerp(30, 5, round.NextBellIn) : 0;
            for (int i = 0; i < notches.Length; i++)
            {
                bool next = playing && i == round.BellsRung;
                notches[i].color = i < round.BellsRung ? new Color(1, 1, 1, .35f) : next && owed > 0 ? Color.Lerp(Color.white, new Color(1, .42f, .3f), .45f + .55f * hurry) : Color.white;
                notches[i].transform.localScale = Vector3.one * (next ? 1.25f + hurry * .3f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 9)) : 1);
                notches[i].transform.localRotation = Quaternion.Euler(0, 0, next ? hurry * 22 * Mathf.Sin(Time.unscaledTime * 24) : 0);
            }
            var spray = playing ? player.GetComponent<Spray>() : null;
            float build = spray == null ? 0 : spray.Phase == SprayPhase.Spraying ? .55f : spray.Build;
            edges.enabled = build > 0;
            if (!edges.enabled) return;
            float beat = .06f * Mathf.Sin(Time.unscaledTime * 16) * build;
            edges.color = new Color(1, 1, 1, Mathf.Clamp01(build * 1.6f));
            edges.rectTransform.sizeDelta = ((RectTransform)canvas.transform).rect.size * (1.9f - .75f * build + beat);
        }

        private RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var t = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            t.SetParent(parent, false);
            t.anchorMin = t.anchorMax = anchor;
            t.pivot = pivot;
            t.anchoredPosition = position;
            t.sizeDelta = size;
            return t;
        }

        private Image Image(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Text Label(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size, int fontSize)
        {
            var label = Rect(parent, name, anchor, pivot, position, size).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = fontSize;
            label.color = HudTheme.For("Palace").Paper;
            label.raycastTarget = false;
            return label;
        }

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
            timer.text = RoundClock.Format(round.Remaining);
            ShowBells();
            if (round.Ended && UnityEngine.InputSystem.Keyboard.current?.enterKey.wasPressedThisFrame == true)
                button.onClick.Invoke();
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
            result.SetActive(round.Ended);
            if (round.Ended)
            {
                resultTitle.text = "个人剩余面积排名";
                resultReason.text = Standings.Summary(showColors: true);
            }
        }

        private void OnDestroy()
        {
            if (coverage) Object.Destroy(coverage);
            if (edges)
            {
                Object.Destroy(edges.sprite.texture);
                Object.Destroy(edges.sprite);
            }
            if (circle != null)
            {
                Object.Destroy(circle.texture);
                Object.Destroy(circle);
            }
        }
    }
}
