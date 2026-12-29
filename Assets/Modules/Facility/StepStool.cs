using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Facility
{
    /// <summary>A step stool shared through the map's normal item snapshots.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class StepStool : Item, IPlaceableItem
    {
        public override Vector3 AimPoint => transform.position + Vector3.up * .25f;

        public override bool CanPickupForHand(Movement player)
        {
            if (!base.CanPickupForHand(player)) return false;
            var bounds = GetComponent<BoxCollider>().bounds;
            foreach (var other in FindObjectsByType<Movement>(FindObjectsSortMode.None))
            {
                var foot = other.transform.position;
                if (foot.x >= bounds.min.x && foot.x <= bounds.max.x && foot.z >= bounds.min.z &&
                    foot.z <= bounds.max.z && Mathf.Abs(foot.y - bounds.max.y) <= .18f) return false;
            }
            return true;
        }

        public bool Place(Movement player)
        {
            if (player == null || PickedUpBy != player) return false;
            var yaw = Quaternion.Euler(0, player.transform.eulerAngles.y, 0);
            var origin = player.transform.position + yaw * (Vector3.forward * .90f) + Vector3.up * .57f;
            if (!Physics.Raycast(origin, Vector3.down, out var hit, 1.1f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) || hit.normal.y < .95f || Mathf.Abs(hit.point.y - player.transform.position.y) > .23f)
                return false;

            var shape = GetComponent<BoxCollider>();
            var position = hit.point + Vector3.up * .004f;
            var clearance = shape.size * .5f - Vector3.one * .008f;
            if (Physics.CheckBox(position + yaw * shape.center, clearance, yaw, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore)) return false;

            ReleaseAt(position, yaw);
            Archive.ArchiveTracker.Report(player, "StepStool");
            Physics.SyncTransforms();
            return true;
        }

        public static bool FindSupport(Movement player, out float top)
        {
            top = 0f;
            var foot = player.transform.position;
            foreach (var hit in Physics.RaycastAll(foot + Vector3.up * .12f, Vector3.down, .30f,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (!(hit.collider.GetComponentInParent<StepStool>() is { IsPickedUp: false })) continue;
                if (hit.normal.y < .90f) continue;
                top = hit.point.y;
                return true;
            }
            return false;
        }
    }
}
