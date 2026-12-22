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
        private Text controls, leftHand, rightHand;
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
        private Text collapse;
        public bool ResultVisible => result != null && result.activeSelf;
        private const int Width = 58, Depth = 50;
        public static Vector2 MapPosition(Vector3 world) => new((world.x + Width / 2) / Width * MapWidth, world.z / Depth * MapHeight);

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
            collapse = Label(root, "Collapse", new Vector2(0,.5f), new Vector2(0,.5f), new Vector2(18,-80), new Vector2(215,40), 22);
            var dial=Rect(root,"Clock frame",new Vector2(.5f,1),new Vector2(.5f,1),new Vector2(0,-10),new Vector2(184,58));
            HudTheme.For("Palace").Frame(Image(dial,Color.white));
            timer.transform.SetAsLastSibling();
            timer.color=HudTheme.For("Palace").Accent;
            var bottom = new Vector2(.5f, 0);
            controls = Label(root, "Palace controls", bottom, bottom, new Vector2(0, 14), new Vector2(680, 26), 16);
            controls.alignment = TextAnchor.MiddleCenter;
            leftHand = HandLabel(root, "左手");
            rightHand = HandLabel(root, "右手");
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

        private Text HandLabel(RectTransform root, string name)
        {
            var center = new Vector2(.5f, .5f);
            var label = Label(root, name, center, center, Vector2.zero, new Vector2(100, 24), 15);
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            return label;
        }

        private void UpdateHandLabel(Text label, Input.PlayerInput input, bool left)
        {
            label.enabled = false;
            var camera = canvas.worldCamera;
            if (camera == null || input == null || !input.TryGetHand(left, out var point, out var ready, out _)) return;
            var screen = camera.WorldToScreenPoint(point);
            if (screen.z <= 0) return;
            var root = (RectTransform)canvas.transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, camera, out var position)) return;
            label.rectTransform.anchoredPosition = position;
            var prompt = input.HandPrompt(left);
            if (prompt.Length == 0) return;
            label.text = label.name + " · " + prompt;
            label.color = ready ? Crosshair.Ready : Crosshair.Idle;
            label.enabled = true;
        }

        private void DrawCoverage()
        {
            int count = 0;
            bool changed = false;
            var messes = world.Messes;
            for (int i = 0; i < messes.Count; i++)
            {
                var mess = messes[i];
                if (!mess || !mess.Portion.Present) continue;
                var deposit = (mess.transform.position, mess.Portion, LobbyPalette.ForAuthor(mess.Portion.Author));
                if (count == deposits.Count) { deposits.Add(deposit); changed = true; }
                else if (!deposits[count].Equals(deposit)) { deposits[count] = deposit; changed = true; }
                count++;
            }
            if (!changed && count == deposits.Count) return;
            deposits.RemoveRange(count, deposits.Count - count);

            // One texel per scoring tile. Replace pixels so repeated snapshots never blend twice.
            foreach (var pixel in painted) coverage.SetPixel(pixel.x, pixel.y, Color.clear);
            painted.Clear();
            foreach (var (at, portion, color) in deposits)
            {
                var area = new Footprint();
                area.Cover(at.x, at.y, at.z, portion);
                foreach (var cell in area.Cells)
                {
                    int x = cell.x + coverage.width / 2, y = cell.z;
                    if (x < 0 || x >= coverage.width || y < 0 || y >= coverage.height) continue;
                    coverage.SetPixel(x, y, color);
                    painted.Add(new Vector2Int(x, y));
                }
            }
            coverage.Apply();
        }

        private void LateUpdate()
        {
            if (canvas == null || !world || !round) return;
            DrawCoverage();
            var target = world.Camera.Target;
            var input = !round.Ended && target != null ? target.GetComponent<Input.PlayerInput>() : null;
            UpdateHandLabel(leftHand, input, true);
            UpdateHandLabel(rightHand, input, false);
            controls.enabled = input != null;
            if (input == null) return;
            var gait = target.GetComponent<Gait>();
            controls.text = gait != null && gait.Prompt.Length > 0 ? gait.Prompt : input.ToiletPrompt.Length > 0 ? input.ToiletPrompt : input.HoldingBowel
                ? "正在憋便"
                : (input.Reversing ? "后退" : "前进") + " · WASD 前后左右移动   空格跳跃   Ctrl 下蹲   双键下拉脱裤/上拉提裤   左 Shift 憋便";
        }

        private void Update()
        {
            if (canvas == null || round == null) return;
            canvas.worldCamera = world.Camera.Output;
            timer.text = RoundClock.Format(round.Remaining);
            collapse.text = $"崩坏  {round.Collapse:0}%";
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
            if (circle != null)
            {
                Object.Destroy(circle.texture);
                Object.Destroy(circle);
            }
        }
    }
}
