using System;
using UnityEngine;
using UnityEngine.UI;

namespace NatureCalls.UI
{
    /// <summary>The pieces every map's round HUD is made of, so that two maps differ in skin and not in layout.</summary>
    internal static class HudKit
    {
        internal static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var t = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            t.SetParent(parent, false);
            t.anchorMin = t.anchorMax = anchor;
            t.pivot = pivot;
            t.anchoredPosition = position;
            t.sizeDelta = size;
            return t;
        }

        internal static Image Image(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        internal static Text Label(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size, int fontSize, Color color)
        {
            var label = Rect(parent, name, anchor, pivot, position, size).gameObject.AddComponent<Text>();
            label.font = HandwritingFont.Shared;
            label.fontSize = fontSize;
            label.color = color;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>The paper of the journal, nine-sliced.</summary>
        internal static Sprite Paper()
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

        /// <summary>A soft white disc for markers on a map.</summary>
        internal static Sprite Dot()
        {
            var tex = new Texture2D(24, 24, TextureFormat.RGBA32, false);
            var pixels = new Color[24 * 24];
            for (int y = 0; y < 24; y++)
                for (int x = 0; x < 24; x++)
                    pixels[y * 24 + x] = new Color(1, 1, 1, Mathf.Clamp01((11.5f - Vector2.Distance(new Vector2(x, y), Vector2.one * 11.5f)) * 2));
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 24, 24), Vector2.one * .5f);
        }

        internal static Sprite Arrow(int size)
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

        internal static void Release(Sprite sprite)
        {
            if (!sprite) return;
            UnityEngine.Object.Destroy(sprite.texture);
            UnityEngine.Object.Destroy(sprite);
        }
    }

    /// <summary>The round clock at the top: the ring fills over the round, and each bell is a mark on it.</summary>
    internal sealed class RoundDial
    {
        const float Size = 104;
        internal readonly RectTransform Root;
        internal readonly Image[] Notches;
        internal readonly Text Timer;
        readonly Image passed;

        /// <param name="bells">Where the bells ring, as fractions of the round.</param>
        internal RoundDial(Transform parent, HudTheme theme, float[] bells)
        {
            Root = HudKit.Rect(parent, "Clock", new Vector2(.5f, 1), Vector2.one * .5f, new Vector2(0, -Size * .5f - 6), Vector2.one * Size);
            Image Ring(string name, string glyph, float size, Color color)
            {
                var image = HudKit.Image(HudKit.Rect(Root, name, Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, Vector2.one * size), color);
                image.sprite = ItemIcons.Glyph(glyph);
                return image;
            }
            Ring("Face", "disc", Size, new Color(theme.Ink.r, theme.Ink.g, theme.Ink.b, .9f));
            Ring("Track", "ring", Size * 1.05f, new Color(1, .95f, .85f, .22f));
            passed = Ring("Passed", "ring", Size * 1.05f, theme.Accent);
            passed.type = Image.Type.Filled;
            passed.fillMethod = Image.FillMethod.Radial360;
            passed.fillOrigin = (int)Image.Origin360.Top;
            Notches = new Image[bells.Length];
            for (int i = 0; i < bells.Length; i++)
            {
                float angle = bells[i] * 2 * Mathf.PI;
                Notches[i] = Ring("Bell " + (i + 1), "bell", 27, Color.white);
                Notches[i].rectTransform.anchoredPosition = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * Size * .435f;
            }
            Timer = HudKit.Label(Root, "Timer", Vector2.one * .5f, Vector2.one * .5f, Vector2.zero, new Vector2(240, 40), 24, theme.Paper);
            Timer.alignment = TextAnchor.MiddleCenter;
        }

        internal void Show(float remaining, float progress)
        {
            Timer.text = Core.RoundClock.Format(remaining);
            passed.fillAmount = progress;
        }

        /// <summary>Rung bells fade, the next one is larger, and it swings redder the more it hurries.</summary>
        internal void ShowBell(int i, bool rung, bool next, bool mine, float hurry)
        {
            Notches[i].color = rung ? new Color(1, 1, 1, .35f) : next && mine ? Color.Lerp(Color.white, new Color(1, .42f, .3f), .45f + .55f * hurry) : Color.white;
            Notches[i].transform.localScale = Vector3.one * (next ? 1.25f + hurry * .3f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 9)) : 1);
            Notches[i].transform.localRotation = Quaternion.Euler(0, 0, next ? hurry * 22 * Mathf.Sin(Time.unscaledTime * 24) : 0);
        }
    }

    /// <summary>The ranking at the end of a round, with the way back to the dressing room.</summary>
    internal sealed class ResultCard
    {
        internal readonly GameObject Root;
        readonly Text reason, discoveries;
        readonly Button button;

        internal ResultCard(Transform parent, HudTheme theme, Action back)
        {
            var stretch = HudKit.Rect(parent, "Round result", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            Root = stretch.gameObject;
            stretch.anchorMax = Vector2.one;
            stretch.offsetMin = stretch.offsetMax = Vector2.zero;
            HudKit.Image(stretch, new Color(.015f, .025f, .04f, .93f));
            var middle = Vector2.one * .5f;
            var card = HudKit.Rect(stretch, "Result card", middle, middle, Vector2.zero, new Vector2(520, 316));
            theme.Frame(HudKit.Image(card, Color.white));
            var title = HudKit.Label(card, "Title", middle, middle, new Vector2(0, 112), new Vector2(460, 60), 38, theme.Paper);
            title.alignment = TextAnchor.MiddleCenter;
            title.text = "个人剩余面积排名";
            reason = HudKit.Label(card, "Reason", middle, middle, new Vector2(0, 4), new Vector2(460, 142), 22, theme.Paper);
            reason.alignment = TextAnchor.MiddleCenter;
            discoveries = HudKit.Label(stretch, "New discoveries", middle, middle, new Vector2(0,-205), new Vector2(720,82), 19, theme.Paper);
            discoveries.alignment = TextAnchor.MiddleCenter;
            discoveries.resizeTextForBestFit = true;
            discoveries.resizeTextMinSize = 13;
            discoveries.resizeTextMaxSize = 19;
            var rect = HudKit.Rect(card, "Return", middle, middle, new Vector2(0, -112), new Vector2(220, 42));
            var face = HudKit.Image(rect, Color.white);
            theme.Frame(face);
            face.raycastTarget = true;
            button = rect.gameObject.AddComponent<Button>();
            button.onClick.AddListener(() =>
            {
                if (!button.interactable) return;
                button.interactable = false;
                back();
            });
            var caption = HudKit.Label(rect, "Caption", middle, middle, Vector2.zero, new Vector2(220, 42), 20, theme.Paper);
            caption.text = "返回准备房";
            caption.alignment = TextAnchor.MiddleCenter;
            Root.SetActive(false);
        }

        internal void Show(bool ended)
        {
            Root.SetActive(ended);
            if (!ended) return;
            reason.text = Map.Standings.Summary(showColors: true);
            var list = Archive.ArchiveTracker.Current?.Discoveries;
            discoveries.text = string.IsNullOrEmpty(list) ? "" : "本局新发现   /   " + list;
            if (UnityEngine.InputSystem.Keyboard.current?.enterKey.wasPressedThisFrame == true) button.onClick.Invoke();
        }
    }

    /// <summary>Marks a place in the world: a dot on it, or an arrow around the crosshair when it is out of view.</summary>
    internal sealed class HudPin
    {
        readonly RectTransform root;
        readonly Image pin;
        readonly Text distance;
        readonly Sprite arrow;
        internal bool Visible => pin.enabled;

        internal HudPin(Transform canvas)
        {
            root = (RectTransform)canvas;
            var middle = Vector2.one * .5f;
            pin = HudKit.Image(HudKit.Rect(canvas, "Task destination", middle, middle, Vector2.zero, new Vector2(9, 9)), new Color(1, .82f, .35f));
            pin.gameObject.AddComponent<Outline>().effectColor = Color.black;
            arrow = HudKit.Arrow(32);
            distance = HudKit.Label(canvas, "Task instruction", middle, middle, Vector2.zero, new Vector2(90, 30), 21, Color.white);
            distance.alignment = TextAnchor.MiddleCenter;
            distance.horizontalOverflow = HorizontalWrapMode.Overflow;
            distance.gameObject.AddComponent<Outline>().effectColor = Color.black;
            Hide();
        }

        internal void Hide() => pin.enabled = distance.enabled = false;

        internal void Show(UnityEngine.Camera camera, Vector3 point, Vector3 from)
        {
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
            distance.enabled = true;
            distance.text = $"<color=#FFDA85>{Vector3.Distance(from, point):0} m</color>";
            var caption = pos + Vector2.up * (pos.y > root.rect.height * .5f - 60 ? -28 : 26);
            // Keep the target itself accurate when looking down. Only lift the distance.
            if (Mathf.Abs(caption.x) < 235)
                caption.y = Mathf.Max(caption.y, root.rect.yMin + HandBar.Top + 76);
            distance.rectTransform.anchoredPosition = caption;
        }

        internal void Release() => HudKit.Release(arrow);
    }
}
