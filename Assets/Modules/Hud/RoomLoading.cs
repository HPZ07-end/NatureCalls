using NatureCalls.Map;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NatureCalls.UI
{
    /// <summary>
    /// The way into a map: looking down into the toilet from the lobby. The bowl fills with the real loading progress
    /// and flushes once the local player can move. Solo play only passes through it; online it also shows who is awaited.
    /// </summary>
    internal sealed class RoomLoading : MonoBehaviour
    {
        internal static RoomLoading Current { get; private set; }
        internal const float FlushSeconds = .45f, Timeout = 35;
        private const float PatienceSeconds = 4;
        private static readonly Color Floor = new(.37f, .34f, .28f), Grout = new(.20f, .28f, .25f),
            Porcelain = new(.89f, .84f, .72f), Shade = new(.62f, .57f, .47f), Basin = new(.76f, .71f, .60f),
            Water = new(.13f, .27f, .27f), Foam = new(.72f, .90f, .88f), Lettering = new(.86f, .95f, .93f);

        private AsyncOperation operation;
        private RectTransform water, swirl;
        private CanvasGroup group;
        private Text percent, status;
        private Texture2D discTexture, swirlTexture;
        private Sprite disc, spiral;
        private float started, flushed = -1, level;
        private int source;

        /// <summary>How full the bowl is drawn, 0 to 1.</summary>
        internal float Level => level;
        internal string Status => status.text;

        internal static void Show()
        {
            if (Current != null) return;
            var root = new GameObject("Room loading", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            DontDestroyOnLoad(root);
            Current = root.AddComponent<RoomLoading>();
            Current.Build();
        }

        internal void Load(string path)
        {
            if (operation == null) operation = SceneManager.LoadSceneAsync(path);
        }

        private void Build()
        {
            started = Time.unscaledTime;
            source = SceneManager.GetActiveScene().handle;
            group = GetComponent<CanvasGroup>();
            var canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            disc = Paint(256, out discTexture, (r, _) => Mathf.Clamp01((1 - r) * 128));
            // Three arms winding into the drain, brightest halfway out.
            spiral = Paint(256, out swirlTexture, (r, angle) =>
                r >= 1 ? 0 : Mathf.Pow(.5f + .5f * Mathf.Cos(3 * angle + 9 * Mathf.Sqrt(r)), 5) * Mathf.Sin(Mathf.PI * r));

            Shape(transform, 0, 0, 5000, 3000, Floor, null);
            Shape(transform, 0, -215, 5000, 10, Grout, null);
            Shape(transform, 118, -1215, 10, 2000, Grout, null);
            Shape(transform, 0, 330, 470, 260, Porcelain, null);
            Shape(transform, 0, 196, 470, 8, Shade, null);
            foreach (int side in new[] { -1, 1 }) Shape(transform, side * 178, 168, 52, 48, Shade, null);
            Shape(transform, 0, -46, 500, 600, Shade, disc);
            Shape(transform, 0, -40, 490, 588, Porcelain, disc);
            Shape(transform, 0, -40, 388, 476, Shade, disc);
            Shape(transform, 0, -44, 376, 462, Basin, disc);
            Shape(transform, 0, -40, 54, 66, Water * .55f + Color.black * .45f, disc);
            // The oval sits on this parent, so the spiral keeps the bowl's outline while it turns.
            water = Shape(transform, 0, -40, 372, 372, Water, disc);
            swirl = Shape(water, 0, 0, 0, 0, new Color(Foam.r, Foam.g, Foam.b, .30f), spiral);
            swirl.anchorMin = Vector2.zero;
            swirl.anchorMax = Vector2.one;
            percent = Label(-30, 58);
            status = Label(-40, 28);
            Draw(0);
        }

        private static Sprite Paint(int size, out Texture2D texture, System.Func<float, float, float> alpha)
        {
            texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + .5f) / size * 2 - 1, dy = (y + .5f) / size * 2 - 1;
                pixels[y * size + x] = new Color32(255, 255, 255,
                    (byte)(255 * Mathf.Clamp01(alpha(Mathf.Sqrt(dx * dx + dy * dy), Mathf.Atan2(dy, dx)))));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f);
        }

        private static RectTransform Shape(Transform parent, float x, float y, float w, float h, Color color, Sprite sprite)
        {
            var image = new GameObject("Bowl", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.raycastTarget = false;
            image.sprite = sprite;
            image.color = color;
            image.rectTransform.sizeDelta = new Vector2(w, h);
            image.rectTransform.anchoredPosition = new Vector2(x, y);
            return image.rectTransform;
        }

        private Text Label(float y, int size)
        {
            var label = new GameObject("Caption", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(transform, false);
            label.raycastTarget = false;
            label.rectTransform.sizeDelta = new Vector2(320, size * 1.6f);
            label.rectTransform.anchoredPosition = Vector2.up * y;
            label.font = HandwritingFont.Shared;
            label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Lettering;
            var shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectDistance = new Vector2(2, -3);
            shadow.effectColor = new Color(.01f, .10f, .12f, .7f);
            return label;
        }

        private void Draw(float drained)
        {
            float width = Mathf.Lerp(.46f, 1, level) * (1 - drained);
            water.localScale = new Vector3(width, width * 1.23f, 1);
            swirl.localRotation = Quaternion.Euler(0, 0, -(Time.unscaledTime - started) * 70 - 540 * drained * drained);
            percent.color = status.color = new Color(Lettering.r, Lettering.g, Lettering.b, 1 - Mathf.Clamp01(drained * 3));
            group.alpha = 1 - Mathf.InverseLerp(.55f, 1, drained);
        }

        private void Update()
        {
            float elapsed = Time.unscaledTime - started;
            var scene = SceneManager.GetActiveScene();
            if (elapsed > Timeout || (operation == null && scene.handle != source) ||
                (operation != null && operation.isDone && scene.path == Match.DressingRoomScenePath))
            {
                Destroy(gameObject);
                return;
            }
            bool loaded = operation != null && operation.isDone;
            bool ready = loaded && Hud.World != null && Hud.World.Camera != null && Hud.World.Camera.Target != null && Hud.World.Camera.Target.Controlled;
            if (ready && flushed < 0) flushed = Time.unscaledTime;
            float progress = ready ? 1 : operation == null ? 0 : loaded ? .95f : operation.progress;
            level = ready ? 1 : Mathf.MoveTowards(level, progress, Mathf.Min(.05f, Time.unscaledDeltaTime) * 2.5f);
            percent.text = operation == null ? "" : $"{Mathf.RoundToInt(level * 100)}%";
            string phase = ready ? "" : operation == null ? "等待队友" : loaded && Match.Mode == MatchMode.Networked ? "等待玩家就绪" : "";
            // Only a slow connection or disk needs a clock.
            if (!ready && elapsed > PatienceSeconds) phase += (phase.Length > 0 ? " · " : "") + $"{elapsed:0} 秒";
            status.text = phase;
            status.rectTransform.anchoredPosition = Vector2.up * (operation == null ? -40 : -88);
            float drained = flushed < 0 ? 0 : Mathf.Clamp01((Time.unscaledTime - flushed) / FlushSeconds);
            Draw(drained);
            if (drained >= 1) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            Destroy(disc);
            Destroy(spiral);
            Destroy(discTexture);
            Destroy(swirlTexture);
        }
    }
}
