using NatureCalls.Map;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NatureCalls.UI
{
    internal sealed class RoomLoading : MonoBehaviour
    {
        internal static RoomLoading Current { get; private set; }
        private AsyncOperation operation;
        private RectTransform fill;
        private Text status;
        private float started, loadStarted, finished;
        private int source;
        private Sprite bead;
        private Texture2D texture;

        internal static void Show()
        {
            if (Current != null) return;
            var root = new GameObject("Room loading", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            DontDestroyOnLoad(root);
            Current = root.AddComponent<RoomLoading>();
            Current.Build();
        }

        internal void Load(string path)
        {
            if (operation != null) return;
            loadStarted = Time.unscaledTime;
            operation = SceneManager.LoadSceneAsync(path);
        }

        private void Build()
        {
            started = Time.unscaledTime;
            source = SceneManager.GetActiveScene().handle;
            var canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float r = Vector2.Distance(new Vector2(x, y), Vector2.one * 31.5f);
                float light = .86f + (y-x)*.002f + .14f * Mathf.Cos(r * .08f);
                texture.SetPixel(x, y, new Color(light, light, light, Mathf.Clamp01(31.5f-r)));
            }
            texture.Apply();
            bead = Sprite.Create(texture, new Rect(0,0,64,64), Vector2.one*.5f);
            Shape(0,0,5000,3000,new Color(.05f,.44f,.69f),false);
            var cream = new Color(1,.94f,.78f);
            var gold = new Color(1,.76f,.22f);
            Shape(-415,210,120,120,gold);
            foreach (int x in new[] { -400, 365 })
                for (int i = -1; i <= 1; i++)
                    Shape(x+i*60, x < 0 ? 70 : 180, 115, i == 0 ? 104 : 68, cream);
            Shape(0,-670,2300,1100,new Color(.45f,.78f,.32f));
            Shape(300,-755,2000,1220,new Color(.24f,.66f,.38f));
            Label("如厕",65,142,cream);
            Label("NatureCalls",-54,64,gold);
            Shape(0,-231,660,24,new Color(.10f,.31f,.29f),false);
            fill = Shape(0,-231,648,14,gold,false);
            fill.pivot = new Vector2(0,.5f);
            fill.anchoredPosition = new Vector2(-324,-231);
            status = Label("",-188,24,cream);
        }

        private RectTransform Shape(float x, float y, float w, float h, Color color, bool round = true)
        {
            var image = new GameObject("Clay",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(transform,false);
            image.raycastTarget = false;
            if (round) image.sprite = bead;
            image.color = color;
            image.rectTransform.sizeDelta = new Vector2(w,h);
            image.rectTransform.anchoredPosition = new Vector2(x,y);
            return image.rectTransform;
        }

        private Text Label(string value, float y, int size, Color color)
        {
            var label = new GameObject("Caption",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(transform,false);
            label.rectTransform.sizeDelta = new Vector2(850,size*1.6f);
            label.rectTransform.anchoredPosition = Vector2.up*y;
            label.font = HandwritingFont.Shared;
            label.fontSize = size;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.text = value;
            label.color = color;
            var shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectDistance = new Vector2(2,-size*.055f);
            shadow.effectColor = new Color(.09f,.19f,.28f,.65f);
            return label;
        }

        private void Update()
        {
            float elapsed = Time.unscaledTime - started;
            var scene = SceneManager.GetActiveScene();
            if (elapsed > 35 || (operation == null && scene.handle != source) ||
                (operation != null && operation.isDone && scene.path == Match.DressingRoomScenePath))
            {
                Destroy(gameObject);
                return;
            }
            bool loaded = operation != null && operation.isDone;
            bool ready = loaded && Hud.World != null && Hud.World.Camera != null && Hud.World.Camera.Target != null && Hud.World.Camera.Target.Controlled;
            float progress = ready ? 1 : operation == null ? .05f : .1f + .84f * operation.progress;
            fill.localScale = new Vector3(progress,1,1);
            string phase = ready ? "已进入房间" : operation == null ? "等待队友" : loaded ? "等待玩家就绪" : "正在加载";
            string timing = $"已用 {elapsed:0.0} 秒";
            if (!loaded && operation != null && operation.progress > .05f && operation.progress < .9f)
                timing = $"加载约剩 {Mathf.CeilToInt((Time.unscaledTime - loadStarted) * (1 - operation.progress) / operation.progress)} 秒";
            status.text = $"{phase}   {progress:P0}   ·   {timing}";
            if (!ready) return;
            if (finished == 0) finished = Time.unscaledTime;
            if (Time.unscaledTime - finished > .25f) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            Destroy(bead);
            Destroy(texture);
        }
    }
}
