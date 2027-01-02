using System.Collections;
using System.Collections.Generic;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>Local space-prototype waste; retained as a group for future cleanup and pollution rules.</summary>
    public sealed class SpaceWaste : MonoBehaviour
    {
        public bool IsUrine { get; private set; }
        public StoolKind StoolKind { get; private set; }
        public Portion Portion { get; private set; }
        private readonly Dictionary<Transform, float> urineShares = new();
        private readonly Dictionary<Transform, float> stoolShares = new();
        public float RemainingStoolArea { get; private set; }
        internal float AttachedStoolArea { get; private set; }
        internal float FloatingStoolArea => Mathf.Max(0, RemainingStoolArea - AttachedStoolArea);
        internal float StoolArea(Transform piece) => stoolShares.TryGetValue(piece, out var area) ? area : 0;
        internal float RecordAttachment(Transform piece)
        {
            if (!stoolShares.TryGetValue(piece, out float area)) return 0;
            AttachedStoolArea += area;
            return area;
        }
        private SpacePracticeRound round;
        private MeshCollider sourceShell;
        internal bool CanFlush(Rigidbody piece, SpaceDevice device, out Vector3 drain)
        {
            drain = default;
            if (device >= SpaceDevice.Oxygen || !sourceShell || !piece || piece.isKinematic ||
                piece.transform.parent != transform || SpacePower.Capsule(sourceShell.transform) != device ||
                !SpacePower.Contains(sourceShell, piece.position)) return false;
            var bounds = sourceShell.bounds;
            drain = bounds.center - Vector3.up * (bounds.extents.y * .45f);
            return true;
        }

        internal bool Flush(Transform piece, Vector3 drain, bool replica = false)
        {
            if (!piece || piece.parent != transform || piece.GetComponent<SpaceWasteBounce>().Attached) return false;
            return RemovePiece(piece, null, replica, drain);
        }

        internal float Share(Transform piece) => piece.GetComponent<SpaceWasteBounce>() is { Attached: true } ? 0 :
            urineShares.TryGetValue(piece, out float amount) ? amount : 0;

        public bool SuctionPiece(Transform piece, Movement player, bool replica = false)
            => player && RemovePiece(piece, player, replica, null);

        private bool RemovePiece(Transform piece, Movement player, bool replica, Vector3? drain)
        {
            if (!piece || piece.parent != transform || !System.Array.Exists(piece.GetComponents<Collider>(), c => c.enabled)) return false;
            var body = piece.GetComponent<Rigidbody>();
            var attachment = piece.GetComponent<SpaceWasteBounce>();
            if (body == null || body.isKinematic && !replica && !(attachment && attachment.Attached)) return false;
            if (!replica && attachment && attachment.Attached && !attachment.AdvanceCleaning(player)) return false;
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                body.isKinematic = true;
            }
            if (IsUrine && urineShares.TryGetValue(piece, out var amount))
            {
                urineShares.Remove(piece);
                if (round != null && !(attachment && attachment.Attached)) round.AddCollectedUrine(amount);
            }
            if (stoolShares.Remove(piece, out float area))
            {
                RemainingStoolArea = Mathf.Max(0, RemainingStoolArea - area);
                if (attachment && attachment.Attached) AttachedStoolArea = Mathf.Max(0, AttachedStoolArea - area);
            }
            if (attachment) attachment.AirWeight = 0;
            foreach (var collider in piece.GetComponentsInChildren<Collider>()) collider.enabled = false;
            if (player && player.Controlled && player.TryGetComponent<SpacePracticeNeeds>(out var needs)) needs.SuctionCount++;
            if (player && !replica) Archive.ArchiveTracker.Report(player, attachment && attachment.Attached ? "SpaceBrush" : "SpaceVacuum", area);
            StartCoroutine(SuctionPieceAnimation(piece, player, drain));
            return true;
        }

        private IEnumerator SuctionPieceAnimation(Transform piece, Movement player, Vector3? drain)
        {
            var start = piece.position;
            var originalScale = piece.localScale;
            float elapsed = 0f;
            while (elapsed < .65f && piece != null && (drain.HasValue || player != null))
            {
                elapsed += Time.deltaTime;
                float phase = Mathf.Clamp01(elapsed / .65f);
                var target = drain ?? (player.ViewOrigin + player.ViewRotation * new Vector3(.22f, -.22f, .38f));
                piece.position = Vector3.Lerp(start, target, phase * phase);
                piece.localScale = originalScale * (1f - phase);
                yield return null;
            }
            if (piece != null) { piece.SetParent(null); Destroy(piece.gameObject); }
            if (transform.childCount == 0) Destroy(gameObject);
        }

        public static SpaceWaste Spawn(Movement player, bool urine, StoolKind kind, float urineAmount = 0f)
        {
            var group = new GameObject(urine ? "Space urine waste" : "Space stool waste");
            var result = group.AddComponent<SpaceWaste>();
            if (player.TryGetComponent<SpacePracticeNeeds>(out var needs)) result.sourceShell = needs.CurrentShell;
            result.IsUrine = urine; result.StoolKind = kind;
            if (!urine && urineAmount >= 1)
                result.Portion = new Portion(StoolOutput.AuthorOf(player), kind, Mathf.Clamp(Mathf.RoundToInt(urineAmount), 1, Bowel.Capacity));
            result.RemainingStoolArea = result.Portion.Area;
            foreach (var candidate in FindObjectsByType<SpacePracticeRound>(FindObjectsSortMode.None))
                if (candidate.gameObject.scene == player.gameObject.scene) { result.round = candidate; break; }
            var origin = player.ViewOrigin + player.ViewRotation * Vector3.forward * .8f - Vector3.up * .35f;
            // Keep the initial cluster inside the capsule even when the pilot faces the wall.
            if (result.sourceShell) origin = Vector3.Lerp(result.sourceShell.bounds.center, player.ViewOrigin, .3f);
            var colliders = new List<Collider>();
            int count = urine || kind == StoolKind.Loose ? 3 : 1;
            for (int i = 0; i < count; i++)
            {
                float size = count == 3 ? (i == 2 ? .24f : .13f) : (kind == StoolKind.Soft ? .4f : .3f);
                var piece = CreateVisual(urine, kind, size);
                if (result.Portion.Present && !NatureCalls.Core.RuntimeMode.Dedicated)
                    foreach (var renderer in piece.GetComponentsInChildren<Renderer>())
                        MessLook.Paint(renderer, LobbyPalette.ForAuthor(result.Portion.Author));
                piece.name = urine ? "Urine sphere " + (i + 1) : kind + " stool " + (i + 1);
                piece.transform.SetParent(group.transform, false);
                if (result.Portion.Present) result.stoolShares[piece.transform] = result.Portion.Area / count;
                if (urine) result.urineShares[piece.transform] = Mathf.Max(0f, urineAmount) * (i == 2 ? .5f : .25f);
                piece.transform.position = origin + player.transform.right * ((i - 1) * .23f);
                var collider = piece.AddComponent<SphereCollider>();
                collider.radius = size * .5f;
                var body = piece.AddComponent<Rigidbody>();
                body.useGravity = false; body.linearDamping = 0f; body.angularDamping = .2f;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                var direction = player.ViewRotation * (Vector3.forward + new Vector3((i - 1) * .32f, (i == 1 ? .25f : -.12f), 0));
                var drift = piece.AddComponent<SpaceWasteBounce>();
                // One full bladder or a full soft stool uses the former three-piece air budget.
                drift.AirWeight = urine ? 3f * result.urineShares[piece.transform] / 100f :
                    3f * result.Portion.Area / (count * new Portion(default, StoolKind.Soft, Bowel.Capacity).Area);
                drift.StartDrifting(direction.normalized * .15f);
                var playerCollider = player.GetComponent<Collider>();
                if (playerCollider != null) Physics.IgnoreCollision(collider, playerCollider, true);
                foreach (var previous in colliders) Physics.IgnoreCollision(collider, previous, true);
                colliders.Add(collider);
            }
            return result;
        }

        public static IEnumerator PlaySuction(Movement player, bool urine, StoolKind kind)
        {
            var parent = new GameObject("Space capsule suction effect");
            var pieces = new List<Transform>();
            var origin = player.ViewOrigin + player.ViewRotation * Vector3.forward * .65f - Vector3.up * .3f;
            var target = origin + player.ViewRotation * Vector3.forward * .25f - Vector3.up * .55f;
            int count = urine || kind == StoolKind.Loose ? 3 : 1;
            for (int i = 0; i < count; i++)
            {
                float size = count == 3 ? (i == 2 ? .24f : .13f) : (kind == StoolKind.Soft ? .4f : .3f);
                var piece = CreateVisual(urine, kind, size);
                piece.transform.SetParent(parent.transform, false);
                piece.transform.position = origin + player.transform.right * ((i - 1) * .14f);
                pieces.Add(piece.transform);
            }
            var starts = new Vector3[pieces.Count];
            for (int i = 0; i < starts.Length; i++) starts[i] = pieces[i].position;
            float elapsed = 0;
            while (elapsed < 1.2f && parent != null)
            {
                elapsed += Time.deltaTime;
                float phase = Mathf.Clamp01((elapsed - .3f) / .9f);
                for (int i = 0; i < pieces.Count; i++) if (pieces[i] != null)
                {
                    pieces[i].position = Vector3.Lerp(starts[i], target, phase * phase);
                    pieces[i].localScale = Vector3.one * Mathf.Lerp(1f, .03f, phase);
                }
                yield return null;
            }
            if (parent != null) Object.Destroy(parent);
        }

        private static GameObject CreateVisual(bool urine, StoolKind kind, float size)
        {
            var art = MessArt.Current;
            var root = new GameObject("Waste visual");
            if (urine || kind == StoolKind.Loose)
            {
                var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.transform.SetParent(root.transform, false); sphere.transform.localScale = Vector3.one * size;
                sphere.GetComponent<Collider>().enabled = false; Object.Destroy(sphere.GetComponent<Collider>());
                var sphereMaterial = art == null ? null : urine ? art.Urine : art.Loose;
                if (sphereMaterial != null) sphere.GetComponent<Renderer>().sharedMaterial = sphereMaterial;
                return root;
            }
            Mesh mesh = art == null ? null : kind == StoolKind.Hard ? art.HardPellets : art.SoftSquashed;
            var material = art == null ? null : kind == StoolKind.Hard ? art.StoolDry : kind == StoolKind.Loose ? art.Loose : art.Stool;
            if (mesh != null)
            {
                var visual = new GameObject("Stool mesh", typeof(MeshFilter), typeof(MeshRenderer));
                visual.transform.SetParent(root.transform, false);
                visual.GetComponent<MeshFilter>().sharedMesh = mesh; visual.GetComponent<MeshRenderer>().sharedMaterial = material;
                float meshSize = Mathf.Max(mesh.bounds.size.x, Mathf.Max(mesh.bounds.size.y, mesh.bounds.size.z));
                float scale = size / Mathf.Max(.001f, meshSize);
                visual.transform.localScale = Vector3.one * scale;
                visual.transform.localPosition = -mesh.bounds.center * scale;
            }
            else
            {
                var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.transform.SetParent(root.transform, false); sphere.transform.localScale = Vector3.one * size;
                sphere.GetComponent<Collider>().enabled = false; Object.Destroy(sphere.GetComponent<Collider>());
            }
            return root;
        }
    }

    // Dimensions in metres, with the working end along local +Z in either hand.
    internal sealed class SpaceCleaningModel
    {
        private const int Shell = 0, Rubber = 1, Trim = 2, Steel = 3, Light = 4;
        private readonly List<Mesh> meshes = new();
        internal const string Rotor = "Scrubber rotor";
        private readonly Material[] materials = new Material[5];

        internal SpaceCleaningModel(Transform tool, bool previewBrush = false)
        {
            bool brush = previewBrush || tool.GetComponent<SpaceBrush>() != null;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material Finish(string name, Color32 color, float metal, float polish)
            {
                var mat = new Material(shader) { name = name, color = color };
                mat.SetFloat("_Metallic", metal);
                mat.SetFloat(mat.HasProperty("_Smoothness") ? "_Smoothness" : "_Glossiness", polish);
                return mat;
            }
            materials[Shell] = Finish("Ceramic enamel", new Color32(216,221,210,255), .18f, .44f);
            materials[Rubber] = Finish("Grip rubber", new Color32(33,43,48,255), 0, .21f);
            materials[Trim] = Finish("Tool identification", brush ? new Color32(250,121,33,255) : new Color32(34,151,222,255), .2f, .48f);
            materials[Steel] = Finish("Brushed alloy", new Color32(137,156,162,255), .72f, .43f);
            materials[Light] = Finish("Indicator", new Color32(110,255,217,255), 0, .55f);
            materials[Light].EnableKeyword("_EMISSION");
            materials[Light].SetColor("_EmissionColor", new Color(.12f,.7f,.48f));

            var vertices = new List<Vector3>();
            var faces = new List<int>[materials.Length];
            for (int i = 0; i < faces.Length; i++) faces[i] = new List<int>();
            // Revolve a section between two radii. Reverse the section for hollow interiors.
            void Band(int finish, Vector3 origin, Quaternion rotation, float z, float end, float r, float outer, int sides = 24)
            {
                int start = vertices.Count;
                var indices = faces[finish];
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * Mathf.PI * 2 / sides;
                    var axis = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                    vertices.Add(origin + rotation * (axis * r + Vector3.forward * z));
                    vertices.Add(origin + rotation * (axis * outer + Vector3.forward * end));
                    int a = start + 2*i, b = start + 2*((i+1)%sides);
                    if (r > 0) { indices.Add(a); indices.Add(b); indices.Add(a+1); }
                    if (outer > 0) { indices.Add(b); indices.Add(b+1); indices.Add(a+1); }
                }
            }
            void Drum(int finish, Vector3 origin, Quaternion rotation, float z, float end, float radius, int sides = 24)
            {
                Band(finish, origin, rotation, z, z, 0, radius, sides);
                Band(finish, origin, rotation, z, end, radius, radius, sides);
                Band(finish, origin, rotation, end, end, radius, 0, sides);
            }
            void FinishPart(string label, Vector3 pivot)
            {
                var mesh = new Mesh { name = label };
                meshes.Add(mesh);
                for (int i = 0; i < vertices.Count; i++) vertices[i] -= pivot;
                mesh.SetVertices(vertices);
                mesh.subMeshCount = faces.Length;
                for (int i = 0; i < faces.Length; i++)
                {
                    mesh.SetTriangles(faces[i], i);
                    faces[i].Clear();
                }
                vertices.Clear();
                mesh.RecalculateNormals();
                var model = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
                model.transform.SetParent(tool, false);
                model.transform.localPosition = pivot;
                model.GetComponent<MeshFilter>().sharedMesh = mesh;
                model.GetComponent<MeshRenderer>().sharedMaterials = materials;
            }

            if (tool.name == "Hammer")
            {
                // Fit original striking face, grip and shaft bounds without moving the imported tool.
                materials[Trim].color = new Color32(244, 168, 35, 255);
                foreach (var part in tool.GetComponentsInChildren<MeshRenderer>(true))
                {
                    int finish = part.name switch
                    {
                        "Hammer_Grip" => Rubber, "Hammer_GripAccent" => Trim,
                        "Hammer_Head" => Rubber, "Hammer_StrikingFace" => Steel, _ => Shell
                    };
                    part.sharedMaterial = materials[finish];
                }
                var up = Quaternion.Euler(-90, 0, 0);
                var gripAxis = tool.Find("Hammer_Grip");
                if (gripAxis && gripAxis.TryGetComponent<MeshFilter>(out var filter))
                {
                    var bounds = filter.sharedMesh.bounds;
                    var local = tool.worldToLocalMatrix * gripAxis.localToWorldMatrix;
                    var center = local.MultiplyPoint3x4(bounds.center);
                    var size = local.MultiplyVector(bounds.size);
                    float radius = Mathf.Min(.035f, Mathf.Max(Mathf.Abs(size.x), Mathf.Abs(size.z)) * .54f);
                    float length = Mathf.Abs(size.y);
                    for (int i = -5; i <= 5; i++)
                    {
                        float y = length * i * .083f;
                        Drum(Mathf.Abs(i) == 5 ? Trim : Rubber, center, up, y-.003f, y+.003f, radius, 16);
                    }
                }
                var axis = Quaternion.Euler(0,90,0);
                var head = new Vector3(-.009f,.343f,0);
                foreach (int side in new[]{ -1, 1 })
                {
                    float x = side * .055f;
                    Drum(Trim, head, axis, x-.005f, x+.005f, .037f, 8);
                    Drum(Steel, head, axis, x+.005f, x+.008f, .036f, 8);
                    var pin = head + Vector3.right * (side*.022f);
                    Drum(Steel, pin, Quaternion.identity, -.037f, .037f, .008f, 8);
                    Drum(Rubber, pin, Quaternion.identity, -.0374f, .0374f, .004f, 6);
                }
                FinishPart("Hammer fittings", Vector3.zero);
                return;
            }

            var body = Vector3.up * .044f;
            var forward = Quaternion.identity;
            void Ring(int finish, float z, float end, float radius) => Drum(finish, body, forward, z, end, radius);
            void Cone(int finish, float z, float end, float r, float outer) => Band(finish, body, forward, z, end, r, outer, 36);

            // Ribbed angled pistol grip, trigger and reinforced battery shoe.
            var grip = new Vector3(0, .014f, -.046f);
            var tilt = Quaternion.Euler(104, 0, 0);
            Drum(Rubber, grip, tilt, 0, .157f, .032f, 12);
            for (int i = 0; i < 7; i++) Drum(Steel, grip, tilt, .052f+i*.013f, .055f+i*.013f, .033f, 12);
            Drum(Trim, grip, tilt, .141f, .152f, .04f, 12);
            Drum(Rubber, grip, tilt, .152f, .176f, .044f, 12);
            Drum(Trim, grip + Vector3.forward*.034f, tilt, .015f, .05f, .012f, 8);

            Ring(Rubber, -.159f, -.105f, .055f);
            Ring(Trim, -.155f, -.143f, .059f);
            for (int i = 0; i < 4; i++) Ring(Steel, -.14f+i*.009f, -.136f+i*.009f, .058f);
            Cone(Shell, -.106f, -.091f, .055f, .067f);
            Ring(Shell, -.091f, .04f, .067f);
            Ring(Trim, -.08f, -.062f, .069f);
            Ring(Rubber, .023f, .043f, .069f);
            Ring(Steel, .043f, .065f, .05f);
            // Rear grille and status lamps face the first-person camera.
            Ring(Steel, -.164f, -.159f, .043f);
            Ring(Rubber, -.166f, -.164f, .035f);
            for (int i = -1; i <= 1; i++)
                Drum(i == 0 ? Light : Trim, body + Vector3.right*(i*.017f), forward, -.169f, -.166f, .005f, 10);
            if (brush)
            {
                FinishPart("Scrubber motor", Vector3.zero);
                // Asymmetric marker makes rotation readable from behind.
                Drum(Shell, body + Vector3.right*.086f, forward, .084f, .102f, .009f);
                Cone(Trim, .065f, .097f, .05f, .106f);
                Ring(Rubber, .097f, .113f, .108f);
                Ring(Trim, .113f, .122f, .102f);
                Ring(Steel, .122f, .13f, .095f);
                for (int row = 1; row <= 4; row++)
                for (int i = 0; i < row*8; i++)
                {
                    float angle = (i + .5f*row)*Mathf.PI/(row*4);
                    var radial = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                    Drum(row == 4 ? Rubber : row == 2 ? Trim : Shell, body + Vector3.forward*.13f + radial*(row*.021f),
                        Quaternion.FromToRotation(Vector3.forward, Vector3.forward + radial*.1f), -.001f, .045f, .007f, 6);
                }
            }
            else
            {
                Ring(Trim, .065f, .092f, .048f);
                Ring(Rubber, .092f, .112f, .042f);
                Cone(Shell, .112f, .168f, .042f, .088f);
                Cone(Trim, .168f, .181f, .088f, .09f);
                Cone(Rubber, .181f, .181f, .09f, .074f);
                Cone(Steel, .181f, .113f, .074f, .032f);
                Ring(Rubber, .112f, .114f, .032f);
            }
            FinishPart(brush ? Rotor : "Recovery nozzle", brush ? body : Vector3.zero);
        }

        internal void Release()
        {
            foreach (var mesh in meshes) Object.Destroy(mesh);
            foreach (var material in materials) Object.Destroy(material);
        }
    }

    public sealed class SpaceVacuum : SpaceRepairItem
    {
        private SpaceCleaningModel model;
        protected override void OnDestroy() { model?.Release(); base.OnDestroy(); }

        private float nextSuction;
        protected override void Awake() { PickupHeightOffset = 1f; base.Awake(); }

        public static void CreateNearTools()
        {
            var hammer = System.Array.Find(FindObjectsByType<SpaceRepairItem>(FindObjectsSortMode.None), item => item.name == "Hammer");
            var container = hammer != null ? hammer.PickupContainer : null;
            if (hammer == null || container == null || container.Shape == null) return;
            var tool = new GameObject("Space vacuum");
            tool.transform.SetParent(container.transform, false);
            var parentScale = container.transform.lossyScale;
            tool.transform.localScale = new Vector3(1f / Mathf.Max(.001f, parentScale.x), 1f / Mathf.Max(.001f, parentScale.y), 1f / Mathf.Max(.001f, parentScale.z));
            var bounds = container.Shape.bounds;
            var position = bounds.center;
            bool found = false;
            for (int y = 1; y <= 4 && !found; y++)
            for (int x = 1; x <= 5 && !found; x++)
            for (int z = 1; z <= 3 && !found; z++)
            {
                var candidate = new Vector3(Mathf.Lerp(bounds.min.x, bounds.max.x, x / 6f), Mathf.Lerp(bounds.min.y, bounds.max.y, y / 5f), Mathf.Lerp(bounds.min.z, bounds.max.z, z / 4f));
                if (Physics.CheckSphere(candidate, .24f, ~0, QueryTriggerInteraction.Ignore)) continue;
                position = candidate;
                found = true;
            }
            if (!found) Debug.LogWarning("Space vacuum: no clear position found inside the cabinet.");
            tool.transform.position = position;
            var collider = tool.AddComponent<SphereCollider>(); collider.radius = .23f;
            var item = tool.AddComponent<SpaceVacuum>();
            if (!RuntimeMode.Dedicated) item.model = new SpaceCleaningModel(tool.transform);
            item.PromptLabel = "拾取吸取装置"; item.PickupContainer = container;
        }

        public bool TrySuction(Movement player)
        {
            if (player == null || PickedUpBy != player || Time.time < nextSuction) return false;
            return TrySuction(player, player.ViewRay, null);
        }

        internal bool TrySuction(Movement player, Ray ray, Network.Facilities network)
        {
            if (player == null || PickedUpBy != player || Time.time < nextSuction) return false;
            // SphereCast makes the small floating droplets easier to aim at; solid walls still block the suction.
            var hits = Physics.SphereCastAll(ray, .12f, 3f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (hit.collider.GetComponentInParent<Movement>() == player) continue;
                if (hit.collider.transform.IsChildOf(transform)) continue;
                var waste = hit.collider.GetComponentInParent<SpaceWaste>();
                if (waste == null) return false;
                if (hit.collider.GetComponent<SpaceWasteBounce>() is not { Attached: false }) continue;
                if (network != null)
                {
                    if (!network.CleanSpacePiece(hit.collider.transform, player)) continue;
                }
                else if (!waste.SuctionPiece(hit.collider.transform, player)) continue;
                nextSuction = Time.time + .18f;
                return true;
            }
            return false;
        }
    }

    public sealed class SpaceBrush : SpaceRepairItem
    {
        private SpaceCleaningModel model;
        protected override void OnDestroy() { model?.Release(); base.OnDestroy(); }

        private float brushingAt = -1f;
        internal bool Brushing => Time.time - brushingAt < .18f;
        internal void StartStroke() => brushingAt = Time.time;

        internal string CleaningPrompt(Movement player)
        {
            if (!player || !TryTarget(player, player.ViewRay, out var stain)) return "";
            if (stain.Dry) return "已干透，无法清理";
            var waste = stain.GetComponentInParent<SpaceWaste>();
            string owner = waste.Portion.Present && waste.Portion.Author.Equals(StoolOutput.AuthorOf(player)) ? "自己" :
                waste.Portion.Present ? "他人" : "污渍";
            return $"{owner} · 干燥 {Mathf.FloorToInt(stain.Dryness * 100)}% · F 清理";
        }

        /// <summary>How far the aimed stain has been brushed away, 0 to 1. The HUD draws it as a bar.</summary>
        internal float CleaningAmount(Movement player) => player && TryTarget(player, player.ViewRay, out var stain) &&
            stain.CleaningProgress(player, out float progress) ? progress : 0;

        private bool TryTarget(Movement player, Ray ray, out SpaceWasteBounce stain)
        {
            stain = null;
            if (!player || PickedUpBy != player) return false;
            // Client replicas are triggers. Ignore unrelated triggers but respect solid walls.
            var hits = Physics.SphereCastAll(ray, .12f, 3f, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                var c = hit.collider;
                if (c.GetComponentInParent<Movement>() == player || c.transform.IsChildOf(transform)) continue;
                if (c.TryGetComponent<SpaceWasteBounce>(out var piece))
                {
                    if (!piece.Attached) continue;
                    stain = piece;
                    return true;
                }
                if (!c.isTrigger) return false;
            }
            return false;
        }

        public static void CreateNearTools()
        {
            var vacuum = FindFirstObjectByType<SpaceVacuum>();
            var cabinet = vacuum ? vacuum.PickupContainer : null;
            if (!cabinet || !cabinet.Shape) return;
            var node = new GameObject("Space brush");
            node.transform.SetParent(cabinet.transform, false);
            var scale = cabinet.transform.lossyScale;
            node.transform.localScale = new Vector3(1 / Mathf.Max(.001f, scale.x), 1 / Mathf.Max(.001f, scale.y), 1 / Mathf.Max(.001f, scale.z));
            // Look from the upper shelf down, keeping the head and handle behind the doors.
            Physics.SyncTransforms();
            var bounds = cabinet.Shape.bounds;
            const float radius = .2f;
            var room = bounds.extents - Vector3.one * radius;
            bool found = false;
            for (int y = 9; y >= -9 && !found; y--)
            for (int x = 0; x <= 8 && !found; x++)
            for (int z = 0; z <= 8 && !found; z++)
            {
                var offset = new Vector3((x % 2 == 0 ? x : -x-1)/8f, y/10f, (z % 2 == 0 ? z : -z-1)/8f);
                var point = bounds.center + Vector3.Scale(room, offset);
                if (Physics.CheckSphere(point, radius, ~0, QueryTriggerInteraction.Ignore)) continue;
                node.transform.position = point;
                found = true;
            }
            if (!found)
            {
                Debug.LogWarning("No clear brush slot in tool cabinet");
                node.transform.position = bounds.center;
            }
            node.AddComponent<SphereCollider>().radius = radius;
            var brush = node.AddComponent<SpaceBrush>();
            brush.PickupContainer = cabinet;
            if (!RuntimeMode.Dedicated) brush.model = new SpaceCleaningModel(node.transform);

            brush.PromptLabel = "拾取清洁刷";
        }

        internal bool TryClean(Movement player, Ray ray, NatureCalls.Network.Facilities network)
        {
            if (!TryTarget(player, ray, out var stain) || stain.Dry) return false;
            return network ? network.CleanSpacePiece(stain.transform, player)
                : stain.GetComponentInParent<SpaceWaste>().SuctionPiece(stain.transform, player);
        }
    }

    /// <summary>Reflect drifting waste at obstacles without losing its zero-gravity speed.</summary>
    public sealed class SpaceWasteBounce : MonoBehaviour
    {
        private Rigidbody body;
        private Vector3 previousVelocity;
        private float speed;
        private double attachedAt;
        private float cleaning, lastCleaning;
        private Movement cleaner;
        public bool Attached { get; private set; }
        internal float Dryness => Attached ? Mathf.Clamp01((float)(Mess.Now - attachedAt) / Portion.DrySeconds) : 0;
        internal float AirWeight { get; set; }
        internal float Pollution => AirWeight * (Attached ? .5f * (1f - Dryness) : 1f);
        internal bool Dry => Attached && Dryness >= 1f;

        internal void Attach(Vector3 position, Vector3 normal, double started)
        {
            if (Attached) return;
            body = GetComponent<Rigidbody>();
            if (!body) return;
            body.linearVelocity = Vector3.zero;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = true;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(normal));
            body.position = position;
            body.rotation = transform.rotation;
            var waste = GetComponentInParent<SpaceWaste>();
            float share = waste.RecordAttachment(transform);
            var art = MessArt.Current;
            var mesh = art ? (waste.IsUrine ? art.UrinePuddle : waste.StoolKind == StoolKind.Loose ? art.LooseSplat : art.SoftSquashed) : null;
            if (mesh)
            {
                foreach (Transform visual in transform) visual.gameObject.SetActive(false);
                var stain = new GameObject("Attached stain", typeof(MeshFilter), typeof(MeshRenderer));
                stain.transform.SetParent(transform, false);
                stain.transform.localRotation = Quaternion.Euler(90, 0, 0);
                var filter = stain.GetComponent<MeshFilter>();
                filter.sharedMesh = mesh;
                var renderer = stain.GetComponent<MeshRenderer>();
                renderer.sharedMaterials = waste.IsUrine ? new[] { art.Urine } :
                    waste.StoolKind == StoolKind.Loose ? new[] { art.Loose, art.Bubble } : new[] { art.Stool };
                var extent = Mathf.Max(mesh.bounds.size.x, mesh.bounds.size.z);
                float area = share > 0 ? share : .08f;
                float diameter = 2 * Mathf.Sqrt(area / Mathf.PI);
                // Give the flat decal a matching brush target without adding a solid obstacle.
                GetComponent<SphereCollider>().enabled = false;
                var surface = gameObject.AddComponent<BoxCollider>();
                surface.isTrigger = true;
                surface.center = Vector3.forward * .015f;
                surface.size = new Vector3(diameter, diameter, .03f);
                stain.transform.localScale = Vector3.one * (diameter / Mathf.Max(.001f, extent));
                stain.transform.localPosition = Vector3.forward * .006f - stain.transform.localRotation * Vector3.Scale(mesh.bounds.center, stain.transform.localScale);
                if (waste.Portion.Present && !RuntimeMode.Dedicated) MessLook.Paint(renderer, LobbyPalette.ForAuthor(waste.Portion.Author));
            }
            Attached = true;
            SpaceAudio.Splat(position);
            attachedAt = started;
        }

        private float progress;
        internal bool CleaningProgress(Movement player, out float value)
        {
            value = progress;
            return cleaner == player && Time.time - lastCleaning <= .5f && !Dry;
        }

        internal void ShowCleaning(Movement player, float fraction)
        {
            cleaner = player;
            lastCleaning = Time.time;
            progress = fraction;
            if (player && player.Controlled && player.GetComponent<NatureCalls.Input.PlayerInput>()?.HeldItem is SpaceBrush brush)
                brush.StartStroke();
        }

        internal bool AdvanceCleaning(Movement player)
        {
            var waste = GetComponentInParent<SpaceWaste>();
            float age = Mathf.Max(0, (float)(Mess.Now - attachedAt));
            float duration = waste.Portion.Present ? waste.Portion.CleaningTime(age) :
                age >= Portion.DrySeconds ? float.PositiveInfinity : 1.2f * (1 + 3 * age / Portion.DrySeconds);
            duration *= 3f; // Match Prison's brush-to-mop cleaning ratio.
            if (cleaner != player || Time.time - lastCleaning > .5f) cleaning = 0;
            else cleaning += Mathf.Min(.2f, Time.time - lastCleaning);
            ShowCleaning(player, cleaning / duration);
            return cleaning >= duration;
        }

        internal void Push(Vector3 direction)
        {
            if (body && !body.isKinematic && !Attached)
                body.linearVelocity = Vector3.MoveTowards(body.linearVelocity, direction * 9f, 21f * Time.fixedDeltaTime);
        }

        public void StartDrifting(Vector3 velocity)
        {
            body = GetComponent<Rigidbody>();
            speed = velocity.magnitude;
            previousVelocity = velocity;
            body.linearVelocity = velocity;
        }

        private void FixedUpdate()
        {
            if (body != null) previousVelocity = body.linearVelocity;
        }

        internal static bool IsSurface(Transform surface)
        {
            if (surface.GetComponentInParent<SpaceWallRepair>()) return true;
            for (var parent = surface; parent; parent = parent.parent)
            {
                if (parent.name is "Cabin collisions" or "C wall damage preview" or "Beveled shelter shell") return true;
                if (parent.name == "Emergency shelter")
                    return surface.name is "Floor" or "Ceiling" || surface.name.Contains("_Wall");
            }
            return false;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (body == null || collision.contactCount == 0 || speed <= 0f) return;
            if (Attached) return;
            if (IsSurface(collision.collider.transform))
            {
                var contact = collision.GetContact(0);
                var facilities = NatureCalls.Network.Facilities.Current;
                if (facilities && facilities.IsSpawned)
                    facilities.AttachSpacePiece(transform, contact.point, contact.normal);
                else Attach(contact.point, contact.normal, Mess.Now);
                return;
            }
            var reflected = Vector3.Reflect(previousVelocity, collision.GetContact(0).normal);
            if (reflected.sqrMagnitude > .000001f) body.linearVelocity = reflected.normalized * speed;
        }
    }
}
