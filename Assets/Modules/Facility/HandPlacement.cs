using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Facility
{
    /// <summary>Crosshair placement math shared by the local preview and the server re-validation.</summary>
    public static class HandPlacement
    {
        public const float DefaultDistance = 1.4f;
        public const float MaxDistance = 3.2f;
        private const float Gap = .008f;

        internal static bool PickupTakesPriority(Item item, RaycastHit? surface) =>
            item != null && (!surface.HasValue || Map.MapRules.Current.Palace);

        /// <summary>Collider envelope in the item's local space, so scale and child shapes stay honest.</summary>
        public static Bounds LocalBounds(Item item)
        {
            var transform = item.transform;
            var first = true;
            var local = default(Bounds);
            void Include(Vector3 world)
            {
                var point = transform.InverseTransformPoint(world);
                if (first) { local = new Bounds(point, Vector3.zero); first = false; }
                else local.Encapsulate(point);
            }
            foreach (var shape in item.GetComponentsInChildren<Collider>(true))
            {
                // Disabled colliders have empty world bounds while carried. Use their local geometry.
                Bounds b;
                if (shape is BoxCollider box) b = new Bounds(box.center, box.size);
                else if (shape is SphereCollider sphere) b = new Bounds(sphere.center, Vector3.one * (2 * sphere.radius));
                else if (shape is CapsuleCollider capsule)
                {
                    var size = Vector3.one * (2 * capsule.radius);
                    size[capsule.direction] = Mathf.Max(size[capsule.direction], capsule.height);
                    b = new Bounds(capsule.center, size);
                }
                else if (shape is MeshCollider mesh && mesh.sharedMesh != null) b = mesh.sharedMesh.bounds;
                else continue;
                for (int i = 0; i < 8; i++)
                    Include(shape.transform.TransformPoint(new Vector3(i % 2 == 0 ? b.min.x : b.max.x,
                        i / 2 % 2 == 0 ? b.min.y : b.max.y, i / 4 == 0 ? b.min.z : b.max.z)));
            }
            if (first)
                foreach (var filter in item.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.sharedMesh == null) continue;
                    var b = filter.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                        Include(filter.transform.TransformPoint(new Vector3(i % 2 == 0 ? b.min.x : b.max.x, i / 2 % 2 == 0 ? b.min.y : b.max.y, i / 4 == 0 ? b.min.z : b.max.z)));
                }
            if (first) local = new Bounds(Vector3.zero, Vector3.one * .16f);
            return local;
        }

        public static void Trace(Movement player, Ray ray, float reach, out Item pickable, out RaycastHit? surfaceHit)
        {
            pickable = null;
            surfaceHit = null;
            var rayHits = Physics.RaycastAll(ray, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            System.Array.Sort(rayHits, (a, b) => a.distance.CompareTo(b.distance));
            Collider front = null;
            foreach (var hit in rayHits)
            {
                if (hit.collider == null || hit.transform.IsChildOf(player.transform)) continue;
                var item = hit.collider.GetComponentInParent<Item>();
                if (item != null)
                {
                    if (item.PickedUpBy != null) continue;
                    if (pickable == null)
                    {
                        if (!item.CanPickupForHand(player)) break;
                        pickable = item;
                        front = hit.collider;
                        continue;
                    }
                    continue;
                }
                if (hit.collider.isTrigger) continue;
                if (hit.collider.GetComponentInParent<InteractableComponent>() != null && !Cooktop(hit)) break;
                if (pickable == null) surfaceHit = hit;
                else
                {
                    // Measure the gap behind the object, independent of its thickness.
                    var nearest = front is MeshCollider { convex: false } ? front.bounds.ClosestPoint(hit.point) : front.ClosestPoint(hit.point);
                    if ((nearest - hit.point).sqrMagnitude <= .06f * .06f) surfaceHit = hit;
                }
                break;
            }
        }

        public static bool Cooktop(RaycastHit hit) => hit.normal.y > .95f &&
            hit.collider is BoxCollider && hit.collider.TryGetComponent<FixtureSwitch>(out var fixture) && fixture.IsCooktop;

        // The grouped pans have an off-centre pivot. Fit the entire footprint to
        // the top, including when picked up sideways from the kitchen worktable.
        public static bool FitCookware(Item item, BoxCollider stove, Vector3 target,
            out Vector3 position, out Quaternion rotation)
        {
            var bounds = LocalBounds(item);
            var scale = item.transform.lossyScale;
            var half = Vector3.Scale(bounds.extents, scale);
            rotation = stove.transform.rotation;
            var support = Vector3.Scale(stove.size, stove.transform.lossyScale) * .5f;
            var margin = support - half - Vector3.one * .015f;
            var offset = Quaternion.Inverse(rotation) * (target - stove.bounds.center);
            offset.x = Mathf.Clamp(offset.x, -margin.x, margin.x);
            offset.z = Mathf.Clamp(offset.z, -margin.z, margin.z);
            offset.y = support.y + half.y + Gap;
            position = stove.bounds.center + rotation * (offset - Vector3.Scale(bounds.center, scale));
            return margin.x >= 0 && margin.z >= 0 && Validate(item, item.PickedUpBy, position, rotation, out _);
        }

        /// <summary>Snap to the hit point when a surface exists, otherwise use a fixed distance in front of the crosshair.</summary>
        public static bool TryCompute(Item item, Movement player, Ray aim, RaycastHit? contact,
            out Vector3 position, out Quaternion rotation, out string reason)
        {
            position = default; rotation = Quaternion.identity; reason = "";
            if (item == null || player == null) { reason = "没有可放置的物品"; return false; }
            var bounds = LocalBounds(item);
            var scale = item.transform.lossyScale;
            scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            var center = Vector3.Scale(bounds.center, scale);
            var half = Vector3.Scale(bounds.extents, scale);
            var yaw = Quaternion.Euler(0, player.transform.eulerAngles.y, 0);
            if (contact.HasValue)
            {
                var hit = contact.Value;
                if (item.name == "Cookware" && Cooktop(hit))
                {
                    if (!FitCookware(item, (BoxCollider)hit.collider, hit.point, out position, out rotation))
                    {
                        reason = "灶台上没有足够空间";
                        return false;
                    }
                    return Validate(item, player, position, rotation, out reason);
                }
                var normal = hit.normal.sqrMagnitude > .000001f ? hit.normal.normalized : Vector3.up;
                if (normal.y < -.5f) { reason = "无法放置在朝下的表面"; return false; }
                rotation = Quaternion.FromToRotation(Vector3.up, normal) * yaw;
                float support = Mathf.Abs(Vector3.Dot(normal, rotation * Vector3.right)) * half.x +
                    Mathf.Abs(Vector3.Dot(normal, rotation * Vector3.up)) * half.y +
                    Mathf.Abs(Vector3.Dot(normal, rotation * Vector3.forward)) * half.z;
                position = hit.point + normal * (support + Gap) - rotation * center;
            }
            else
            {
                rotation = yaw;
                position = aim.origin + aim.direction * DefaultDistance - rotation * center;
            }
            return Validate(item, player, position, rotation, out reason);
        }

        public static bool Validate(Item item, Movement player, Vector3 position, Quaternion rotation, out string reason)
        {
            reason = "";
            if (item == null || player == null) { reason = "没有可放置的物品"; return false; }
            if (item.PickedUpBy != player) { reason = "物品不在手中"; return false; }
            if (!Finite(position) || !Finite(rotation)) { reason = "放置位置无效"; return false; }
            if (Vector3.Distance(player.transform.position, position) > MaxDistance) { reason = "超出放置距离"; return false; }
            var bounds = LocalBounds(item);
            var scale = item.transform.lossyScale;
            scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            if (item is PlaceableItem { FloorOnly: true } || item is StepStool)
            {
                if (!Physics.Raycast(position + Vector3.up * .5f, Vector3.down, out var support, 2f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || support.normal.y < .95f)
                {
                    reason = "该物品只能平放在地面";
                    return false;
                }
            }
            var center = position + rotation * Vector3.Scale(bounds.center, scale);
            var extent = Vector3.Scale(bounds.extents, scale);
            var half = new Vector3(Mathf.Max(.004f, extent.x - .008f), Mathf.Max(.004f, extent.y - .008f), Mathf.Max(.004f, extent.z - .008f));
            foreach (var hit in Physics.OverlapBox(center, half, rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit == null || hit.transform.IsChildOf(player.transform) || hit.transform.IsChildOf(item.transform) ||
                    hit.TryGetComponent<PalaceItem>(out var prize) && prize.Harmless) continue;
                reason = "此处无法放置：" + hit.name + " 阻挡";
                return false;
            }
            return true;
        }

        private static bool Finite(Vector3 value) => float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
        private static bool Finite(Quaternion value) =>
            float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z) && float.IsFinite(value.w);
    }
}
