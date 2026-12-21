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
    public sealed class DoorSync : PlayerSync, IFacilityRequests, IClientOwner
    {
        public ulong ClientId => OwnerClientId;
        private float nextTraversal;
        private StallDoor[] doors => Facilities.Current != null ? Facilities.Current.doors : null;
        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            Facilities.Current?.ApplyAllFacilityState();
        }
        public bool RequestPickup(Item item) => GetComponent<ItemSync>().RequestPickup(item);
        public bool RequestPickup(Item item, HandSide hand) => GetComponent<ItemSync>().RequestPickup(item, hand);
        /// <summary>Generic online request for a provider interactable (see Facilities.SharedInteractables). The server re-checks CanInteract.</summary>
        public bool RequestInteract(IInteractable interactable)
        {
            if (!IsSpawned || !IsOwner || Facilities.Current == null) return false;
            int id = Facilities.Current.SharedInteractables.IndexOf(interactable);
            if (id < 0) return false;
            InteractFacilityRpc(id); return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void InteractFacilityRpc(int id)
        {
            if (!GetComponent<CleaningSync>().Active) ServerFacilities()?.PerformShared(id, movement, OwnerClientId, GetComponent<ToiletingSync>().Active);
        }

        public bool RequestTraversal(ITraversalFacility access)
        {
            if (!IsSpawned || !IsOwner || Facilities.Current == null) return false;
            int index = Array.IndexOf(Facilities.Current.TraversalSources, access);
            if (index < 0) return false;
            RequestTraversalRpc(index);
            return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestTraversalRpc(int index)
        {
            var host = ServerFacilities();
            if (host == null || index < 0 || index >= host.TraversalSources.Length || Time.time < nextTraversal ||
                GetComponent<ToiletingSync>().Active || !host.TraversalSources[index].CanTraverse(movement)) return;
            if (host.TraversalSources[index] is Map.SewerAccess shaft &&
                Mathf.Abs(movement.transform.position.y - shaft.Top.position.y) < .75f && shaft.HasHatch &&
                (!shaft.IsOpen || Vector3.ProjectOnPlane(movement.transform.position - shaft.Top.position, Vector3.up).sqrMagnitude > .65f * .65f)) return;
            nextTraversal = Time.time + 1.7f;
            host.TraversalSources[index].SetOpen(true);
            host.PublishShared();
            GrantTraversalRpc(index);
        }

        [Rpc(SendTo.Owner)]
        private void GrantTraversalRpc(int index)
        {
            var shared = Facilities.Current;
            if (shared != null && index >= 0 && index < shared.TraversalSources.Length)
                shared.TraversalSources[index].TraverseGranted(movement);
        }

        public bool RequestDoor(StallDoor door)
        {
            if (!IsSpawned || !IsOwner || doors == null) return false;
            var index = Array.IndexOf(doors, door);
            if (index < 0) return false;
            InteractDoorRpc(index);
            return true;
        }

        [Rpc(SendTo.Server)]
        private void InteractDoorRpc(int index, RpcParams rpc = default)
        {
            var host = ServerFacilities();
            if (rpc.Receive.SenderClientId != OwnerClientId || host == null || index < 0 || index >= host.doors.Length) return;
            var door = host.doors[index];
            if (!door.Interact(movement)) return;
            host.PublishShared();
            GetComponent<PlayerNeeds>().LeaveUnwiped();
        }

        public bool RequestToolbox(Toolbox toolbox) => RequestToolbox(toolbox, movement.ActiveHand);
        public bool RequestToolbox(Toolbox toolbox, HandSide hand)
        {
            if (!IsSpawned || !IsOwner || Facilities.Current == null) return false;
            int index = Array.IndexOf(Facilities.Current.toolboxes, toolbox);
            if (index < 0) return false;
            ToolboxRpc(index, hand); return true;
        }
        [Rpc(SendTo.Server)]
        private void ToolboxRpc(int index, HandSide hand, RpcParams rpc = default)
        {
            var host = ServerFacilities();
            if (host == null || rpc.Receive.SenderClientId != OwnerClientId || index < 0 || index >= host.toolboxes.Length) return;
            var box = host.toolboxes[index];
            if (hand is not (HandSide.Left or HandSide.Right) || !box.Interact(movement, hand)) return;
            host.PublishItemTransfers();
        }
    }
}
