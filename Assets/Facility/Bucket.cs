using NatureCalls.Core;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Facility
{
    public sealed class Bucket : PlaceableItem, ISharedFacilityState
    {
        public bool HasWater { get; private set; }
        public int SharedEntryCount => 1;
        public SharedFacilityValue ReadShared(int index) => new((ushort)(HasWater ? 1 : 0));
        public void ApplyShared(int index, SharedFacilityValue value) => HasWater = value.State != 0;
        public void ReleaseOwner(ulong clientId) { }
        public void SetFilled(bool value) => HasWater = value;

        public bool Pour(Movement player, System.Action<int> removeSharedMess = null)
        {
            if (!HasWater || PickedUpBy != player || player == null || MessSinkRegistry.Current == null) return false;
            var origin = player.transform.position + player.transform.forward * .95f + Vector3.up * .47f;
            if (!Physics.Raycast(origin, Vector3.down, out var floor, .73f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) || floor.normal.y < .95f) return false;
            return PourOnSurface(player, floor.point, removeSharedMess);
        }

        /// <summary>Palace hand selection supplies the surface; the authority rechecks distance and ground.</summary>
        public bool PourAt(Movement player, Vector3 point, System.Action<int> removeSharedMess = null)
        {
            if (!HasWater || player == null || PickedUpBy != player || MessSinkRegistry.Current == null) return false;
            var delta = point - player.transform.position;
            if (!(Vector3.ProjectOnPlane(delta, Vector3.up).sqrMagnitude <= NeedsRules.InteractionDistance * NeedsRules.InteractionDistance) ||
                !(Mathf.Abs(delta.y) <= .65f) ||
                !Physics.Raycast(point + Vector3.up * .15f, Vector3.down, out var floor, .3f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) || floor.normal.y < .95f || floor.collider.GetComponentInParent<Movement>() != null) return false;
            var sight = floor.point + Vector3.up * .04f - player.ViewOrigin;
            if (Physics.RaycastAll(player.ViewOrigin, sight.normalized, sight.magnitude, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) is { } hits)
                foreach (var hit in hits)
                    if (!hit.transform.IsChildOf(player.transform) && hit.collider != floor.collider && hit.collider.GetComponentInParent<Mess>() == null) return false;
            return PourOnSurface(player, floor.point, removeSharedMess);
        }

        private bool PourOnSurface(Movement player, Vector3 point, System.Action<int> removeSharedMess)
        {
            var mess = MessSinkRegistry.Current;
            var heavy = System.Array.Find(FindObjectsByType<Mess>(FindObjectsSortMode.None), value =>
                (value.Kind == MessKind.Accident || value.Kind == MessKind.Vomit || value.Kind == MessKind.Dropping) &&
                (value.transform.position - point).sqrMagnitude <= .55f * .55f);
            if (heavy != null)
            {
                if (removeSharedMess != null) removeSharedMess(heavy.Index);
                else mess.RemoveMess(heavy.Index);
            }
            mess.AddMess(MessKind.Puddle, point);
            SetFilled(false);
            return true;
        }
    }
}
