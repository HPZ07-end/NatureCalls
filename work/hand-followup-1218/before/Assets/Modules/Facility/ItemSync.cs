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
    // Snapshots are published by the server-owned Facilities object.
    public struct ItemSnapshot : INetworkSerializeByMemcpy, IEquatable<ItemSnapshot>
    {
        public const byte OnMap = 0, Carried = 1, Flying = 2, Landed = 3, Stored = 4;
        public int Uses;
        public byte Mode; // OnMap (untouched), Carried, Flying (simulated by Simulator), Landed (at rest after a throw)
        public ulong Carrier;
        public byte Hand; // 0 = left, 1 = right; meaningful while Carried
        // Client id + 1 of the player whose machine simulates a flying roll; 0 when no one does.
        public ulong Simulator;
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 Velocity;

        public bool Equals(ItemSnapshot other) => Uses == other.Uses && Mode == other.Mode && Carrier == other.Carrier && Hand == other.Hand && Simulator == other.Simulator &&
            Position == other.Position && Rotation == other.Rotation && Velocity == other.Velocity;
        public override bool Equals(object obj) => obj is ItemSnapshot other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Mode, Carrier, Hand, Simulator, Position, Rotation, Velocity);
    }
    public sealed class ItemSync : PlayerSync
    {
        private Item[] items => Facilities.Current != null ? Facilities.Current.items : null;
        private float nextVacuum;
        internal void UseSpaceVacuum()
        {
            if (!IsSpawned || !IsOwner || !Map.MapRules.Current.Space || Time.time < nextVacuum) return;
            nextVacuum = Time.time + .1f;
            VacuumRpc(movement.Pitch);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void VacuumRpc(float pitch)
        {
            var host = ServerFacilities();
            if (!host || !Map.MapRules.Current.Space || !host.Vacuum || host.Vacuum.PickedUpBy != movement ||
                !float.IsFinite(pitch) || GetComponent<NeedsSync>().SpaceHealth <= 0) return;
            var tool = host.Vacuum;
            var direction = Quaternion.Euler(Mathf.Clamp(pitch, -movement.PitchLimit, movement.PitchLimit),
                movement.transform.eulerAngles.y, 0) * Vector3.forward;
            tool.TrySuction(movement, new Ray(movement.ViewOrigin, direction), host);
        }

        internal void ReleaseSpaceTool(Item tool, float held)
        {
            if (!IsSpawned || !IsOwner || !Map.MapRules.Current.Space || tool.PickedUpBy != movement) return;
            int index = Array.IndexOf(items, tool);
            if (index < 0) return;
            var position = movement.ViewOrigin + movement.ViewRotation * new Vector3(.3f, -.3f, .65f);
            var rotation = movement.ViewRotation * (tool.name == "Steel plate" ? Quaternion.Euler(90, 0, 0) :
                tool.name == "Hammer" ? Quaternion.Euler(0, 90, 0) : Quaternion.identity);
            if (tool.TryGetComponent<HeldItemVisual>(out var visual) && visual.TryGetSpaceDropPose(out var point, out var pose))
            {
                position = point;
                rotation = pose;
            }
            ReleaseSpaceToolRpc(index, position, rotation, movement.Pitch, held);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ReleaseSpaceToolRpc(int index, Vector3 position, Quaternion rotation, float pitch, float held)
        {
            var host = ServerFacilities();
            if (!host || !Map.MapRules.Current.Space || index < 0 || index >= host.items.Length ||
                host.items[index] is not Item tool || (tool is not SpaceRepairItem && tool is not SpaceAED) || tool.PickedUpBy != movement ||
                GetComponent<NeedsSync>().SpaceHealth <= 0 || !float.IsFinite(held) || !float.IsFinite(pitch) ||
                !(Mathf.Abs(Quaternion.Dot(rotation, rotation) - 1f) < .01f)) return;
            var throwable = tool as SpaceRepairItem;
            bool launch = throwable != null && held >= .25f;
            var direction = Quaternion.Euler(Mathf.Clamp(pitch, -movement.PitchLimit, movement.PitchLimit),
                movement.transform.eulerAngles.y, 0) * Vector3.forward;
            if (launch) position = movement.ViewOrigin + direction * .85f;
            if (!((position - movement.ViewOrigin).sqrMagnitude < 2.25f) || !SpaceRepairItem.CanRestAt(tool, position, rotation) ||
                Physics.Linecast(movement.ViewOrigin, position, ~0, QueryTriggerInteraction.Ignore))
            {
                BlockedSpaceDropRpc();
                return;
            }
            CancelSpaceRepair();
            if (launch)
            {
                tool.transform.rotation = rotation;
                if (!throwable.LaunchInZeroGravity(movement, position, direction, Mathf.Clamp01((held - .25f) / 1.25f))) return;
            }
            else tool.ApplySharedRest(position, rotation);
            host.SharedItems[index] = Facilities.Snapshot(tool, launch ? ItemSnapshot.Flying : ItemSnapshot.Landed, 0);
            if (!launch) SpacePlacedRpc();
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void SpacePlacedRpc()
        {
            if (TryGetComponent<NatureCalls.Input.PlayerInput>(out var input)) input.SpacePlacements++;
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void BlockedSpaceDropRpc() => GetComponent<Map.SpacePracticeNeeds>()?.Notify("空间不足，请调整工具位置");

        private Map.SpaceWallRepair repairing;
        private float startedRepair, lastRepair, nextHold;
        private bool sentHold;

        internal void RequestSpaceRepair(Map.SpaceWallRepair wall, bool pressed, bool held)
        {
            if (!IsOwner || !IsSpawned || !Map.MapRules.Current.Space) return;
            bool align = wall && pressed && wall.CarryingPlate(movement);
            bool hammer = wall && held && wall.PlateAligned && wall.Hammer.PickedUpBy == movement;
            if (!align && !hammer && !sentHold) return;
            if (hammer && sentHold && Time.time < nextHold) return;
            sentHold = hammer;
            nextHold = Time.time + .1f;
            RepairSpaceRpc(align, hammer);
        }

        private void CancelSpaceRepair()
        {
            if (repairing) repairing.SetProgress(0);
            repairing = null;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RepairSpaceRpc(bool align, bool hammer)
        {
            if (!Map.MapRules.Current.Space) return;
            var host = ServerFacilities();
            var wall = host ? host.LeakingWall : null;
            var context = new InteractionContext(movement, OwnerClientId, false, null);
            if (!wall || !wall.CanInteract(context) || GetComponent<NeedsSync>().SpaceHealth <= 0)
            { CancelSpaceRepair(); return; }
            if (align && wall.AlignPlate(context)) host.SpaceWallChanged();
            if (!hammer || !wall.PlateAligned || wall.Hammer.PickedUpBy != movement)
            { CancelSpaceRepair(); return; }
            if (repairing != wall || Time.time - lastRepair > .4f) startedRepair = Time.time;
            repairing = wall;
            lastRepair = Time.time;
            float progress = (Time.time - startedRepair) / wall.HoldSeconds;
            wall.SetProgress(progress);
            if (progress < 1) return;
            host.TickBeforeRepair();
            wall.Perform(context);
            CancelSpaceRepair();
            host.SpaceWallChanged();
        }

        internal void RequestSpaceOxygen()
        {
            if (IsOwner && IsSpawned && Map.MapRules.Current.Space) OxygenRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void OxygenRpc()
        {
            if (Map.MapRules.Current.Space && LobbyRoom.Current && LobbyRoom.Current.RoundRemaining > 0)
                ServerFacilities()?.ProduceSpaceOxygen(movement);
        }

        public bool RequestPickup(Item roll) => RequestPickup(roll, HandSide.Right, false);
        public bool RequestPickup(Item roll, HandSide hand) => RequestPickup(roll, hand, false);
        public bool RequestPickupToSlot(Item roll, HandSide hand) => RequestPickup(roll, hand, true);
        private bool RequestPickup(Item roll, HandSide hand, bool perSlot)
        {
            if (!IsSpawned || !IsOwner || items == null) return false;
            var index = Array.IndexOf(items, roll);
            if (index < 0) return false;
            PickupItemRpc(index, (byte)hand, perSlot);
            return true;
        }

        // A thrown roll belongs to the thrower until it lands: the thrower's machine simulates it right away
        // (no round trip), streams its motion through the host, and hands it back once it comes to rest.
        public bool RequestThrow(Item roll, Vector3 direction)
        {
            if (roll is IPlaceableItem) return RequestPlaceItem(roll);
            if (!IsSpawned || !IsOwner || items == null) return false;
            var index = Array.IndexOf(items, roll);
            if (index < 0 || !roll.Throw(movement, direction)) return false;
            ReportItemRelease(index, roll);
            return true;
        }

        public bool RequestDrop(Item item, Vector3 position, Vector3 velocity = default)
        {
            if (!IsSpawned || !IsOwner || items == null || !Map.MapRules.Current.Gait) return false;
            int index = Array.IndexOf(items, item);
            if (index < 0 || !item.Drop(movement, position, velocity)) return false;
            ReportItemRelease(index, item);
            return true;
        }

        private void ReportItemRelease(int index, Item item)
        {
            var body = item.GetComponent<Rigidbody>();
            ThrowItemRpc(index, item.transform.position, item.transform.rotation, body != null ? body.linearVelocity : Vector3.zero);
        }

        public bool RequestPlaceItem(Item item)
        {
            if (!IsSpawned || !IsOwner || items == null || item.PickedUpBy != movement || item is not IPlaceableItem) return false;
            var index = Array.IndexOf(items, item);
            if (index < 0) return false;
            PlaceItemRpc(index);
            return true;
        }

        /// <summary>Active-hand placement: the client only sends a preview target; the server re-validates and commits it.</summary>
        public bool RequestPlaceItemAt(Item item, Vector3 position, Quaternion rotation)
        {
            if (!IsSpawned || !IsOwner || items == null || item == null || item.PickedUpBy != movement) return false;
            int index = Array.IndexOf(items, item);
            if (index < 0 || !HandPlacement.Validate(item, movement, position, rotation, out _)) return false;
            PlaceItemAtRpc(index, position, rotation);
            return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void PlaceItemAtRpc(int index, Vector3 position, Quaternion rotation)
        {
            var host = ServerFacilities();
            if (host == null || index < 0 || index >= host.items.Length || index >= host.SharedItems.Count) return;
            var state = host.SharedItems[index];
            if (state.Mode != ItemSnapshot.Carried || state.Carrier != OwnerClientId) return;
            var item = host.items[index];
            if (!HandPlacement.Validate(item, movement, position, rotation, out _)) return;
            item.ApplySharedRest(position, rotation);
            Physics.SyncTransforms();
            host.SharedItems[index] = Facilities.Snapshot(item, ItemSnapshot.Landed, 0);
        }

        /// <summary>Active-hand throw: the owner predicts the flight locally, then streams it to the authority.</summary>
        public bool RequestThrowWithVelocity(Item item, Vector3 position, Vector3 velocity)
        {
            if (!IsSpawned || !IsOwner || items == null || item == null || item.PickedUpBy != movement) return false;
            if (velocity.sqrMagnitude > 400f || (position - movement.ViewOrigin).sqrMagnitude > 9f) return false;
            int index = Array.IndexOf(items, item);
            if (index < 0 || !item.ThrowWithVelocity(movement, position, velocity)) return false;
            ReportItemRelease(index, item);
            return true;
        }

        [Rpc(SendTo.Server)]
        private void PlaceItemRpc(int index, RpcParams rpc = default)
        {
            var host = ServerFacilities();
            if (rpc.Receive.SenderClientId != OwnerClientId || host == null || index < 0 ||
                index >= host.items.Length || index >= host.SharedItems.Count || host.items[index] is not IPlaceableItem placeable) return;
            var state = host.SharedItems[index];
            if (state.Mode != ItemSnapshot.Carried || state.Carrier != OwnerClientId || !placeable.Place(movement)) return;
            host.SharedItems[index] = Facilities.Snapshot(host.items[index], ItemSnapshot.Landed, 0);
        }

        /// <summary>A walker's machine kicks a resting hard stool: it simulates the flight like a throw and the host relays it.</summary>
        public bool RequestKick(Item roll, Vector3 velocity)
        {
            if (!IsSpawned || !IsOwner || items == null) return false;
            var index = Array.IndexOf(items, roll);
            if (index < 0 || roll.IsPickedUp || roll.Stored) return false;
            roll.ApplySharedThrow(roll.transform.position + Vector3.up * .03f, roll.transform.rotation, velocity, true);
            KickItemRpc(index, roll.transform.position, roll.transform.rotation, velocity);
            return true;
        }

        [Rpc(SendTo.Server)]
        private void KickItemRpc(int index, Vector3 position, Quaternion rotation, Vector3 velocity, RpcParams rpc = default)
        {
            var host = ServerFacilities();
            if (rpc.Receive.SenderClientId != OwnerClientId || host == null || index < 0 || index >= host.items.Length ||
                index >= host.SharedItems.Count) return;
            var state = host.SharedItems[index];
            if (state.Mode != ItemSnapshot.OnMap && state.Mode != ItemSnapshot.Landed) return;
            if (!IsOwnedByServer) host.items[index].FollowShared(position, rotation, velocity);
            var flying = Moving(ItemSnapshot.Flying, OwnerClientId + 1, position, rotation, velocity);
            flying.Uses = state.Uses;
            host.SharedItems[index] = flying;
        }

        [Rpc(SendTo.Server)]
        private void PickupItemRpc(int index, byte hand, bool perSlot, RpcParams rpc = default)
        {
            var host = ServerFacilities();
            if (rpc.Receive.SenderClientId != OwnerClientId || host == null || index < 0 || index >= host.items.Length ||
                index >= host.SharedItems.Count) return;
            var roll = host.items[index];
            if (Map.MapRules.Current.Space && ((roll is not SpaceRepairItem && roll is not SpaceAED) || GetComponent<NeedsSync>().SpaceHealth <= 0)) return;
            var side = hand == (byte)HandSide.Left ? HandSide.Left : HandSide.Right;
            if (perSlot ? !roll.PickupForSlot(movement, side) : !roll.Pickup(movement, side)) return;
            host.SharedItems[index] = Facilities.Snapshot(roll, 1, OwnerClientId);
        }

        [Rpc(SendTo.Server)]
        private void ThrowItemRpc(int index, Vector3 position, Quaternion rotation, Vector3 velocity, RpcParams rpc = default)
        {
            var host = ServerFacilities();
            if (rpc.Receive.SenderClientId != OwnerClientId || host == null || index < 0 || index >= host.items.Length ||
                index >= host.SharedItems.Count) return;
            var state = host.SharedItems[index];
            if (state.Mode != ItemSnapshot.Carried || state.Carrier != OwnerClientId) return;
            var roll = host.items[index];
            if (Map.MapRules.Current.Space) return;
            if (!float.IsFinite(velocity.x) || !float.IsFinite(velocity.y) || !float.IsFinite(velocity.z) ||
                velocity.sqrMagnitude > 400f || (position - movement.ViewOrigin).sqrMagnitude > 16f) return;
            if (!IsOwnedByServer) roll.FollowShared(position, rotation, velocity);
            var flying = Moving(ItemSnapshot.Flying, OwnerClientId + 1, position, rotation, velocity);
            flying.Uses = state.Uses;
            host.SharedItems[index] = flying;
        }

        // The simulating player reports the flight; the host relays it to everyone else.
        [Rpc(SendTo.Server)]
        private void ItemMotionRpc(int index, Vector3 position, Quaternion rotation, Vector3 velocity, bool landed, RpcParams rpc = default)
        {
            var host = ServerFacilities();
            if (rpc.Receive.SenderClientId != OwnerClientId || host == null || index < 0 || index >= host.items.Length ||
                index >= host.SharedItems.Count) return;
            var state = host.SharedItems[index];
            if (state.Mode != ItemSnapshot.Flying || state.Simulator != OwnerClientId + 1) return;
            if (!IsOwnedByServer)
            {
                if (landed) host.items[index].ApplySharedRest(position, rotation);
                else host.items[index].FollowShared(position, rotation, velocity);
            }
            var moving = landed
                ? Moving(ItemSnapshot.Landed, 0, position, rotation, Vector3.zero)
                : Moving(ItemSnapshot.Flying, OwnerClientId + 1, position, rotation, velocity);
            moving.Uses = state.Uses;
            host.SharedItems[index] = moving;
        }

        private static ItemSnapshot Moving(byte mode, ulong simulator, Vector3 position, Quaternion rotation, Vector3 velocity) =>
            new() { Mode = mode, Simulator = simulator, Position = position, Rotation = rotation, Velocity = velocity };

        // On the simulating player's machine: stream each roll it is flying, ~10 times a second, until it rests.
        private float nextFlightReport;
        private readonly Dictionary<int, float> restingSince = new();
        private void ReportFlights()
        {
            if (!IsOwner || items == null || Time.time < nextFlightReport) return;
            var host = Facilities.Current;
            if (host == null) return;
            nextFlightReport = Time.time + .1f;
            for (var index = 0; index < items.Length && index < host.SharedItems.Count; index++)
            {
                var state = host.SharedItems[index];
                if (state.Mode != ItemSnapshot.Flying || state.Simulator != OwnerClientId + 1) { restingSince.Remove(index); continue; }
                var roll = items[index];
                var body = roll.GetComponent<Rigidbody>();
                var velocity = body != null && !body.isKinematic ? body.linearVelocity : Vector3.zero;
                bool still = body == null || body.IsSleeping() || velocity.sqrMagnitude < .0025f;
                if (!still) restingSince.Remove(index);
                else if (!restingSince.ContainsKey(index)) restingSince[index] = Time.time;
                bool landed = still && Time.time - restingSince[index] > .3f;
                if (landed) restingSince.Remove(index);
                ItemMotionRpc(index, roll.transform.position, roll.transform.rotation, velocity, landed);
            }
        }

        // A simulating player left mid-flight: the host keeps the roll where it was last seen.
        private void LandFlightsOf(ulong clientId)
        {
            var host = ServerFacilities();
            if (host == null || host.items == null) return;
            for (var index = 0; index < host.items.Length && index < host.SharedItems.Count; index++)
            {
                var state = host.SharedItems[index];
                if (state.Mode != ItemSnapshot.Flying || state.Simulator != clientId + 1) continue;
                host.items[index].ApplySharedRest(state.Position, state.Rotation);
                var landed = Moving(ItemSnapshot.Landed, 0, state.Position, state.Rotation, Vector3.zero);
                landed.Uses = state.Uses;
                host.SharedItems[index] = landed;
            }
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsServer && repairing && Time.time - lastRepair > .4f) CancelSpaceRepair();
            ReportFlights();
        }
        public override void OnNetworkDespawn()
        {
            if (IsServer) CancelSpaceRepair();
            // Detach carried objects before NGO destroys this avatar, including on receiving peers.
            var shared = Facilities.Current;
            if (items != null) for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                if (item == null || item.PickedUpBy != movement) continue;
                item.ApplySharedRest(movement.transform.position + Vector3.up * .1f, item.transform.rotation);
                if (IsServer && shared != null && i < shared.SharedItems.Count)
                    shared.SharedItems[i] = Facilities.Snapshot(item, ItemSnapshot.Landed, 0);
            }
            if (IsServer) { LandFlightsOf(OwnerClientId); shared?.ReleaseOwned(OwnerClientId); }
        }
    }
}
