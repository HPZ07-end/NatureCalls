using NatureCalls.Facility;
using Unity.Netcode;
using UnityEngine;
namespace NatureCalls.Network
{
    public sealed partial class FacilitySync
    {
        private IInteractable waterTarget;
        private float waterBegan, waterHeartbeat;
        public void RequestPalaceWater(IInteractable target, byte command)
        {
            if (!IsSpawned || !IsOwner || Facilities.Current == null) return;
            int id = target == null ? -1 : Facilities.Current.SharedInteractables.IndexOf(target);
            PalaceWaterRpc(id, command);
        }
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void PalaceWaterRpc(int id, byte command)
        {
            var host = ServerFacilities();
            if (host == null || Map.PalaceRound.Current == null) { waterTarget = null; return; }
            var target = id >= 0 && id < host.SharedInteractables.Count ? host.SharedInteractables[id] : null;
            var context = new InteractionContext(movement, OwnerClientId, false, null, activeMode != 0 || posture.IsResting);
            if (command == 3) { if (target is Toilet toilet && toilet.CanInteract(context)) toilet.Plunge(movement); return; }
            if (command == 2) { waterTarget = null; return; }
            if (command == 0)
            {
                if (target == waterTarget && target is ToiletFlushButton flush && PalaceWaterAction.CanHold(target, context)) flush.Toilet.PalaceFlush(Time.time - waterBegan);
                waterTarget = null; host.PublishShared(); return;
            }
            if (command != 1 || !PalaceWaterAction.CanHold(target, context)) { waterTarget = null; return; }
            if (waterTarget != target) { waterTarget = target; waterBegan = Time.time; }
            waterHeartbeat = Time.time;
        }
        private void TickPalaceWater()
        {
            if (!IsServer || waterTarget == null) return;
            var context = new InteractionContext(movement, OwnerClientId, false, null, activeMode != 0 || posture.IsResting);
            if (Time.time - waterHeartbeat > .35f || !PalaceWaterAction.CanHold(waterTarget, context)) { waterTarget = null; return; }
            PalaceWaterAction.Advance(waterTarget, context, Time.deltaTime);
        }
    }
}
