using System.Collections.Generic;
using UnityEngine;

namespace NatureCalls.Facility
{
    /// <summary>
    /// Lightweight camera-facing sprite wisps (the project ships without the Particle System module): odour waves and
    /// flies over messes, comfort sparkles and splash droplets. Each emitter draws all its puffs as one mesh, and a
    /// looping emitter rests while no camera sees it, so a floor full of messes stays cheap.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class Wisps : MonoBehaviour
    {
        public Material Material;
        public float Rate, Size = .3f, Radius = .15f, Rise = .3f, Life = 2.2f, Speed, Gravity;
        public Color Tint = Color.white;
        public bool Loop = true;
        public int Alive => alive;

        private const int MaxPuffs = 32;
        private struct Puff { public Vector3 Position, Velocity; public float Age, Life, Size; }
        private readonly List<Puff> puffs = new();
        private int alive;
        private float owed;
        private Mesh mesh;
        private MeshRenderer view;
        private Vector3[] corners = System.Array.Empty<Vector3>();
        private Color[] colors = System.Array.Empty<Color>();
        private static int facingFrame = -1;
        private static Vector3 right, up;

        private void Awake()
        {
            view = GetComponent<MeshRenderer>();
            view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            view.receiveShadows = false;
            mesh = new Mesh { name = "Wisps", hideFlags = HideFlags.DontSave };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            Reserve(8);
        }

        private void OnDestroy() { if (mesh != null) Destroy(mesh); }

        public void Burst(int count) { for (int i = 0; i < count; i++) Spawn(); }

        /// <summary>Sends the live puffs mainly along <paramref name="direction"/> (a directed splash).</summary>
        public Wisps Aim(Vector3 direction, float speed)
        {
            for (int i = 0; i < puffs.Count; i++)
            {
                var p = puffs[i];
                if (p.Age >= p.Life) continue;
                p.Velocity = direction.normalized * speed * Random.Range(.6f, 1.1f) + Random.insideUnitSphere * speed * .35f;
                puffs[i] = p;
            }
            return this;
        }

        private void Update()
        {
            view.enabled = true; // a joined puddle hides its patch, not its smell
            if (view.sharedMaterial != Material) view.sharedMaterial = Material;
            if (Loop && !view.isVisible) return;
            float dt = Time.deltaTime;
            if (Loop && Rate > 0) { owed += Rate * dt; while (owed >= 1) { owed -= 1; Spawn(); } }
            alive = 0;
            for (int i = 0; i < puffs.Count; i++)
            {
                var p = puffs[i];
                if (p.Age >= p.Life) continue;
                p.Age += dt;
                p.Velocity += Vector3.down * Gravity * 9.81f * dt;
                p.Position += p.Velocity * dt;
                puffs[i] = p;
                if (p.Age < p.Life) alive++;
            }
            if (!Loop && alive == 0 && puffs.Count > 0) { Destroy(gameObject); return; }
            Draw();
        }

        private void Draw()
        {
            if (facingFrame != Time.frameCount)
            {
                facingFrame = Time.frameCount;
                var cam = UnityEngine.Camera.main;
                right = cam != null ? cam.transform.right : Vector3.right;
                up = cam != null ? cam.transform.up : Vector3.up;
            }
            if (puffs.Count * 4 > corners.Length) Reserve(Mathf.Min(MaxPuffs, puffs.Count * 2));
            var toLocal = transform.worldToLocalMatrix;
            // Offsets stay unscaled in local space, so a wider deposit carries wider wisps.
            var turn = Quaternion.Inverse(transform.rotation);
            Vector3 across = turn * right, along = turn * up;
            for (int i = 0; i < puffs.Count; i++)
            {
                var p = puffs[i];
                int v = i * 4;
                if (p.Age >= p.Life) { corners[v] = corners[v + 1] = corners[v + 2] = corners[v + 3] = Vector3.zero; continue; }
                float t = p.Age / p.Life, half = p.Size * (.6f + .8f * t) * .5f;
                Vector3 centre = toLocal.MultiplyPoint3x4(p.Position), x = across * half, y = along * half;
                corners[v] = centre - x - y;
                corners[v + 1] = centre + x - y;
                corners[v + 2] = centre - x + y;
                corners[v + 3] = centre + x + y;
                var color = QualitySettings.activeColorSpace == ColorSpace.Linear ? Tint.linear : Tint;
                color.a = Tint.a * Mathf.Clamp01(t * 5) * Mathf.Clamp01((1 - t) * 3);
                colors[v] = colors[v + 1] = colors[v + 2] = colors[v + 3] = color;
            }
            mesh.SetVertices(corners);
            mesh.SetColors(colors);
            if (!Loop) mesh.RecalculateBounds();
        }

        private void Reserve(int count)
        {
            System.Array.Resize(ref corners, count * 4);
            System.Array.Resize(ref colors, count * 4);
            var uv = new Vector2[count * 4];
            var triangles = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                int v = i * 4, t = i * 6;
                uv[v + 1] = Vector2.right; uv[v + 2] = Vector2.up; uv[v + 3] = Vector2.one;
                triangles[t] = v; triangles[t + 1] = v + 3; triangles[t + 2] = v + 1;
                triangles[t + 3] = v + 3; triangles[t + 4] = v; triangles[t + 5] = v + 2;
            }
            mesh.Clear();
            mesh.SetVertices(corners); mesh.SetColors(colors); mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0, false);
            // Fixed for a looping emitter: it must be found visible before it has drawn anything.
            mesh.bounds = new Bounds(Vector3.up * .5f, new Vector3(2, 2, 2));
        }

        private void Spawn()
        {
            if (Material == null) return;
            int index = puffs.FindIndex(p => p.Age >= p.Life);
            if (index < 0)
            {
                if (puffs.Count >= MaxPuffs) return;
                puffs.Add(default);
                index = puffs.Count - 1;
            }
            var ring = Random.insideUnitCircle * Radius;
            puffs[index] = new Puff
            {
                Position = transform.position + new Vector3(ring.x, .03f, ring.y),
                Velocity = Vector3.up * Rise * Random.Range(.75f, 1.25f) + Random.insideUnitSphere * Speed + (Speed > 0 ? Vector3.up * Speed * .6f : Vector3.zero),
                Life = Life * Random.Range(.7f, 1.1f), Size = Size * Random.Range(.75f, 1.2f)
            };
        }
    }

    public static class MessFx
    {
        public static Wisps CreateOdor(Transform parent, Material material)
        {
            var go = new GameObject("Odor");
            go.transform.SetParent(parent, false);
            var wisps = go.AddComponent<Wisps>();
            wisps.Material = material; wisps.Rise = .3f; wisps.Life = 2.2f;
            return wisps;
        }

        /// <summary>Odour strength follows the mess's odour weight: more, bigger wisps for stronger smells.</summary>
        public static void SetOdor(Wisps wisps, float weight, float radius)
        {
            if (wisps == null) return;
            wisps.Rate = 1.4f * weight; wisps.Size = .2f + .12f * weight; wisps.Radius = radius;
            wisps.Tint = new Color(1, 1, 1, Mathf.Clamp01(.45f + .3f * weight));
            wisps.gameObject.SetActive(weight > 0);
        }

        /// <summary>One-shot burst (sparkles for comfort, droplets for a splash); destroys itself when done.</summary>
        public static Wisps Burst(Vector3 position, Material material, Color tint, int count, float speed, float size, float gravity, float life)
        {
            if (material == null || NatureCalls.Core.RuntimeMode.Dedicated) return null;
            var go = new GameObject("Burst");
            go.transform.position = position;
            var wisps = go.AddComponent<Wisps>();
            wisps.Material = material; wisps.Tint = tint; wisps.Loop = false; wisps.Rate = 0;
            wisps.Speed = speed; wisps.Size = size; wisps.Gravity = gravity; wisps.Life = life; wisps.Rise = 0; wisps.Radius = .05f;
            wisps.Burst(count);
            return wisps;
        }

        public static Wisps Sparkle(Vector3 position)
        {
            var art = MessArt.Current;
            return art == null ? null : Burst(position, art.Sparkle, new Color(1, .92f, .55f), 14, .9f, .2f, -.02f, 1.3f);
        }

        public static Wisps Splash(Vector3 position, Color tint, int count = 18)
        {
            var art = MessArt.Current;
            return art == null ? null : Burst(position, art.Splash, tint, count, 1.8f, .05f, 1f, .7f);
        }
    }
}
