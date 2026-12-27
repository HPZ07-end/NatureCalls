using UnityEngine;

namespace NatureCalls.Facility
{
    /// <summary>A gold beam over a task reward, for everyone to see, until somebody picks it up for the first time.</summary>
    [RequireComponent(typeof(PalaceItem))]
    internal sealed class RewardBeam : MonoBehaviour
    {
        private const float Width = .75f, Height = 2.6f, Halo = 1.3f, GrowSeconds = .35f;
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static Mesh quad;
        private PalaceItem item;
        private Renderer look;
        private GameObject root;
        private Material beamPaint, haloPaint;
        private bool claimed;
        private float shown;

        internal bool Lit => root != null && root.activeSelf;

        private void Awake()
        {
            item = GetComponent<PalaceItem>();
            look = GetComponent<Renderer>();
            if (Core.RuntimeMode.Dedicated) enabled = false;
        }

        private void LateUpdate()
        {
            claimed |= item.PickedUpBy != null;
            if (claimed || item.Stored)
            {
                if (root != null) root.SetActive(false);
                shown = 0;
                return;
            }
            if (root == null) Build();
            root.SetActive(true);
            shown += Time.deltaTime;
            float grow = Mathf.SmoothStep(0, 1, shown / GrowSeconds);
            var bounds = look.bounds;
            // High enough to clear the carpets, which are thicker than their collision.
            root.transform.position = new Vector3(bounds.center.x, bounds.min.y + .06f, bounds.center.z);
            var beam = root.transform.GetChild(0);
            beam.localScale = new Vector3(Width, Height * grow, 1);
            var world = UI.Hud.World;
            var camera = world != null && world.Camera != null ? world.Camera.Output : null;
            if (camera != null)
            {
                var away = Vector3.ProjectOnPlane(root.transform.position - camera.transform.position, Vector3.up);
                if (away.sqrMagnitude > .0001f) beam.rotation = Quaternion.LookRotation(away);
            }
            beamPaint.SetFloat(FadeId, grow);
            haloPaint.SetFloat(FadeId, grow);
        }

        // Kept outside the item, so that its icon, outline and collision stay the item's own.
        private void Build()
        {
            var shader = Resources.Load<Shader>("Hud/RewardBeam");
            root = new GameObject("Reward beam");
            root.transform.SetParent(transform.parent, false);
            beamPaint = Part("Beam", shader, 0);
            haloPaint = Part("Halo", shader, 1);
            var halo = root.transform.GetChild(1);
            halo.localScale = Vector3.one * Halo;
            halo.localRotation = Quaternion.Euler(90, 0, 0);
            halo.localPosition = new Vector3(0, 0, -Halo * .5f);
        }

        private Material Part(string name, Shader shader, float halo)
        {
            if (quad == null)
                quad = new Mesh
                {
                    name = "Reward beam", hideFlags = HideFlags.HideAndDontSave,
                    vertices = new[] { new Vector3(-.5f, 0), new Vector3(.5f, 0), new Vector3(.5f, 1), new Vector3(-.5f, 1) },
                    uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up },
                    triangles = new[] { 0, 2, 1, 0, 3, 2 }
                };
            var part = new GameObject(name);
            part.transform.SetParent(root.transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = quad;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var paint = new Material(shader);
            paint.SetFloat("_Halo", halo);
            renderer.sharedMaterial = paint;
            return paint;
        }

        private void OnDestroy()
        {
            if (root != null) Destroy(root);
            Destroy(beamPaint);
            Destroy(haloPaint);
        }
    }
}
