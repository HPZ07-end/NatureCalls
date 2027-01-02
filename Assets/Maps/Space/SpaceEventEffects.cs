using UnityEngine;
using Phase = NatureCalls.Map.SpaceAudio.Phase;

namespace NatureCalls.Map
{
    // Presentation only. The phase, shelter check and leak are shared with the audio cues.
    internal sealed class SpaceEventEffects : MonoBehaviour
    {
        private readonly Light[] beacons = new Light[4];
        private Light safety;
        private Material housing, red, green, ice, amber;
        private Texture2D interference;
        private Streaks airflow, sparks, filings;
        private Vector3 contact, normal;
        private float struckAt = -1;
        private Transform oxygen;
        private readonly Transform[] bubbles = new Transform[12];
        private readonly Transform[] segments = new Transform[10];
        internal bool Producing => oxygen && oxygen.gameObject.activeSelf;
        internal bool HammerSparks => filings.Visible;
        private float impactTime;
        private Phase previous;
        internal float Interference { get; private set; }
        internal float Shake { get; private set; }
        internal bool Protected => safety && safety.enabled;
        internal bool Leaking => airflow.Visible;

        private void Awake()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            housing = new Material(shader) { color = new Color(.12f, .16f, .19f) };
            red = new Material(shader);
            green = new Material(shader);
            ice = new Material(shader) { color = new Color(.8f, .94f, 1f) };
            amber = new Material(shader) { color = new Color(2f, .64f, .09f) };
            var hull = GameObject.Find("Cabin collisions").transform;
            for (int i = 0; i < beacons.Length; i++)
            {
                char cabin = "ABCD"[i];
                var roof = hull.Find(cabin == 'B' ? "Ceiling" : cabin + "_Rectangular_Roof").GetComponent<Collider>().bounds;
                var anchor = new Vector3(roof.center.x, roof.min.y, roof.center.z);
                if (cabin == 'B') anchor.z -= 1.35f;
                beacons[i] = Lamp(cabin + " warning beacon", anchor, red, new Color(1f, .055f, .015f), 6.6f);
            }
            var shelter = GameObject.Find("Emergency shelter").transform;
            safety = Lamp("Shelter safety light", shelter.TransformPoint(new Vector3(0, 2.59f, 0)),
                green, new Color(.08f, 1f, .55f), 1.95f);
            safety.intensity = 2.2f;
            airflow = new Streaks(transform, "Airflow", ice, 72);
            sparks = new Streaks(transform, "Impact sparks", amber, 64);
            filings = new Streaks(transform, "Hammer sparks", amber, 14);
            var station = FindFirstObjectByType<SpaceOxygenStation>();
            if (station) CreateOxygenDisplay(station.transform);
            SetLights(false, false);
        }

        private void CreateOxygenDisplay(Transform station)
        {
            oxygen = new GameObject("Oxygen flow").transform;
            oxygen.SetParent(station, false);
            Transform Part(PrimitiveType type, string label)
            {
                var obj = GameObject.CreatePrimitive(type);
                obj.name = label;
                obj.transform.SetParent(oxygen, false);
                var collider = obj.GetComponent<Collider>();
                collider.enabled = false;
                Destroy(collider);
                var renderer = obj.GetComponent<Renderer>();
                renderer.sharedMaterial = ice;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return obj.transform;
            }
            for (int i = 0; i < segments.Length; i++)
            {
                var bar = segments[i] = Part(PrimitiveType.Cube, "Oxygen progress");
                bar.localPosition = new Vector3(.098f + i * .056f, -.59f, .285f);
                bar.localScale = new Vector3(.041f, .058f, .012f);
            }
            for (int i = 0; i < bubbles.Length; i++)
                bubbles[i] = Part(PrimitiveType.Sphere, "Oxygen bubble");
            oxygen.gameObject.SetActive(false);
        }

        internal void ProcessOxygen(float remaining)
        {
            if (!oxygen) return;
            if (Producing != (remaining > 0)) oxygen.gameObject.SetActive(remaining > 0);
            if (remaining <= 0) return;
            float progress = 1 - Mathf.Clamp01(remaining / SpacePracticeRound.OxygenProcessSeconds);
            for (int i = 0; i < segments.Length; i++)
                segments[i].gameObject.SetActive(i <= progress * segments.Length);
            for (int i = 0; i < bubbles.Length; i++)
            {
                float u = Mathf.Repeat(progress * (2.6f + Noise(i)) + Noise(i+4), 1);
                float x = (Noise(i+2)-.5f)*.43f + .024f*Mathf.Sin(u*9+i);
                bubbles[i].localPosition = new Vector3(-.5f+x, -.72f+.78f*u, Mathf.Sqrt(.39f*.39f-x*x));
                bubbles[i].localScale = Vector3.one * ((.022f+.036f*Noise(i+9))*Mathf.Sin(u*Mathf.PI));
            }
        }

        internal Vector3 Strike(SpaceWallRepair wall, int corner)
        {
            var plate = wall.InstalledPatch.transform;
            contact = plate.TransformPoint(.55f, corner < 2 ? .41f : -.41f, corner % 2 == 0 ? .41f : -.41f);
            normal = plate.right;
            struckAt = Time.time;
            return contact;
        }

        private void HammerBurst(Transform eye)
        {
            float age = Time.time - struckAt;
            filings.Visible = age < .23f;
            if (!filings.Visible) return;
            var tangent = Vector3.Cross(normal, Vector3.up);
            for (int i = 0; i < 14; i++)
            {
                float u = Mathf.Clamp01(age / (.11f + Noise(i)*.12f));
                var d = normal * (.045f + Noise(i+4)*.11f) +
                    (Vector3.up * Mathf.Sin(i*2.4f) + tangent * Mathf.Cos(i*2.4f)) * (.08f + .22f*Noise(i+13));
                filings.Line(i, contact + d*u, contact + d*(u+.24f*(1-u)), eye, .009f*(1-u));
            }
            filings.Upload();
        }

        private Light Lamp(string label, Vector3 position, Material lens, Color color, float range)
        {
            var root = new GameObject(label).transform;
            root.SetParent(transform, false);
            root.position = position;
            void Part(string part, float y, Vector3 size, Material material)
            {
                var obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                var collider = obj.GetComponent<Collider>();
                collider.enabled = false;
                Destroy(collider);
                obj.name = part;
                obj.transform.SetParent(root, false);
                obj.transform.localPosition = Vector3.down * y;
                obj.transform.localScale = size;
                var renderer = obj.GetComponent<Renderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Part("Mount", .03f, new Vector3(.45f,.035f,.45f), housing);
            Part("Lens", .125f, new Vector3(.32f,.065f,.32f), lens);
            Part("Trim", .18f, new Vector3(.345f,.009f,.345f), housing);
            var light = new GameObject("Glow").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.localPosition = Vector3.down * .4f;
            light.type = LightType.Point;
            light.shadows = LightShadows.None;
            light.color = color;
            light.range = range;
            return light;
        }

        internal bool CriticalAir;
        internal float HealthEdge;
        internal static float EdgeStrength(float urgency, float seconds)
        {
            float phase = Mathf.Repeat(seconds, 1f);
            float beat = phase < .06f ? Mathf.SmoothStep(0, 1, phase / .06f) :
                Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.06f, .46f, phase));
            return Mathf.Lerp(.07f, .12f, urgency) + beat * Mathf.Lerp(.07f, .14f, urgency);
        }

        internal static float EdgeMask(float x, float y)
        {
            float edge = Mathf.Max(Mathf.Abs(x), Mathf.Abs(y));
            return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.76f, 1f, edge));
        }
        private Texture2D vignette;
        private void SetLights(bool alarm, bool safe, bool slow = false)
        {
            float pulse = .5f - .5f * Mathf.Cos(Time.time * (slow ? 2f : 5.4f));
            red.color = alarm ? new Color(.6f + 1.9f * pulse, .05f, .018f) : new Color(.25f,.04f,.03f);
            foreach (var beacon in beacons)
            {
                beacon.enabled = alarm;
                beacon.intensity = 1.5f + 12f * pulse;
            }
            safety.enabled = safe;
            green.color = safe ? new Color(.08f, 1.8f, .68f) : new Color(.06f,.19f,.15f);
        }

        internal void Present(Phase phase, bool safe, SpaceWallRepair leak, Transform eye)
        {
            HammerBurst(eye);
            SetLights(phase != Phase.Quiet || CriticalAir, safe, phase == Phase.Quiet);
            Interference = phase == Phase.Radiation ? (safe ? .12f : 1f) : 0;
            if (phase == Phase.Impact && previous != phase) impactTime = Time.time;
            previous = phase;
            float t = Time.time - impactTime;
            Shake = phase == Phase.Impact ? (safe ? .15f : 1f) *
                (Mathf.Exp(-3.4f*t) + .36f*Mathf.Exp(-5f*Mathf.Abs(t-1.45f)) + .16f*Mathf.Exp(-4f*Mathf.Abs(t-2.7f))) : 0;
            if (Shake > .001f)
                eye.rotation *= Quaternion.Euler(Shake * 1.15f * Mathf.Sin(47*t), Shake * .62f * Mathf.Sin(61*t),
                    Shake * .82f * Mathf.Cos(34*t));

            sparks.Visible = phase == Phase.Impact && t < 2.4f;
            if (sparks.Visible)
            {
                for (int i = 0; i < 64; i++)
                {
                    float age = t - (i % 16 >= 8 ? 1.45f : 0) - .09f * Noise(i);
                    float u = Mathf.Clamp01(age / (.48f + .38f * Noise(i+23)));
                    var velocity = new Vector3(Noise(i+5)-.5f, -.3f - Noise(i+15), Noise(i+8)-.5f) * 3.1f;
                    var p = beacons[i/16].transform.position + Vector3.down * .2f + velocity * (u - .25f*u*u);
                    sparks.Line(i, p, p - velocity * (.052f*(1-u)), eye, age > 0 ? .012f*(1-u) : 0);
                }
                sparks.Upload();
            }

            airflow.Visible = leak != null;
            if (!leak) return;
            // All three repair sites inherit the C wall's local +X inward normal.
            var site = leak.transform;
            var end = leak.AimPoint - site.right * .09f;
            for (int i = 0; i < 72; i++)
            {
                float u = Mathf.Repeat(Time.time * (.52f + .55f*Noise(i+8)) + Noise(i), 1f);
                float angle = i * 2.4f + .36f * u;
                var radial = site.up * Mathf.Sin(angle) + site.forward * Mathf.Cos(angle);
                var ray = site.right * (1.2f + .85f*Noise(i+2)) + radial * (.26f + .67f*Noise(i+4));
                var p = end + radial * .09f + ray * (1-u*u);
                airflow.Line(i, p, p + ray * (.025f + .065f*u), eye, .006f * Mathf.Sin(Mathf.PI*u));
            }
            airflow.Upload();
        }

        private static float Noise(int i) => Mathf.Repeat(Mathf.Sin(i*71.13f+2.9f)*923.17f, 1f);

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || UI.Hud.ControlsOpen) return;
            if (HealthEdge > 0)
            {
                if (!vignette)
                {
                    vignette = new Texture2D(64,64,TextureFormat.RGBA32,false) { wrapMode = TextureWrapMode.Clamp };
                    for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                    {
                        float mask = EdgeMask(x/31.5f - 1, y/31.5f - 1);
                        vignette.SetPixel(x,y,new Color(.48f,.025f,.015f,mask));
                    }
                    vignette.Apply(false,true);
                }
                var previous = GUI.color;
                GUI.color = new Color(1, 1, 1, HealthEdge * (1f - .45f * Interference));
                GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height), vignette);
                GUI.color = previous;
            }
            if (Interference <= 0) return;
            if (!interference)
            {
                interference = new Texture2D(192,108,TextureFormat.RGBA32,false);
                for (int y=0; y<108; y++)
                for (int x=0; x<192; x++)
                {
                    float edge = Mathf.Max(Mathf.Abs(x-95.5f)/95.5f, Mathf.Abs(y-53.5f)/53.5f);
                    float a = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.57f, 1, edge));
                    interference.SetPixel(x,y,new Color(.64f,.27f,1f,a*(.12f+.24f*Noise(y*192+x))));
                }
                interference.Apply(false,true);
            }
            var old = GUI.color;
            GUI.color = new Color(1,1,1,Interference * (.82f+.14f*Mathf.Sin(5*Time.time)));
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),interference);
            GUI.color = new Color(.8f,.54f,1,.18f*Interference);
            int frame = Mathf.FloorToInt(Time.time*13);
            for (int i=0; i<16; i++)
            {
                float length = Screen.width * (.02f+.13f*Noise(frame+i));
                GUI.DrawTexture(new Rect(i%2==0 ? 0 : Screen.width-length, Screen.height*Noise(frame*16+i),length,1.5f),Texture2D.whiteTexture);
            }
            GUI.color = old;
        }

        private void OnDisable()
        {
            HealthEdge = Interference = Shake = 0;
            if (safety) SetLights(false,false);
            if (oxygen) oxygen.gameObject.SetActive(false);
            if (filings != null) filings.Visible = false;
            if (airflow != null) airflow.Visible = false;
            if (sparks != null) sparks.Visible = false;
        }

        private void OnDestroy()
        {
            filings?.Dispose();
            airflow?.Dispose();
            sparks?.Dispose();
            Destroy(housing); Destroy(red); Destroy(green); Destroy(ice); Destroy(amber); Destroy(interference); Destroy(vignette);
        }

        // One dynamic mesh per effect, no per-particle GameObjects or physics.
        private sealed class Streaks
        {
            private readonly Mesh mesh = new Mesh();
            private readonly Vector3[] vertices;
            private readonly MeshRenderer renderer;
            internal bool Visible { get => renderer.enabled; set => renderer.enabled = value; }

            internal Streaks(Transform parent, string label, Material material, int count)
            {
                var obj = new GameObject(label);
                obj.transform.SetParent(parent, false);
                renderer = obj.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                mesh.MarkDynamic();
                vertices = new Vector3[count*4];
                var indices = new int[count*6];
                for (int i=0; i<count; i++)
                {
                    int k=i*6, v=i*4;
                    indices[k]=v; indices[k+1]=v+1; indices[k+2]=v+2;
                    indices[k+3]=v+2; indices[k+4]=v+1; indices[k+5]=v+3;
                }
                mesh.vertices = vertices;
                mesh.triangles = indices;
                Visible = false;
            }

            internal void Line(int i, Vector3 a, Vector3 b, Transform eye, float width)
            {
                var side = Vector3.Cross(b-a, eye.position-a).normalized * width;
                var tr = renderer.transform;
                int v = i*4;
                vertices[v] = tr.InverseTransformPoint(a-side);
                vertices[v+1] = tr.InverseTransformPoint(a+side);
                vertices[v+2] = tr.InverseTransformPoint(b-side);
                vertices[v+3] = tr.InverseTransformPoint(b+side);
            }
            internal void Upload() { mesh.vertices = vertices; mesh.RecalculateBounds(); }
            internal void Dispose() => Object.Destroy(mesh);
        }
    }
}
