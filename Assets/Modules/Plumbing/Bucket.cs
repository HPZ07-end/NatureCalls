using NatureCalls.Core;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Facility
{
    public sealed class Bucket : PlaceableItem, ISharedState
    {
        public float WaterLitres { get; private set; }
        public bool HasWater => WaterLitres > .001f;
        public int SharedEntryCount => 1;
        public SharedFacilityValue ReadShared(int index) => new((ushort)System.Math.Round(WaterLitres * 100));
        public void ApplyShared(int index, SharedFacilityValue value) => WaterLitres = value.State / 100f;
        public void ReleaseOwner(ulong clientId) { }
        public void SetFilled(bool value) => WaterLitres = value ? 3 : 0;

        public float AddWater(float amount) { float taken = Mathf.Clamp(amount, 0, 3 - WaterLitres); WaterLitres += taken; return taken; }
        public void TakeWater(float amount) => WaterLitres = Mathf.Max(0, WaterLitres - Mathf.Max(0, amount));

        public bool Pour(Movement player, System.Action<int> removeSharedMess = null)
        {
            if (!HasWater || PickedUpBy != player || player == null || MessSinkRegistry.Current == null) return false;
            var origin = player.transform.position + player.transform.forward * .95f + Vector3.up * .47f;
            if (!Physics.Raycast(origin, Vector3.down, out var floor, .73f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) || floor.normal.y < .95f) return false;
            return PourOnSurface(player, floor.point, removeSharedMess);
        }

        /// <summary>Hand selection supplies the surface; the authority rechecks distance and ground.</summary>
        public bool PourAt(Movement player, Vector3 point, System.Action<int> removeSharedMess = null, System.Action<int> rinseSharedMess = null)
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
            return PourOnSurface(player, floor.point, removeSharedMess, rinseSharedMess);
        }

        private bool PourOnSurface(Movement player, Vector3 point, System.Action<int> removeSharedMess, System.Action<int> rinseSharedMess = null)
        {
            if (Map.MapRules.Current.Network)
            {
                if (WaterLitres < .999f) return false;
                Archive.ArchiveTracker.Report(player, "Bucket");
                foreach (var value in FindObjectsByType<Mess>(FindObjectsSortMode.None))
                    if (value.Kind == MessKind.Backflow && Vector3.Distance(value.transform.position, point) < .65f)
                    { TakeWater(1); if (rinseSharedMess != null) rinseSharedMess(value.Index); else value.Rinse(); return true; }
                TakeWater(1); MessSinkRegistry.Current.AddMess(MessKind.Puddle, point); return true;
            }
            var mess = MessSinkRegistry.Current;
            var heavy = System.Array.Find(FindObjectsByType<Mess>(FindObjectsSortMode.None), value =>
                !value.Portion.Present && (value.Kind == MessKind.Accident || value.Kind == MessKind.Vomit || value.Kind == MessKind.Dropping) &&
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
