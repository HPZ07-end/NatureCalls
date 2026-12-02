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
