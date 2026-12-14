using System;
using System.Collections.Generic;
using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Core;
using NatureCalls.Player;
using Unity.Netcode;
using UnityEngine;

namespace NatureCalls.Network
{
    public sealed class WaterSync : PlayerSync
    {
        private Item[] items => Facilities.Current != null ? Facilities.Current.items : null;
        public bool RequestPourBucket(Bucket bucket, Vector3? point = null)
        {
            if (!IsSpawned || !IsOwner || items == null || bucket.PickedUpBy != movement || !bucket.HasWater) return false;
            if (point.HasValue && !Map.MapRules.Current.Network) return false;
            int index = Array.IndexOf(items, bucket);
            if (index < 0) return false;
            PourBucketRpc(index, point.GetValueOrDefault(), point.HasValue);
            return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void PourBucketRpc(int index, Vector3 point, bool selected)
        {
            var host = ServerFacilities();
            if (host == null || GetComponent<ToiletingSync>().Active || GetComponent<CleaningSync>().Active || index < 0 || index >= host.items.Length ||
                index >= host.SharedItems.Count || host.items[index] is not Bucket bucket) return;
            var state = host.SharedItems[index];
            if (state.Mode != ItemSnapshot.Carried || state.Carrier != OwnerClientId) return;
            bool poured = selected ? Map.MapRules.Current.Network && bucket.PourAt(movement, point, host.RemoveMess, host.RinseMess) : bucket.Pour(movement, host.RemoveMess);
            if (!poured) return;
            host.PublishShared();
        }

        private void Update() { if (IsSpawned) TickWater(); }
        internal void Cancel() => waterTarget = null;

        private IInteractable waterTarget;
        private float waterBegan, waterHeartbeat;
        public void RequestWater(IInteractable target, byte command)
        {
            if (!IsSpawned || !IsOwner || Facilities.Current == null) return;
            int id = target == null ? -1 : Facilities.Current.SharedInteractables.IndexOf(target);
            WaterRpc(id, command);
        }
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void WaterRpc(int id, byte command)
        {
            var host = ServerFacilities();
            if (host == null || !Map.MapRules.Current.Network) { waterTarget = null; return; }
            var target = id >= 0 && id < host.SharedInteractables.Count ? host.SharedInteractables[id] : null;
            var context = new InteractionContext(movement, OwnerClientId, false, null, GetComponent<ToiletingSync>().Active || posture.IsResting);
            if (command == 3) { if (target is Toilet toilet && toilet.CanInteract(context)) toilet.Plunge(movement); return; }
            if (command == 2) { waterTarget = null; return; }
            if (command == 0)
            {
                if (target == waterTarget && target is ToiletFlushButton flush && WaterAction.CanHold(target, context)) flush.Toilet.Flush(Time.time - waterBegan);
                waterTarget = null; host.PublishShared(); return;
            }
            if (command != 1 || !WaterAction.CanHold(target, context)) { waterTarget = null; return; }
            if (waterTarget != target) { waterTarget = target; waterBegan = Time.time; }
            waterHeartbeat = Time.time;
        }
        private void TickWater()
        {
            if (!IsServer || waterTarget == null) return;
            var context = new InteractionContext(movement, OwnerClientId, false, null, GetComponent<ToiletingSync>().Active || posture.IsResting);
            if (Time.time - waterHeartbeat > .35f || !WaterAction.CanHold(waterTarget, context)) { waterTarget = null; return; }
            WaterAction.Advance(waterTarget, context, Time.deltaTime);
        }
    }
}
