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
        private uint archiveSent, archiveReceived;
        private readonly Dictionary<int, string> pendingTasks = new();
        internal void ArchiveTask(int index, string task) => pendingTasks[index] = task;
        internal void SendArchive(string id, float amount)
        {
            if (IsServer && IsSpawned) ArchiveRpc(++archiveSent, id, amount);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void ArchiveRpc(uint sequence, string id, float amount)
        {
            if (sequence <= archiveReceived) return;
            archiveReceived = sequence;
            Archive.ArchiveTracker.Local(movement, id, amount);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void TaskAcceptedRpc(int index)
        {
            if (pendingTasks.Remove(index, out var task)) Archive.ArchiveTracker.Local(movement, "task:" + task);
        }

        private int rewardsGranted;
        internal int RewardsGranted => rewardsGranted;
        internal void RequestPalaceReward(int index)
        {
            if (IsOwner) ClaimPalaceRewardRpc(index);
        }

        // Task progress is local by design. Limit claims to the five ordered slots.
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ClaimPalaceRewardRpc(int index)
        {
            if (!Facilities.Current || Map.Match.Frozen || !Map.MapRules.Current.Palace ||
                index != rewardsGranted || index >= Tasks.PalaceTaskManager.TasksPerPlayer) return;
            rewardsGranted++;
            TaskAcceptedRpc(index);
            if (Map.PalaceRound.Current is { } round && TryGetComponent<Spray>(out var spray)) spray.Settle(round.BellsRung - rewardsGranted);
            if (PalaceItem.Grant(movement, index) is not PalaceItem reward) return;
            RewardReceivedRpc(Array.IndexOf(items, reward));
        }

        [Rpc(SendTo.Owner)]
        private void RewardReceivedRpc(int index)
        {
            if (items != null && index >= 0 && index < items.Length && items[index] is PalaceItem reward)
                GetComponent<Input.PlayerInput>()?.ShowReward(reward);
        }

        internal void UsePalaceItem(PalaceItem item, IInteractable target)
        {
            var host = Facilities.Current;
            if (!IsOwner || !host || items == null) return;
            UsePalaceItemRpc(Array.IndexOf(items, item), host.SharedInteractables.IndexOf(target),
                PalaceItem.IsLocked(target));
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void UsePalaceItemRpc(int index, int door, bool unlock)
        {
            var host = ServerFacilities();
            if (!host || !Map.MapRules.Current.Palace || index < 0 || index >= host.SharedItems.Count ||
                items[index] is not PalaceItem item) return;
            var state = host.SharedItems[index];
            if (state.Mode != ItemSnapshot.Carried || state.Carrier != OwnerClientId) return;
            var target = door >= 0 && door < host.SharedInteractables.Count ? host.SharedInteractables[door] : null;
            if (!item.Use(movement, target, unlock)) return;
            PublishUse(item);
            if (item.Spec.seconds > 0) DoseRpc(index);
        }

        internal void PublishUse(PalaceItem item)
        {
            var host = IsSpawned && IsServer ? ServerFacilities() : null;
            int index = host && items != null ? Array.IndexOf(items, item) : -1;
            if (index < 0) return;
            host.SharedItems[index] = Facilities.Snapshot(item, item.Stored ? ItemSnapshot.Stored :
                item.IsPickedUp ? ItemSnapshot.Carried : ItemSnapshot.Landed, item.IsPickedUp ? OwnerClientId : 0);
            host.PublishShared();
        }

        [Rpc(SendTo.Owner)]
        private void DoseRpc(int index)
        {
            if (!IsServer && items != null && index >= 0 && index < items.Length && items[index] is PalaceItem item)
                movement.PalaceEffects.Apply(item.Spec, Time.time);
        }

        private float nextVacuum;
        private float nextBrush;
        internal void UseSpaceBrush()
        {
            if (!IsSpawned || !IsOwner || !Map.MapRules.Current.Space || Time.time < nextBrush) return;
            nextBrush = Time.time + .1f;
            BrushRpc(movement.Pitch);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void BrushRpc(float pitch)
        {
            var host = ServerFacilities();
            if (!host || !Map.MapRules.Current.Space || !float.IsFinite(pitch) ||
                GetComponent<NeedsSync>().SpaceHealth <= 0 || Item.FindInSlot(movement, movement.ActiveHand) is not Map.SpaceBrush brush) return;
            var direction = Quaternion.Euler(Mathf.Clamp(pitch, -movement.PitchLimit, movement.PitchLimit),
                movement.transform.eulerAngles.y, 0) * Vector3.forward;
            brush.TryClean(movement, new Ray(movement.ViewOrigin, direction), host);
        }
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
            if (!host || !Map.MapRules.Current.Space || !host.Vacuum || host.Vacuum.PickedUpBy != movement || host.Vacuum.HeldSide != movement.ActiveHand ||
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
            var position = movement.ViewOrigin + movement.ViewRotation * new Vector3(tool.HeldSide == HandSide.Left ? -.3f : .3f, -.3f, .65f);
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
                host.items[index] is not Item tool || (tool is not SpaceRepairItem && tool is not SpaceAED) || tool.PickedUpBy != movement || tool.HeldSide != movement.ActiveHand ||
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
            if (!hammer || !wall.PlateAligned || wall.Hammer.PickedUpBy != movement || wall.Hammer.HeldSide != movement.ActiveHand)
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

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        internal void RoutePowerRpc(Map.SpaceDevice from, Map.SpaceDevice to)
        {
            if (!Map.MapRules.Current.Space || !LobbyRoom.Current || LobbyRoom.Current.RoundRemaining <= 0) return;
            var error = ServerFacilities()?.RoutePower(movement, from, to);
            if (error != null) PowerDeniedRpc(error);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void PowerDeniedRpc(string reason) => GetComponent<Map.SpacePracticeNeeds>()?.Notify(reason);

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

        // One in-flight operation per slot. The sequence also disambiguates late responses.
        private readonly Dictionary<HandSide, (uint id, int index, float until)> pending = new();
        private uint sequence;
        private bool BeginRequest(int index, HandSide hand, out uint id)
        {
            id = 0;
            if (index < 0 || pending.ContainsKey(hand)) return false;
            foreach (var request in pending.Values) if (request.index == index) return false;
            id = ++sequence;
            pending[hand] = (id, index, Time.unscaledTime + 4f);
            return true;
        }

        private void FinishRequest(HandSide hand, uint id, string error)
        {
            if (!pending.TryGetValue(hand, out var current) || current.id != id) return;
            pending.Remove(hand);
            if (string.IsNullOrEmpty(error)) return;
            Facilities.Current?.ApplyAllFacilityState();
            GetComponent<NatureCalls.Input.PlayerInput>()?.HandRejected(error);
        }

        private void CheckTimeout(HandSide hand)
        {
            if (pending.TryGetValue(hand, out var current) && Time.unscaledTime >= current.until)
                FinishRequest(hand, current.id, "手部操作超时，已恢复同步状态");
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void HandResultRpc(HandSide hand, uint id, string error) => FinishRequest(hand, id, error);

        public bool RequestPickup(Item roll) => RequestPickup(roll, movement.ActiveHand);
        public bool RequestPickup(Item roll, HandSide hand)
        {
            if (!IsSpawned || !IsOwner || items == null || !roll || roll.IsPickedUp || Item.FindInSlot(movement, hand)) return false;
            if (roll is NatureCalls.Tasks.IPalaceTaskObject) return roll.Pickup(movement, hand);
            int index = Array.IndexOf(items, roll);
            if (!BeginRequest(index, hand, out var id)) return false;
            PickupItemRpc(index, hand, id);
            return true;
        }

        // The owner starts prediction immediately. Server physics publishes flight and landing.
        public bool RequestThrow(Item roll, Vector3 direction)
        {
            if (roll is IPlaceableItem) return RequestPlaceItem(roll);
            if (!IsSpawned || !IsOwner || items == null) return false;
            var index = Array.IndexOf(items, roll);
            if (roll.PickedUpBy != movement) return false;
            if (roll is NatureCalls.Tasks.IPalaceTaskObject) return roll.Throw(movement, direction);
            var hand = roll.HeldSide;
            if (!BeginRequest(index, hand, out var id)) return false;
            if (!roll.Throw(movement, direction)) { pending.Remove(hand); return false; }
            ReportItemRelease(index, roll, hand, id);
            return true;
        }

        public bool RequestDrop(Item item, Vector3 position, Vector3 velocity = default)
        {
            if (!IsSpawned || !IsOwner || items == null || !Map.MapRules.Current.Gait) return false;
            int index = Array.IndexOf(items, item);
            if (item.PickedUpBy != movement) return false;
            if (item is NatureCalls.Tasks.IPalaceTaskObject) return item.Drop(movement, position, velocity);
            var hand = item.HeldSide;
            if (!BeginRequest(index, hand, out var id)) return false;
            if (!item.Drop(movement, position, velocity)) { pending.Remove(hand); return false; }
            ReportItemRelease(index, item, hand, id);
            return true;
        }

        private void ReportItemRelease(int index, Item item, HandSide hand, uint id)
        {
            var body = item.GetComponent<Rigidbody>();
            ThrowItemRpc(index, hand, id, item.transform.position, item.transform.rotation, body != null ? body.linearVelocity : Vector3.zero);
        }

        public bool RequestPlaceItem(Item item)
        {
            if (!IsSpawned || !IsOwner || items == null || item.PickedUpBy != movement || item is not IPlaceableItem) return false;
            if (item is NatureCalls.Tasks.PalaceTaskMovable movable) return movable.Place(movement);
            var index = Array.IndexOf(items, item);
            if (index < 0) return false;
            PlaceItemRpc(index);
            return true;
        }

        /// <summary>Active-hand placement: the client only sends a preview target; the server re-validates and commits it.</summary>
        public bool RequestPlaceItemAt(Item item, Vector3 direction, Vector3 position, Quaternion rotation)
        {
            if (!IsSpawned || !IsOwner || items == null || item == null || item.PickedUpBy != movement) return false;
            int index = Array.IndexOf(items, item);
            if (!HandPlacement.Validate(item, movement, position, rotation, out _)) return false;
            if (item is NatureCalls.Tasks.IPalaceTaskObject)
            {
                item.ReleaseAt(position, rotation);
                return true;
            }
            if (index < 0) return false;
            if (!BeginRequest(index, item.HeldSide, out var id)) return false;
            PlaceItemAtRpc(index, item.HeldSide, id, direction, position, rotation);
            return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void PlaceItemAtRpc(int index, HandSide hand, uint id, Vector3 direction, Vector3 position, Quaternion rotation)
        {
            var host = ServerFacilities();
            string error = "放置目标已变化，请重新瞄准";
            if (OwnsSlot(host, index, hand) && Mathf.Abs(direction.sqrMagnitude - 1) < .001f &&
                Vector3.Dot(direction, movement.transform.forward) >= -.15f)
            {
                var item = host.items[index];
                var ray = new Ray(movement.ViewOrigin, direction);
                HandPlacement.Trace(movement, ray, GetComponent<NatureCalls.Input.PlayerInput>().HandReach, out var pick, out var surface);
                if (HandPlacement.PickupTakesPriority(pick, surface)) error = "准星已指向可拾取物，请重新瞄准";
                else if (!HandPlacement.TryCompute(item, movement, ray, surface, out var point, out var pose, out var reason))
                    error = reason;
                else if (Vector3.Distance(position, point) <= .25f && Quaternion.Angle(rotation, pose) <= 12f)
                {
                    item.ReleaseAt(point, pose);
                    Physics.SyncTransforms();
                    error = "";
                }
            }
            HandResultRpc(hand, id, error);
        }

        private bool OwnsSlot(Facilities host, int index, HandSide hand)
        {
            if (!host || index < 0 || index >= host.items.Length || index >= host.SharedItems.Count) return false;
            var state = host.SharedItems[index];
            return state.Mode == ItemSnapshot.Carried && state.Carrier == OwnerClientId && state.Hand == (byte)hand;
        }

        public bool RequestThrowWithVelocity(Item item, Vector3 position, Vector3 velocity)
        {
            if (!IsSpawned || !IsOwner || items == null || item == null || item.PickedUpBy != movement) return false;
            if (velocity.sqrMagnitude > 400f || (position - movement.ViewOrigin).sqrMagnitude > 9f) return false;
            if (item is NatureCalls.Tasks.IPalaceTaskObject) return item.ThrowWithVelocity(movement, position, velocity);
            int index = Array.IndexOf(items, item);
            var hand = item.HeldSide;
            if (!BeginRequest(index, hand, out var id)) return false;
            if (!item.ThrowWithVelocity(movement, position, velocity)) { pending.Remove(hand); return false; }
            ReportItemRelease(index, item, hand, id);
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
            host.TrackFallingItem(host.items[index]);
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

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void PickupItemRpc(int index, HandSide hand, uint id)
        {
            var host = ServerFacilities();
            bool accepted = false;
            if (host && index >= 0 && index < host.items.Length && index < host.SharedItems.Count &&
                hand is HandSide.Left or HandSide.Right)
            {
                var item = host.items[index];
                if ((!Map.MapRules.Current.Space || (item is SpaceRepairItem or SpaceAED && GetComponent<NeedsSync>().SpaceHealth > 0)) &&
                    item.Pickup(movement, hand))
                {
                    host.SharedItems[index] = Facilities.Snapshot(item, ItemSnapshot.Carried, OwnerClientId);
                    accepted = true;
                }
            }
            HandResultRpc(hand, id, accepted ? "" : "无法拾取，物品已被拿走、超距或手已占用");
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ThrowItemRpc(int index, HandSide hand, uint id, Vector3 position, Quaternion rotation, Vector3 velocity)
        {
            var host = ServerFacilities();
            bool carried = OwnsSlot(host, index, hand);
            bool accepted = carried && !Map.MapRules.Current.Space && velocity.sqrMagnitude <= 400f &&
                (position - movement.ViewOrigin).sqrMagnitude <= 9f &&
                Mathf.Abs(Quaternion.Dot(rotation, rotation) - 1f) < .001f;
            if (accepted)
            {
                var item = host.items[index];
                if (!IsOwnedByServer) item.ApplySharedThrow(position, rotation, velocity, true);
                item.GraceImpactFrom(movement);
                if (item is PalaceItem { Spec: { model: "Weight" } }) Archive.ArchiveTracker.Report(movement, "Weight");
                host.TrackFallingItem(item);
            }
            else if (carried && IsOwnedByServer) host.items[index].ApplySharedPickup(movement, hand);
            HandResultRpc(hand, id, accepted ? "" : "投掷被拒绝，已恢复同步状态");
        }

        // Only legacy kicks have a client simulator. Throws use TrackFallingItem.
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
            if (IsOwner) { CheckTimeout(HandSide.Left); CheckTimeout(HandSide.Right); }
        }
        public override void OnNetworkDespawn()
        {
            pending.Clear();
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
