using System.Collections.Generic;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Player;
using NatureCalls.UI;
using UnityEngine;
using UnityEngine.UI;

namespace NatureCalls.Tasks
{
    public sealed class PalaceTaskRow
    {
        public string TaskId { get; internal set; }
        public string TaskName { get; internal set; }
        public string TaskArea { get; internal set; }
        public bool Completed { get; internal set; }
        public bool Checked { get; internal set; }
        public bool Animating { get; internal set; }
        public float StrikethroughProgress { get; internal set; }
        public float StrikethroughWidth => StrikeImage != null ? StrikeImage.rectTransform.sizeDelta.x : 0f;
        public int AnimationPlays => Runtime != null ? Runtime.CompletionAnimationPlays : 0;
        internal PalaceTaskRuntime Runtime;
        internal GameObject Root;
        internal RectTransform NameRect;
        internal RectTransform StrikeRect;
        internal Image BoxImage;
        internal Image CheckImage;
        internal Image StrikeImage;
        internal RawImage Reward;
        internal Image Bell;
        /// <summary>Has to be done before the next bell.</summary>
        public bool Due => Bell != null && Bell.enabled;
        internal Text NameText;
        internal Text AreaText;
        internal float StrikeTargetWidth;
        internal float Elapsed;
        internal bool SyncedCompleted;
    }

    /// <summary>
    /// Palace top-left five-task checklist. It reads the local player's assignment from PalaceTaskManager,
    /// checks rows against runtime state, and plays each task's completion animation once.
    /// </summary>
    public sealed class PalaceTaskView : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => Hud.Register<PalaceTaskView>(rules => rules.Palace);

        public const float PanelWidth = 316f;
        public const float PanelHeight = 238f;
        private const float RowHeight = 38f;
        private const float RowStartY = 36f;
        private const float LineDuration = .38f;
        private const float CheckDuration = .18f;

        public PalaceTaskManager Manager { get; private set; }
        public RectTransform PanelRect { get; private set; }
        public Canvas Canvas { get; private set; }
        public string HeaderText { get; private set; } = "PALACE DUTIES";
        public int DisplayedRoundSerial { get; private set; }
        public ulong DisplayedPlayerId { get; private set; }
        public IReadOnlyList<PalaceTaskRow> Rows => rows;
        public int RowCount => rows.Count;
        public bool HasAssignment => Manager != null && Manager.LocalAssignment != null;
        /// <summary>The object and place of the selected task's next step (for tests).</summary>
        public string SelectedHint => clue != null && clue.gameObject.activeSelf ? hint.Text : "";
        internal string WrittenHint => clue != null && clue.gameObject.activeSelf ? clue.text : "";
        private PalaceTaskHint.Clue hint;
        private RawImage subject, onto;
        private Image gesture, wait, bare;
        /// <summary>Pictograms in the selected clue (for tests), such as "hand wipe".</summary>
        internal string Pictured => clue == null || !clue.gameObject.activeSelf ? "" :
            string.Join(" ", new[] { wait, bare, gesture }.Where(i => i.enabled).Select(i => i.sprite.texture.name));

        private readonly List<PalaceTaskRow> rows = new List<PalaceTaskRow>();
        private Text header;
        private Image pin;
        private Sprite paper, arrow;
        private Text clue, say;
        /// <summary>The sentence that says what the next step is.</summary>
        internal string SaidStep => say != null && say.enabled ? say.text : "";
        public bool Folded { get; private set; }
        public void TogglePanel()
        {
            Folded = !Folded;
        }
        private Text instruction;
        private PalaceTaskRuntime selected;
        private bool dismissed;
        /// <summary>The selected step is marked on screen: at its place, or at the edge towards it.</summary>
        internal bool Located => pin != null && pin.enabled;
        public string SelectedId => selected?.TaskId;

        public void SelectRow(int index)
        {
            var next = index >= 0 && index < rows.Count ? rows[index].Runtime : null;
            if (next != null) Folded = false;
            selected = next;
            dismissed = next == null;
        }

        // There is always a next thing to do on show, unless the player put the journal's pointer away (Backspace).
        private void Advance()
        {
            if (selected == null ? dismissed : !selected.Completed) return;
            selected = rows.Select(row => row.Runtime).FirstOrDefault(task => !task.Completed);
        }
        private Sprite boxSprite;
        private Sprite checkSprite;
        private readonly Color boxColor = new(.40f,.26f,.13f,.90f);
        private readonly Color checkColor = new(.52f,.16f,.09f);
        private readonly Color lineColor = new(.19f,.12f,.07f);

        private void Start()
        {
            if (RuntimeMode.Dedicated || !Hud.Visible<PalaceTaskView>())
            {
                enabled = false;
                return;
            }
            BuildCanvas();
            Refresh();
        }

        private void BuildCanvas()
        {
            Manager = FindFirstObjectByType<PalaceTaskManager>();
            var canvasObject = new GameObject("Palace task HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            Canvas = canvasObject.GetComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.worldCamera = Hud.World != null ? Hud.World.Camera.Output : null;
            Canvas.planeDistance = .5f;
            Canvas.sortingOrder = 30010;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .5f;

            var panel = new GameObject("Task panel", typeof(RectTransform));
            panel.transform.SetParent(canvasObject.transform, false);
            PanelRect = panel.GetComponent<RectTransform>();
            PanelRect.anchorMin = PanelRect.anchorMax = new Vector2(0, 1);
            PanelRect.pivot = new Vector2(0, 1);
            PanelRect.anchoredPosition = new Vector2(12f, -66f);
            PanelRect.sizeDelta = new Vector2(PanelWidth, PanelHeight);
            var background = panel.AddComponent<Image>();
            paper = Paper();
            background.sprite = paper;
            background.type = Image.Type.Sliced;
            panel.AddComponent<Shadow>().effectDistance = new Vector2(2,-3);
            background.raycastTarget = false;

            boxSprite = CreateBoxSprite(20);
            checkSprite = CreateCheckSprite(20);

            header = CreateText(panel.transform, "Header", HeaderText, 16, checkColor);
            Click(header,TogglePanel);
            var headerRect = header.rectTransform;
            headerRect.anchorMin = headerRect.anchorMax = new Vector2(0, 1);
            headerRect.pivot = new Vector2(0, 1);
            headerRect.anchoredPosition = new Vector2(16f, -8f);
            headerRect.sizeDelta = new Vector2(PanelWidth - 32f, 24f);
            header.alignment = TextAnchor.MiddleLeft;

            BuildDetails();
            pin = new GameObject("Task destination",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            pin.transform.SetParent(Canvas.transform,false);
            pin.rectTransform.sizeDelta = new Vector2(9,9);
            pin.color = new Color(1,.82f,.35f);
            pin.raycastTarget = false;
            pin.gameObject.AddComponent<Outline>().effectColor = Color.black;
            pin.enabled = false;
            arrow = CreateArrowSprite(32);
            instruction = CreateText(Canvas.transform, "Task instruction", "", 21, Color.white);
            instruction.alignment = TextAnchor.MiddleCenter;
            instruction.rectTransform.sizeDelta = new Vector2(90,30);
            instruction.gameObject.AddComponent<Outline>().effectColor = Color.black;
            instruction.enabled = false;
            PanelRect.SetAsLastSibling();
        }

        private Sprite Paper()
        {
            const int w = 192, h = 192;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[w*h];
            var random = new System.Random(37);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int edge = Mathf.Min(Mathf.Min(x,w-1-x),Mathf.Min(y,h-1-y));
                float grain = (float)random.NextDouble() * .045f + .018f * Mathf.PerlinNoise(x*.07f,y*.6f);
                var color = Color.Lerp(new Color(.75f,.54f,.30f),new Color(1f,.953f,.81f),Mathf.Clamp01(edge/12f));
                color *= 1f - grain;
                if (edge == 5 || edge == 7) color = new Color(.68f,.47f,.24f);
                color.a = edge == 0 ? 0 : .97f;
                pixels[y*w+x] = color;
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture,new Rect(0,0,w,h),Vector2.one*.5f,100,0,SpriteMeshType.FullRect,
                new Vector4(10,10,10,10));
        }

        private static void Click(Text label, UnityEngine.Events.UnityAction action)
        {
            label.raycastTarget = true;
            var button = label.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(action);
        }

        private void BuildDetails()
        {
            say = CreateText(PanelRect,"Step","",17,checkColor);
            say.rectTransform.anchorMin = say.rectTransform.anchorMax = say.rectTransform.pivot = Vector2.up;
            say.horizontalOverflow = HorizontalWrapMode.Wrap;
            say.verticalOverflow = VerticalWrapMode.Overflow;
            say.enabled = false;
            clue = CreateText(PanelRect,"Clue","",14,new Color(.41f,.21f,.10f));
            clue.rectTransform.anchorMin = clue.rectTransform.anchorMax = clue.rectTransform.pivot = Vector2.up;
            clue.rectTransform.sizeDelta = new Vector2(264,42);
            clue.horizontalOverflow = HorizontalWrapMode.Wrap;
            clue.verticalOverflow = VerticalWrapMode.Overflow;
            // Children of the text, so they fold away with it. They sit to its left.
            subject = Picture("Subject");
            onto = Picture("Onto");
            gesture = Pictogram("use", 26);
            bare = Pictogram("hand", 28);
            wait = Pictogram("wait", 24);
            clue.gameObject.SetActive(false);
        }

        private const float PictureSize = 34;

        private RawImage Picture(string name)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            Fix(image, PictureSize);
            return image;
        }

        private Image Pictogram(string name, float size)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.sprite = ItemIcons.Glyph(name);
            Fix(image, size);
            return image;
        }

        private void Fix(Graphic image, float size)
        {
            image.raycastTarget = false;
            image.transform.SetParent(clue.transform, false);
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0, .5f);
            image.rectTransform.pivot = new Vector2(0, .5f);
            image.rectTransform.sizeDelta = Vector2.one * size;
        }

        private void LateUpdate()
        {
            if (instruction == null) return;
            instruction.enabled = false;
            pin.enabled = false;
            say.enabled = false;
            var player = Manager != null ? Manager.LocalAssignment?.Owner : null;
            if (player != null && player.Controlled && !NatureCalls.Map.Match.Frozen)
                ObjectiveHud.ReadKeys(rows.Count, TogglePanel, SelectRow);
            Advance();
            header.text = Folded ? "侍从手记    J 展开" : "侍从手记    1–5 查阅    J 收起";
            int extra = 0;
            var round = NatureCalls.Map.PalaceRound.Current;
            bool playing = round != null && round.Phase == NatureCalls.Map.PalaceRoundPhase.Playing;
            int due = playing && player != null ? round.Owed(player) : 0;
            foreach (var row in rows)
            {
                row.Root.SetActive(!Folded);
                row.Bell.enabled = !row.Runtime.Completed && due-- > 0;
                if (row.Bell.enabled)
                {
                    float hurry = Mathf.InverseLerp(30, 5, round.NextBellIn);
                    row.Bell.color = Color.Lerp(Color.white, new Color(1, .42f, .3f), hurry > 0 ? .5f + .5f * hurry : 0);
                    row.Bell.rectTransform.localRotation = Quaternion.Euler(0, 0, hurry > 0 ? Mathf.Sin(Time.unscaledTime * (14 + 14 * hurry)) * (8 + 16 * hurry) : 0);
                }
                if (Folded) continue;
                var rect = (RectTransform)row.Root.transform;
                rect.anchoredPosition = new Vector2(0,-(RowStartY + rows.IndexOf(row)*RowHeight + extra));
                bool chosen = row.Runtime == selected;
                row.NameText.color = chosen ? checkColor : lineColor;
                row.NameText.fontStyle = chosen ? FontStyle.Bold : FontStyle.Normal;
                row.AreaText.text = row.TaskArea;
                ShowReward(row, chosen);
                if (chosen && player != null)
                    extra = Details(row,player,rect.anchoredPosition.y - RowHeight);
            }
            if (extra == 0)
            {
                clue.gameObject.SetActive(false);
            }
            PanelRect.sizeDelta = Folded ? new Vector2(191,41) : new Vector2(PanelWidth,PanelHeight+extra);
            float available = ((RectTransform)Canvas.transform).rect.height + PanelRect.anchoredPosition.y - 12;
            PanelRect.localScale = Vector3.one * Mathf.Clamp(available / PanelRect.sizeDelta.y, .1f, 1f);
        }

        // The prize a finished task paid out, or faintly the one that the chosen task would pay next.
        private void ShowReward(PalaceTaskRow row, bool chosen)
        {
            var runtime = row.Runtime;
            int index = runtime.Completed ? runtime.RewardIndex : chosen ? Manager.LocalAssignment.Tasks.Count(t => t.Rewarded) : -1;
            if (!prizes.TryGetValue(index, out var item) || item == null) prizes[index] = item = Facility.PalaceItem.Sample(index);
            var picture = item != null ? ItemIcons.For(item) : null;
            row.Reward.enabled = picture != null;
            row.Reward.texture = picture;
            row.Reward.color = new Color(1, 1, 1, runtime.Completed ? 1 : .55f);
        }
        private readonly Dictionary<int, Facility.PalaceItem> prizes = new();

        private int Details(PalaceTaskRow row, Movement player, float top)
        {
            var task = row.Runtime.Definition;
            var steps = task.Steps;
            int next = 0;
            while (next < steps.Length && PalaceTaskHint.Done(Manager, steps, next)) next++;
            bool show = !row.Runtime.Completed && next < steps.Length;
            clue.gameObject.SetActive(show);
            if (!show) return 0;
            row.AreaText.text = "";
            var active = Item.FindInSlot(player, player.ActiveHand);
            var other = Item.FindInSlot(player, player.ActiveHand == HandSide.Left ? HandSide.Right : HandSide.Left);
            hint = PalaceTaskHint.Describe(Manager,task,next,active,other);
            say.enabled = true;
            say.text = hint.Say;
            say.rectTransform.sizeDelta = new Vector2(260, 22);
            int sayHeight = Mathf.Max(22, Mathf.CeilToInt(say.preferredHeight) + 2);
            say.rectTransform.sizeDelta = new Vector2(260, sayHeight);
            say.rectTransform.anchoredPosition = new Vector2(44, top + 12);
            top -= sayHeight - 12;
            float at = 0;
            void Lay(Graphic image, bool visible)
            {
                image.enabled = visible;
                if (!visible) return;
                image.rectTransform.anchoredPosition = new Vector2(at, 0);
                at += image.rectTransform.sizeDelta.x + 4;
            }
            subject.texture = ItemIcons.For(hint.Subject);
            onto.texture = ItemIcons.For(hint.Onto);
            Lay(wait, hint.Waiting);
            // Read left to right: with what (a bare hand or the tool), what to do, to what.
            bool tooled = subject.texture != null && onto.texture != null;
            Lay(bare, hint.EmptyHand);
            if (hint.EmptyHand) bare.color = active == null ? Color.white : Color.Lerp(Color.white, new Color(1, .45f, .35f), .5f + .5f * Mathf.Sin(Time.unscaledTime * 6));
            if (tooled) Lay(subject, true);
            if (hint.Gesture != null) gesture.sprite = ItemIcons.Glyph(hint.Gesture);
            Lay(gesture, hint.Gesture != null);
            if (!tooled) Lay(subject, subject.texture != null);
            Lay(onto, tooled);
            clue.text = hint.Place + $"\n第 {next + 1} 步，共 {steps.Length} 步";
            clue.alignment = TextAnchor.MiddleLeft;
            int clueHeight = Mathf.Max(at > 0 ? (int)PictureSize : 22, Mathf.CeilToInt(clue.preferredHeight) + 4);
            foreach (Transform picture in clue.transform)
                ((RectTransform)picture).anchoredPosition -= Vector2.right * (at + 2);
            clue.rectTransform.sizeDelta = new Vector2(264 - at,clueHeight);
            clue.rectTransform.anchoredPosition = new Vector2(44 + at,top - 2);
            if (Canvas.worldCamera != null) Locate(hint.Point,player);
            return clueHeight + sayHeight - 4;
        }

        private void Locate(Vector3 point, Movement player)
        {
            var camera = Canvas.worldCamera;
            var root = (RectTransform)Canvas.transform;
            // The screen-space canvas transform can still reflect the previous camera pose in LateUpdate.
            var viewport = camera.WorldToViewportPoint(point);
            bool seen = viewport.z > 0 && viewport.x is >= 0 and <= 1 && viewport.y is >= 0 and <= 1;
            var pos = Rect.NormalizedToPoint(root.rect, viewport);
            var turn = Quaternion.Euler(0, 0, 45);
            if (seen) pos += Vector2.up * 12;
            else
            {
                // Out of view: an arrow around the crosshair says which way to turn.
                var local = camera.transform.InverseTransformPoint(point);
                var way = new Vector2(local.x, local.z < 0 ? 0 : local.y);
                way = way.sqrMagnitude < .0001f ? Vector2.right : way.normalized;
                pos = Vector2.Scale(way, new Vector2(270, 190));
                turn = Quaternion.Euler(0, 0, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg);
            }
            pin.enabled = true;
            pin.sprite = seen ? null : arrow;
            pin.rectTransform.sizeDelta = Vector2.one * (seen ? 14 : 26);
            pin.rectTransform.localRotation = turn;
            pin.rectTransform.anchoredPosition = pos;
            instruction.enabled = true;
            instruction.text = $"<color=#FFDA85>{Vector3.Distance(player.transform.position, point):0} m</color>";
            instruction.rectTransform.anchoredPosition = pos + Vector2.up * (pos.y > root.rect.height * .5f - 60 ? -28 : 26);
        }

        private static Sprite CreateArrowSprite(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            float middle = (size - 1) * .5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01((size - 2 - x) * .5f - Mathf.Abs(y - middle)));
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f, 100f);
        }

        private Text CreateText(Transform parent, string name, string content, int size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = HandwritingFont.Shared;
            text.fontSize = size;
            text.color = color;
            text.text = content;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.alignment = TextAnchor.UpperLeft;
            return text;
        }

        private Sprite CreateBoxSprite(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    bool border = x < 2 || y < 2 || x >= size - 2 || y >= size - 2;
                    pixels[y * size + x] = new Color(1, 1, 1, border ? 1f : 0f);
                }
            texture.SetPixels(pixels);
            texture.Apply();
            texture.filterMode = FilterMode.Bilinear;
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f);
        }

        private Sprite CreateCheckSprite(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color(1, 1, 1, 0);
            void Dot(float x, float y)
            {
                for (int oy = -1; oy <= 1; oy++)
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        int px = Mathf.RoundToInt(x) + ox;
                        int py = Mathf.RoundToInt(y) + oy;
                        if (px < 0 || py < 0 || px >= size || py >= size) continue;
                        pixels[py * size + px] = new Color(1, 1, 1, 1);
                    }
            }
            void Segment(Vector2 a, Vector2 b)
            {
                int steps = Mathf.CeilToInt(Vector2.Distance(a, b) * 2f);
                for (int i = 0; i <= steps; i++) Dot(Mathf.Lerp(a.x, b.x, i / (float)steps), Mathf.Lerp(a.y, b.y, i / (float)steps));
            }
            Segment(new Vector2(3, 9), new Vector2(8, 4));
            Segment(new Vector2(8, 4), new Vector2(17, 15));
            texture.SetPixels(pixels);
            texture.Apply();
            texture.filterMode = FilterMode.Bilinear;
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f);
        }

        private void Update()
        {
            if (Canvas == null) return;
            if (Hud.World != null && Canvas.worldCamera != Hud.World.Camera.Output) Canvas.worldCamera = Hud.World.Camera.Output;
            AdvanceAnimations(Mathf.Min(Time.unscaledDeltaTime, .05f));
            Refresh();
        }

        public void Refresh()
        {
            if (PanelRect == null) return;
            if (Manager == null) Manager = FindFirstObjectByType<PalaceTaskManager>();
            if (Manager == null) return;
            var assignment = Manager.LocalAssignment;
            if (assignment == null)
            {
                ClearRows();
                return;
            }
            if (assignment.RoundSerial != DisplayedRoundSerial || assignment.PlayerId != DisplayedPlayerId || !Matches(assignment))
                BuildRows(assignment);
            for (int i=0;i<rows.Count;i++)
            {
                var row=rows[i];
                if(row.Runtime.TaskId!="WG-01")continue;
                int count=0;
                foreach(var id in row.Runtime.Definition.TargetObjectIds)
                    if(Manager.TryRead(id,"Watered",out var value) && value>=1)count++;
                row.NameText.text=$"{i+1}  {row.Runtime.Definition.TaskName}  {count}/3";
            }
            SyncRows();
        }

        private bool Matches(PalaceTaskAssignment assignment)
        {
            if (rows.Count != assignment.Tasks.Length) return false;
            for (int i = 0; i < rows.Count; i++)
                if (assignment.Tasks[i] == null || rows[i].Runtime != assignment.Tasks[i]) return false;
            return true;
        }

        private void ClearRows()
        {
            selected = null;
            dismissed = false;
            foreach (var row in rows)
                if (row.Root != null) Destroy(row.Root);
            rows.Clear();
            DisplayedRoundSerial = 0;
            DisplayedPlayerId = 0;
        }

        public void Rebuild()
        {
            if (Manager == null) Manager = FindFirstObjectByType<PalaceTaskManager>();
            var assignment = Manager != null ? Manager.LocalAssignment : null;
            if (assignment == null)
            {
                ClearRows();
                return;
            }
            BuildRows(assignment);
            SyncRows();
        }

        private void BuildRows(PalaceTaskAssignment assignment)
        {
            if (selected != null && !assignment.Tasks.Contains(selected)) { selected = null; dismissed = false; }
            foreach (var row in rows)
                if (row.Root != null) Destroy(row.Root);
            rows.Clear();
            DisplayedRoundSerial = assignment.RoundSerial;
            DisplayedPlayerId = assignment.PlayerId;
            for (int i = 0; i < assignment.Tasks.Length; i++)
            {
                var runtime = assignment.Tasks[i];
                if (runtime == null || runtime.Definition == null) continue;
                var row = CreateRow(runtime, i);
                rows.Add(row);
            }
        }

        private PalaceTaskRow CreateRow(PalaceTaskRuntime runtime, int index)
        {
            var definition = runtime.Definition;
            var rowObject = new GameObject("Task " + definition.TaskId, typeof(RectTransform));
            rowObject.transform.SetParent(PanelRect, false);
            var rowRect = rowObject.GetComponent<RectTransform>();
            rowRect.anchorMin = rowRect.anchorMax = new Vector2(0, 1);
            rowRect.pivot = new Vector2(0, 1);
            rowRect.anchoredPosition = new Vector2(0, -(RowStartY + index * RowHeight));
            rowRect.sizeDelta = new Vector2(PanelWidth, RowHeight);

            var row = new PalaceTaskRow
            {
                Runtime = runtime,
                TaskId = definition.TaskId,
                TaskName = definition.TaskName,
                TaskArea = definition.Area,
                Root = rowObject
            };

            var boxObject = new GameObject("Checkbox", typeof(RectTransform));
            boxObject.transform.SetParent(rowObject.transform, false);
            var boxRect = boxObject.GetComponent<RectTransform>();
            boxRect.anchorMin = boxRect.anchorMax = new Vector2(0, 1);
            boxRect.pivot = new Vector2(0, 1);
            boxRect.anchoredPosition = new Vector2(14f, -5f);
            boxRect.sizeDelta = new Vector2(18f, 18f);
            row.BoxImage = boxObject.AddComponent<Image>();
            row.BoxImage.sprite = boxSprite;
            row.BoxImage.color = boxColor;
            row.BoxImage.raycastTarget = false;

            var checkObject = new GameObject("Check", typeof(RectTransform));
            checkObject.transform.SetParent(rowObject.transform, false);
            var checkRect = checkObject.GetComponent<RectTransform>();
            checkRect.anchorMin = checkRect.anchorMax = new Vector2(0, 1);
            checkRect.pivot = new Vector2(0, 1);
            checkRect.anchoredPosition = new Vector2(14f, -5f);
            checkRect.sizeDelta = new Vector2(18f, 18f);
            row.CheckImage = checkObject.AddComponent<Image>();
            row.CheckImage.sprite = checkSprite;
            row.CheckImage.color = new Color(checkColor.r, checkColor.g, checkColor.b, 0f);
            row.CheckImage.enabled = false;
            row.CheckImage.raycastTarget = false;

            row.NameText = CreateText(rowObject.transform, "Name", $"{index + 1}  {definition.TaskName}", 18, lineColor);
            Click(row.NameText, () => SelectRow(index));
            row.NameRect = row.NameText.rectTransform;
            row.NameRect.anchorMin = row.NameRect.anchorMax = new Vector2(0, 1);
            row.NameRect.pivot = new Vector2(0, 1);
            row.NameRect.anchoredPosition = new Vector2(44f, -2f);
            row.NameRect.sizeDelta = new Vector2(260f, 22f);
            row.AreaText = CreateText(rowObject.transform, "Area", definition.Area, 12, boxColor);
            var areaRect = row.AreaText.rectTransform;
            areaRect.anchorMin = areaRect.anchorMax = new Vector2(0, 1);
            areaRect.pivot = new Vector2(0, 1);
            areaRect.anchoredPosition = new Vector2(44f, -20f);
            areaRect.sizeDelta = new Vector2(260f, 16f);

            row.Reward = new GameObject("Reward", typeof(RectTransform)).AddComponent<RawImage>();
            row.Reward.transform.SetParent(rowObject.transform, false);
            row.Reward.raycastTarget = false;
            var prize = row.Reward.rectTransform;
            prize.anchorMin = prize.anchorMax = prize.pivot = Vector2.up;
            prize.anchoredPosition = new Vector2(262, 0);
            prize.sizeDelta = new Vector2(38, 38);
            row.Reward.enabled = false;
            row.Bell = new GameObject("Bell", typeof(RectTransform)).AddComponent<Image>();
            row.Bell.transform.SetParent(rowObject.transform, false);
            row.Bell.sprite = ItemIcons.Glyph("bell");
            row.Bell.raycastTarget = false;
            var bell = row.Bell.rectTransform;
            bell.anchorMin = bell.anchorMax = Vector2.up;
            bell.pivot = new Vector2(.5f, .9f);
            bell.anchoredPosition = new Vector2(247, -5);
            bell.sizeDelta = new Vector2(27, 27);
            row.Bell.enabled = false;

            var lineObject = new GameObject("Strikethrough", typeof(RectTransform));
            lineObject.transform.SetParent(rowObject.transform, false);
            row.StrikeRect = lineObject.GetComponent<RectTransform>();
            row.StrikeRect.anchorMin = row.StrikeRect.anchorMax = new Vector2(0, 1);
            row.StrikeRect.pivot = new Vector2(0, .5f);
            row.StrikeRect.anchoredPosition = new Vector2(44f, -13f);
            row.StrikeRect.sizeDelta = new Vector2(0f, 2f);
            row.StrikeImage = lineObject.AddComponent<Image>();
            row.StrikeImage.color = lineColor;
            row.StrikeImage.enabled = false;
            row.StrikeImage.raycastTarget = false;

            float preferred = 0f;
            if (row.NameText != null)
            {
                preferred = row.NameText.preferredWidth;
                if (preferred <= 0f || float.IsNaN(preferred)) preferred = 160f;
            }
            row.StrikeTargetWidth = Mathf.Clamp(preferred, 12f, 252f);
            return row;
        }

        private void SyncRows()
        {
            foreach (var row in rows)
            {
                var runtime = row.Runtime;
                if (runtime == null) continue;
                if (!runtime.Completed)
                {
                    if (row.SyncedCompleted || row.Checked || row.StrikethroughProgress > 0f)
                    {
                        row.Completed = false;
                        row.Checked = false;
                        row.Animating = false;
                        row.SyncedCompleted = false;
                        row.StrikethroughProgress = 0f;
                        row.StrikeImage.enabled = false;
                        row.StrikeRect.sizeDelta = new Vector2(0f, 2f);
                        row.CheckImage.enabled = false;
                        row.CheckImage.color = new Color(checkColor.r, checkColor.g, checkColor.b, 0f);
                    }
                    continue;
                }
                row.Completed = true;
                if (row.SyncedCompleted) continue;
                row.SyncedCompleted = true;
                if (runtime.CompletionAnimationPlayed)
                {
                    ShowFinal(row);
                }
                else
                {
                    BeginCompletionAnimation(row);
                }
            }
        }

        private void BeginCompletionAnimation(PalaceTaskRow row)
        {
            if (row.Runtime != null)
            {
                row.Runtime.CompletionAnimationPlayed = true;
                row.Runtime.CompletionAnimationPlays++;
            }
            row.Checked = true;
            row.Animating = true;
            row.Elapsed = 0f;
            row.StrikethroughProgress = 0f;
            row.StrikeImage.enabled = true;
            row.StrikeRect.sizeDelta = new Vector2(0f, 2f);
            row.CheckImage.enabled = true;
            row.CheckImage.color = new Color(checkColor.r, checkColor.g, checkColor.b, 0f);
            row.CheckImage.rectTransform.localScale = Vector3.one * .75f;
        }

        private void ShowFinal(PalaceTaskRow row)
        {
            row.Completed = true;
            row.Checked = true;
            row.Animating = false;
            row.StrikethroughProgress = 1f;
            row.StrikeImage.enabled = true;
            row.StrikeRect.sizeDelta = new Vector2(row.StrikeTargetWidth, 2f);
            row.CheckImage.enabled = true;
            row.CheckImage.color = checkColor;
            row.CheckImage.rectTransform.localScale = Vector3.one;
        }

        public void AdvanceAnimations(float seconds)
        {
            if (seconds <= 0f) return;
            foreach (var row in rows)
            {
                if (!row.Animating) continue;
                row.Elapsed += seconds;
                float line = Mathf.Clamp01(row.Elapsed / LineDuration);
                float eased = 1f - Mathf.Pow(1f - line, 3f);
                row.StrikethroughProgress = eased;
                row.StrikeRect.sizeDelta = new Vector2(row.StrikeTargetWidth * eased, 2f);
                float tick = Mathf.Clamp01(row.Elapsed / CheckDuration);
                row.CheckImage.color = new Color(checkColor.r, checkColor.g, checkColor.b, tick);
                row.CheckImage.rectTransform.localScale = Vector3.one * Mathf.Lerp(.75f, 1f, tick);
                if (line >= 1f)
                {
                    row.Animating = false;
                    row.StrikethroughProgress = 1f;
                    row.StrikeRect.sizeDelta = new Vector2(row.StrikeTargetWidth, 2f);
                    row.CheckImage.color = checkColor;
                    row.CheckImage.rectTransform.localScale = Vector3.one;
                }
            }
        }

        private void OnDestroy()
        {
            if (paper != null) { Destroy(paper.texture); Destroy(paper); }
            if (arrow != null) { Destroy(arrow.texture); Destroy(arrow); }
            if (boxSprite != null)
            {
                if (boxSprite.texture != null) Destroy(boxSprite.texture);
                Destroy(boxSprite);
            }
            if (checkSprite != null)
            {
                if (checkSprite.texture != null) Destroy(checkSprite.texture);
                Destroy(checkSprite);
            }
        }
    }
}
