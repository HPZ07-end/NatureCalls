using System.Collections.Generic;
using System.Linq;
using NatureCalls.Core;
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

        private readonly List<PalaceTaskRow> rows = new List<PalaceTaskRow>();
        private Text header;
        private Sprite boxSprite;
        private Sprite checkSprite;
        private Color boxColor = new Color(.88f, .83f, .70f, .95f);
        private Color checkColor = new Color(1f, .82f, .35f, 1f);
        private Color lineColor = new Color(.96f, .94f, .85f, .92f);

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
            Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            Canvas.worldCamera = Hud.World != null ? Hud.World.Camera.Output : null;
            Canvas.planeDistance = .5f;
            Canvas.sortingOrder = 151;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .5f;

            var panel = new GameObject("Task panel", typeof(RectTransform));
            panel.transform.SetParent(canvasObject.transform, false);
            PanelRect = panel.GetComponent<RectTransform>();
            PanelRect.anchorMin = PanelRect.anchorMax = new Vector2(0, 1);
            PanelRect.pivot = new Vector2(0, 1);
            PanelRect.anchoredPosition = new Vector2(12f, -12f);
            PanelRect.sizeDelta = new Vector2(PanelWidth, PanelHeight);
            var background = panel.AddComponent<Image>();
            background.color = new Color(.07f, .09f, .13f, .82f);
            background.raycastTarget = false;

            boxSprite = CreateBoxSprite(20);
            checkSprite = CreateCheckSprite(20);

            header = CreateText(panel.transform, "Header", "PALACE DUTIES", 16, new Color(.96f, .94f, .85f));
            var headerRect = header.rectTransform;
            headerRect.anchorMin = headerRect.anchorMax = new Vector2(0, 1);
            headerRect.pivot = new Vector2(0, 1);
            headerRect.anchoredPosition = new Vector2(16f, -8f);
            headerRect.sizeDelta = new Vector2(PanelWidth - 32f, 24f);
            header.alignment = TextAnchor.MiddleLeft;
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

            row.NameText = CreateText(rowObject.transform, "Name", definition.TaskName, 18, new Color(.96f, .94f, .85f));
            row.NameRect = row.NameText.rectTransform;
            row.NameRect.anchorMin = row.NameRect.anchorMax = new Vector2(0, 1);
            row.NameRect.pivot = new Vector2(0, 1);
            row.NameRect.anchoredPosition = new Vector2(44f, -2f);
            row.NameRect.sizeDelta = new Vector2(260f, 22f);
            row.AreaText = CreateText(rowObject.transform, "Area", definition.Area, 12, new Color(.72f, .72f, .68f));
            var areaRect = row.AreaText.rectTransform;
            areaRect.anchorMin = areaRect.anchorMax = new Vector2(0, 1);
            areaRect.pivot = new Vector2(0, 1);
            areaRect.anchoredPosition = new Vector2(44f, -20f);
            areaRect.sizeDelta = new Vector2(260f, 16f);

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
