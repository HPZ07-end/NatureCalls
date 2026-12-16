using NatureCalls.Core;
using UnityEngine;
using UnityEngine.UI;

namespace NatureCalls.UI
{
    /// <summary>Read-only right-hand projection. Empty cells remain visible between portions.</summary>
    public sealed class IntestineGauge : MaskableGraphic
    {
        public float Fill { get; private set; }
        public StoolKind Kind { get; private set; }
        public float Alarm { get; private set; }
        private BowelState state;

        public static readonly Color Wall = new(.95f, .66f, .64f, 1f);
        public static readonly Color WallEdge = new(.42f, .16f, .18f, .95f);
        public static readonly Color Lumen = new(.25f, .10f, .12f, .85f);
        public static readonly Color SoftColor = new(.52f, .33f, .15f, 1f);
        public static readonly Color HardColor = new(.33f, .20f, .09f, 1f);
        public static readonly Color HardShine = new(.58f, .40f, .22f, 1f);
        public static readonly Color LooseColor = new(.78f, .60f, .27f, .95f);
        public static readonly Color AlarmColor = new(.95f, .15f, .12f, 1f);

        private static Texture2D disc;
        public override Texture mainTexture => Disc();

        private static Texture2D Disc()
        {
            if (disc != null) return disc;
            const int n = 32; disc = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    disc.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(n / 2f - new Vector2(x - n / 2f + .5f, y - n / 2f + .5f).magnitude)));
            disc.Apply();
            return disc;
        }

        private void Update()
        {
            if (Alarm > 0 || Kind == StoolKind.Loose && Fill > 0) SetVerticesDirty();
        }

        public void Set(BowelState next, StoolKind kind)
        {
            if (next.Cells == state.Cells && next.WaveTicks == state.WaveTicks &&
                next.Urge == state.Urge && next.Pain == state.Pain && Kind == kind) return;
            state = next;
            Kind = kind;
            Alarm = next.Pain ? 1 : next.Urge / (next.Urge + 100f);
            int count = 0;
            for (ulong cells = next.Cells; cells != 0; cells &= cells - 1) count++;
            Fill = count / (float)Bowel.Capacity;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = GetPixelAdjustedRect();
            float time = Time.unscaledTime;
            float pulse = Mathf.Sin(time * (4 + 9 * Alarm)) * Alarm;
            Color edge = Color.Lerp(WallEdge, AlarmColor, Alarm * (.8f + .2f * pulse));
            Color contents = Kind == StoolKind.Hard ? HardColor : Kind == StoolKind.Loose ? LooseColor : SoftColor;
            // Four passes keep the edges behind the lumen and prevent neighbouring samples obscuring the fill.
            const int samples = Bowel.Capacity * 4;
            for (int layer = 0; layer < 4; layer++)
            for (int i = 0; i < samples; i++)
            {
                float y = (i + .5f) / samples;
                bool occupied = state.Occupied(i / 4);
                if (layer == 3 && !occupied) continue;
                float x = rect.center.x + rect.width * .21f * Mathf.Sin(y * 37.7f) * Mathf.Sin(y * Mathf.PI);
                float delta = y - (1 - state.WaveTicks / (float)Bowel.WaveDuration);
                float squeeze = state.Contracting ? Mathf.Max(0, 1 - Mathf.Abs(delta) * 9) : 0;
                float r = (occupied ? 15 : 10) - squeeze * 3 + pulse * 2;
                if (occupied && Kind == StoolKind.Loose) r += Mathf.Sin(time * 6 - y * 48);
                var point = new Vector2(x, Mathf.Lerp(rect.yMax - 18, rect.yMin + 18, y));
                if (layer == 0) Disc(vh, point, r + 2, edge);
                else if (layer == 1) Disc(vh, point, r, Wall);
                else if (layer == 2) Disc(vh, point, r - 4, Lumen);
                else
                {
                    // Flatten each sample vertically so a one-cell air gap cannot disappear.
                    Disc(vh, point, r - 5, contents, 1.7f);
                }
            }
        }

        private void Disc(VertexHelper vh, Vector2 centre, float radius, Color tint, float height = 0)
        {
            if (height <= 0) height = radius;
            int start = vh.currentVertCount;
            Color32 c = tint * color;
            vh.AddVert(new Vector3(centre.x - radius, centre.y - height), c, new Vector2(0, 0));
            vh.AddVert(new Vector3(centre.x - radius, centre.y + height), c, new Vector2(0, 1));
            vh.AddVert(new Vector3(centre.x + radius, centre.y + height), c, new Vector2(1, 1));
            vh.AddVert(new Vector3(centre.x + radius, centre.y - height), c, new Vector2(1, 0));
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start + 2, start + 3, start);
        }
    }
}
