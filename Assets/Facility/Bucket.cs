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
            var mess = MessSinkRegistry.Current;
            var heavy = System.Array.Find(FindObjectsByType<Mess>(FindObjectsSortMode.None), value =>
                (value.Kind == MessKind.Accident || value.Kind == MessKind.Vomit || value.Kind == MessKind.Dropping) &&
                (value.transform.position - floor.point).sqrMagnitude <= .55f * .55f);
            if (heavy != null)
            {
                if (removeSharedMess != null) removeSharedMess(heavy.Index);
                else mess.RemoveMess(heavy.Index);
            }
            mess.AddMess(MessKind.Puddle, floor.point);
            SetFilled(false);
            return true;
        }
    }
}
