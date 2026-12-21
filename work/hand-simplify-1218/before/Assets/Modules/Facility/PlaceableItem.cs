using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Facility
{
    public interface IPlaceableItem
    {
        bool Place(Movement player);
    }

    [RequireComponent(typeof(BoxCollider))]
    public class PlaceableItem : Item, IPlaceableItem
    {
        public bool FloorOnly;

        public override bool Owns(Transform hit) => base.Owns(hit) ||
            (TryGetComponent<PalaceShelf>(out var shelf) && shelf.OnShelf && hit == shelf.Pull);

        public override bool CanPickupForHand(Movement player) => base.CanPickupForHand(player) &&
            (!TryGetComponent<PalaceShelf>(out var shelf) || shelf.Allows(player));

        // A carried table loses its collider. Release the pieces resting on it on the authority only.
        internal void ReleaseContents()
        {
            var shared = Network.Facilities.Current;
            if (shared != null && !shared.IsServer) return;
            var table = GetComponent<BoxCollider>().bounds;
            var top = table.center + Vector3.up * table.extents.y;
            var area = new Vector3(table.extents.x,.12f,table.extents.z);
            foreach (var hit in Physics.OverlapBox(top, area, Quaternion.identity,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (!hit.TryGetComponent<PlaceableItem>(out var item) || item.FloorOnly ||
                    item.IsPickedUp || item.Stored || Mathf.Abs(hit.bounds.min.y-table.max.y)>.09f ||
                    !table.Contains(new Vector3(hit.bounds.center.x,table.center.y,hit.bounds.center.z))) continue;
                if (hit.attachedRigidbody != null && !hit.attachedRigidbody.isKinematic) continue;
                item.ApplySharedThrow(item.transform.position,item.transform.rotation,Vector3.zero,true);
                if (shared != null) shared.TrackFallingItem(item);
            }
        }

        public bool Place(Movement player)
        {
            if (player == null || PickedUpBy != player) return false;
            var shape = GetComponent<BoxCollider>();
            var yaw = Quaternion.Euler(0, player.transform.eulerAngles.y, 0);
            var half = Vector3.Scale(shape.size, transform.lossyScale) * .5f;
            var center = Vector3.Scale(shape.center, transform.lossyScale);
            var ahead = yaw * Vector3.forward;
            var position = player.transform.position + ahead * Mathf.Max(.78f, half.z + .51f);
            var ray = new Ray(position + Vector3.up * (FloorOnly ? .28f : 1.24f), Vector3.down);
            if (!Physics.Raycast(ray, out var surface, FloorOnly ? .54f : 1.5f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) || surface.normal.y < .95f || surface.collider.GetComponentInParent<Movement>() != null)
                return false;

            var floor = surface.point;
            position.y = floor.y - center.y + half.y + .006f;
            var clearance = Vector3.Max(half - Vector3.one * .008f, Vector3.one * .004f);
            if (Physics.CheckBox(position + yaw * center, clearance, yaw, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore)) return false;

            ApplySharedRest(position, yaw);
            Physics.SyncTransforms();
            return true;
        }
    }
}
