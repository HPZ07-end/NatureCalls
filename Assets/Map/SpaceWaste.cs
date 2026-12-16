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
        private readonly Dictionary<Transform, float> urineShares = new();
        private SpacePracticeRound round;

        internal float Share(Transform piece) => urineShares.TryGetValue(piece, out float amount) ? amount : 0;

        public bool SuctionPiece(Transform piece, Movement player, bool replica = false)
        {
            if (piece == null || piece.parent != transform || player == null) return false;
            var body = piece.GetComponent<Rigidbody>();
            if (body == null || body.isKinematic && !replica) return false;
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                body.isKinematic = true;
            }
            if (IsUrine && urineShares.TryGetValue(piece, out var amount))
            {
                urineShares.Remove(piece);
                if (round != null) round.AddCollectedUrine(amount);
            }
            foreach (var collider in piece.GetComponentsInChildren<Collider>()) collider.enabled = false;
            if (player.Controlled && player.TryGetComponent<SpacePracticeNeeds>(out var needs)) needs.SuctionCount++;
            StartCoroutine(SuctionPieceAnimation(piece, player));
            return true;
        }

        private IEnumerator SuctionPieceAnimation(Transform piece, Movement player)
        {
            var start = piece.position;
            var originalScale = piece.localScale;
            float elapsed = 0f;
            while (elapsed < .65f && piece != null && player != null)
            {
                elapsed += Time.deltaTime;
                float phase = Mathf.Clamp01(elapsed / .65f);
                var target = player.ViewOrigin + player.ViewRotation * new Vector3(.22f, -.22f, .38f);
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
            result.IsUrine = urine; result.StoolKind = kind;
            foreach (var candidate in FindObjectsByType<SpacePracticeRound>(FindObjectsSortMode.None))
                if (candidate.gameObject.scene == player.gameObject.scene) { result.round = candidate; break; }
            var origin = player.ViewOrigin + player.ViewRotation * Vector3.forward * .8f - Vector3.up * .35f;
            var colliders = new List<Collider>();
            int count = urine || kind == StoolKind.Loose ? 3 : 1;
            for (int i = 0; i < count; i++)
            {
                float size = count == 3 ? (i == 2 ? .24f : .13f) : (kind == StoolKind.Soft ? .4f : .3f);
                var piece = CreateVisual(urine, kind, size);
                piece.name = urine ? "Urine sphere " + (i + 1) : kind + " stool " + (i + 1);
                piece.transform.SetParent(group.transform, false);
                if (urine) result.urineShares[piece.transform] = Mathf.Max(0f, urineAmount) * (i == 2 ? .5f : .25f);
                piece.transform.position = origin + player.transform.right * ((i - 1) * .23f);
                var collider = piece.AddComponent<SphereCollider>();
                collider.radius = size * .5f;
                var body = piece.AddComponent<Rigidbody>();
                body.useGravity = false; body.linearDamping = 0f; body.angularDamping = .2f;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                var direction = player.ViewRotation * (Vector3.forward + new Vector3((i - 1) * .32f, (i == 1 ? .25f : -.12f), 0));
                piece.AddComponent<SpaceWasteBounce>().StartDrifting(direction.normalized * .15f);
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

    /// <summary>Local placeholder tool for cleaning floating space-prototype waste.</summary>
    public sealed class SpaceVacuum : SpaceRepairItem
    {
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
            var shape = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            shape.name = "Vacuum placeholder";
            shape.transform.SetParent(tool.transform, false);
            shape.transform.localScale = new Vector3(.16f, .22f, .16f);
            shape.transform.localRotation = Quaternion.Euler(90, 0, 0);
            var hammerRenderer = hammer.GetComponentInChildren<Renderer>(true);
            if (hammerRenderer != null) shape.GetComponent<Renderer>().sharedMaterial = hammerRenderer.sharedMaterial;
            Destroy(shape.GetComponent<Collider>());
            var collider = tool.AddComponent<SphereCollider>(); collider.radius = .23f;
            var item = tool.AddComponent<SpaceVacuum>(); item.PromptLabel = "拾取吸取装置"; item.PickupContainer = container;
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
                var waste = hit.collider.GetComponentInParent<SpaceWaste>();
                if (waste == null) return false;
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

    /// <summary>Reflect drifting waste at obstacles without losing its zero-gravity speed.</summary>
    public sealed class SpaceWasteBounce : MonoBehaviour
    {
        private Rigidbody body;
        private Vector3 previousVelocity;
        private float speed;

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

        private void OnCollisionEnter(Collision collision)
        {
            if (body == null || collision.contactCount == 0 || speed <= 0f) return;
            var reflected = Vector3.Reflect(previousVelocity, collision.GetContact(0).normal);
            if (reflected.sqrMagnitude > .000001f) body.linearVelocity = reflected.normalized * speed;
        }
    }
}
