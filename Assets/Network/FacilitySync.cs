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
        // Client id + 1 of the player whose machine simulates a flying roll; 0 when no one does.
        public ulong Simulator;
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 Velocity;

        public bool Equals(ItemSnapshot other) => Uses == other.Uses && Mode == other.Mode && Carrier == other.Carrier && Simulator == other.Simulator &&
            Position == other.Position && Rotation == other.Rotation && Velocity == other.Velocity;
        public override bool Equals(object obj) => obj is ItemSnapshot other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Mode, Carrier, Simulator, Position, Rotation, Velocity);
    }

    /// <summary>
    /// Player-owned requests; the server validates them and publishes results through Facilities.
    /// </summary>
    [RequireComponent(typeof(NetworkObject), typeof(Movement), typeof(Posture))]
    public sealed partial class FacilitySync : NetworkBehaviour, IFacilityRequests, IClientOwner
    {
        public ulong ClientId => OwnerClientId;
        private Movement movement;
        private Posture posture;
        private float nextTraversal;
        private StallDoor[] doors => Facilities.Current != null ? Facilities.Current.doors : null;
        private Item[] items => Facilities.Current != null ? Facilities.Current.items : null;
        private Toilet[] toilets => Facilities.Current != null ? Facilities.Current.toilets : null;

        public override void OnNetworkSpawn()
        {
            movement = GetComponent<Movement>();
            posture = GetComponent<Posture>();

            Facilities.Current?.ApplyAllFacilityState();
        }

        private Facilities ServerFacilities() => IsServer && Map.PalaceRound.Current?.Ended!=true ? Facilities.Current : null;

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
            if (cleaningIndex < 0) ServerFacilities()?.PerformShared(id, movement, OwnerClientId, activeMode != 0);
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
                activeMode != 0 || !host.TraversalSources[index].CanTraverse(movement)) return;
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

        public bool RequestPickup(Item roll)
        {
            if (!IsSpawned || !IsOwner || items == null) return false;
            var index = Array.IndexOf(items, roll);
            if (index < 0) return false;
            PickupItemRpc(index);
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
            if (!IsSpawned || !IsOwner || items == null || Map.PalaceRound.Current == null) return false;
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

        public bool RequestPourBucket(Bucket bucket, Vector3? point = null)
        {
            if (!IsSpawned || !IsOwner || items == null || bucket.PickedUpBy != movement || !bucket.HasWater) return false;
            if (point.HasValue && Map.PalaceRound.Current == null) return false;
            int index = Array.IndexOf(items, bucket);
            if (index < 0) return false;
            PourBucketRpc(index, point.GetValueOrDefault(), point.HasValue);
            return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void PourBucketRpc(int index, Vector3 point, bool selected)
        {
            var host = ServerFacilities();
            if (host == null || activeMode != 0 || cleaningIndex >= 0 || index < 0 || index >= host.items.Length ||
                index >= host.SharedItems.Count || host.items[index] is not Bucket bucket) return;
            var state = host.SharedItems[index];
            if (state.Mode != ItemSnapshot.Carried || state.Carrier != OwnerClientId) return;
            bool poured = selected ? Map.PalaceRound.Current != null && bucket.PourAt(movement, point, host.RemoveMess, host.RinseMess) : bucket.Pour(movement, host.RemoveMess);
            if (!poured) return;
            host.PublishShared();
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

        /// <summary>The owner's urine rebounded onto them; the server applies it where needs tick.</summary>
        public void ReportSplash() { if (IsSpawned && IsOwner) SplashRpc(); }

        [Rpc(SendTo.Server)]
        private void SplashRpc(RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId) return;
            BodyEvents.Splash(movement, BodyEvents.SplashKind.OwnRebound);
        }

        public bool RequestSeat(Toilet toilet)
        {
            if (!IsSpawned || !IsOwner || toilets == null) return false;
            var index = Array.IndexOf(toilets, toilet);
            if (index < 0 || toilet.IsOccupied && !(toilet.PalaceSeated && toilet.Occupant==movement)) return false;
            SeatToiletRpc(index, false, movement.Pitch);
            return true;
        }
        public bool RequestUrination(Toilet toilet)
        {
            if (!IsSpawned || !IsOwner || toilets == null) return false;
            int index = Array.IndexOf(toilets, toilet); if (index < 0 || toilet.IsOccupied && !(toilet.PalaceSeated && toilet.Occupant==movement)) return false;
            SeatToiletRpc(index, true, movement.Pitch); return true;
        }

        // The host checks the seat is free and the player stands in its stall, then lets the owner sit down.
        [Rpc(SendTo.Server)]
        private void SeatToiletRpc(int index, bool urine = false, float lookPitch = 0, RpcParams rpc = default)
        {
            var host = ServerFacilities();
            if (rpc.Receive.SenderClientId != OwnerClientId || host == null || index < 0 || index >= host.toilets.Length || (host.toilets[index].IsOccupied && !(host.toilets[index].PalaceSeated && host.toilets[index].Occupant==movement))) return;
            var toilet = host.toilets[index];
            if (!toilet.Contains(movement)) return;
            if (Map.PalaceRound.Current != null && (!float.IsFinite(lookPitch) || Mathf.Abs(lookPitch) > movement.PitchLimit ||
                !Input.PlayerInput.CanBeginPalaceToileting(movement, toilet, urine, lookPitch))) return;
            if (activeMode != 0 || posture.IsCrawling) return;
            activeMode = urine ? (byte)4 : (byte)1; activeIndex = index; began = Time.time;
            GetComponent<PlayerNeeds>().Toileting = true;
            toilet.ApplySharedOccupant(movement);
              Map.PalaceRound.Current?.RecordUse(toilet);
            host.PublishShared();
            palaceButtSplash = UnityEngine.Random.value < Input.ToiletingFx.ButtSplashChance;
            SeatGrantedRpc(index, urine, palaceButtSplash);
        }
        private bool palaceButtSplash;
        public void RequestCancelPalaceToileting()
        {
            if (IsSpawned && IsOwner && Map.PalaceRound.Current != null) CancelPalaceToiletingRpc();
        }
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void CancelPalaceToiletingRpc()
        {
            if (Map.PalaceRound.Current != null) ClearUse();
        }

        [Rpc(SendTo.Owner)]
        private void SeatGrantedRpc(int index, bool urine, bool splash)
        {
            if (Map.PalaceRound.Current != null)
            {
                if (toilets != null && index >= 0 && index < toilets.Length) GetComponent<Input.PlayerInput>().BeginPalaceToileting(toilets[index], urine, splash);
                return;
            }
            if (toilets == null || index < 0 || index >= toilets.Length || posture.IsSquatting) return;
            GetComponent<Input.PlayerInput>().BeginGranted(toilets[index], null);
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

        [Rpc(SendTo.Server)]
        private void PickupItemRpc(int index, RpcParams rpc = default)
        {
            var host = ServerFacilities();
            if (rpc.Receive.SenderClientId != OwnerClientId || host == null || index < 0 || index >= host.items.Length ||
                index >= host.SharedItems.Count) return;
            var roll = host.items[index];
            if (!roll.Pickup(movement)) return;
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

        /// <summary>Host only: records a dropping left where a player toileted outside a stall.</summary>
        public void AddDropping(Vector3 position)
        {
            var host = ServerFacilities();
            if (host != null) host.AddMess(MessKind.Dropping, position);
        }

        private byte activeMode;
        private int activeIndex = -1;
        private float began;
        private int cleaningIndex = -1;
        private float cleaningBegan, cleaningHeartbeat;
        public float CleaningProgress => cleaningIndex < 0 ? 0 : Mathf.Clamp01((Time.time - cleaningBegan) / NeedsRules.CleaningSeconds);
        public bool RequestUrinal(Urinal urinal)
        {
            if (!IsSpawned || !IsOwner || Facilities.Current == null) return false;
            int index = Array.IndexOf(Facilities.Current.urinals, urinal);
            if (index < 0) return false;
            BeginUrinalRpc(index); return true;
        }
        /// <summary>Toileting away from any fixture: <paramref name="urine"/> pees (mode 5), otherwise squats (mode 3).</summary>
        public bool RequestOutside(bool urine = false)
        {
            if (!IsSpawned || !IsOwner) return false;
            BeginOutsideRpc(urine); return true;
        }
        [Rpc(SendTo.Server)]
        private void BeginOutsideRpc(bool urine, RpcParams rpc = default)
        {
            if (Map.PalaceRound.Current != null) return;
            if (!IsServer || rpc.Receive.SenderClientId != OwnerClientId || activeMode != 0 || posture.IsCrawling ||
                StallDoor.Containing(movement) != null || Toilet.AtPlayer(movement) != null) return;
            if (Facilities.Current == null || Facilities.Current.urinals.Any(u => u.Contains(movement))) return;
            activeMode = urine ? (byte)5 : (byte)3; began = Time.time; GetComponent<PlayerNeeds>().Toileting = true;
            OutsideGrantedRpc();
        }
        [Rpc(SendTo.Owner)]
        private void OutsideGrantedRpc() => GetComponent<Input.PlayerInput>().BeginGranted(null, null);
        [Rpc(SendTo.Server)]
        private void BeginUrinalRpc(int index, RpcParams rpc = default)
        {
            if (Map.PalaceRound.Current != null) return;
            var host = ServerFacilities();
            if (host == null || rpc.Receive.SenderClientId != OwnerClientId || activeMode != 0 || posture.IsCrawling ||
                index < 0 || index >= host.urinals.Length || host.urinals[index].IsOccupied) return;
            if (!host.urinals[index].Occupy(movement)) return;
            activeMode = 2; activeIndex = index; began = Time.time;
            GetComponent<PlayerNeeds>().Toileting = true;
            host.PublishShared();
            UrinalGrantedRpc(index);
        }
        [Rpc(SendTo.Owner)]
        private void UrinalGrantedRpc(int index) => GetComponent<Input.PlayerInput>().BeginGranted(null, Facilities.Current.urinals[index]);
        /// <summary>A stream that misses wets the floor at <paramref name="point"/> as it lands.</summary>
        public void RequestUrineSplash(Vector3 point)
        {
            if (IsSpawned && IsOwner) UrineSplashRpc(point);
        }
        [Rpc(SendTo.Server)]
        private void UrineSplashRpc(Vector3 point, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != OwnerClientId || activeMode == 0 || !float.IsFinite(point.x) || !float.IsFinite(point.y) || !float.IsFinite(point.z) ||
                Vector3.Distance(point, movement.transform.position) > 3.5f || Time.time - lastUrineSplash < .15f) return;
            lastUrineSplash = Time.time;
            MessSinkRegistry.Current?.AddMess(MessKind.Puddle, point, -1, movement);
        }
        private float lastUrineSplash = -999f;
        /// <summary>Peeing while squatting (seat or floor): settled as urine; the squat reservation stays.</summary>
        public void ReportSeatedUrination(float accuracy, Vector3 position)
        {
            if (IsSpawned && IsOwner) SeatedUrinationRpc(accuracy, position);
        }
        [Rpc(SendTo.Server)]
        private void SeatedUrinationRpc(float accuracy, Vector3 position, RpcParams rpc = default)
        {
            var host = ServerFacilities();
            if (host == null || rpc.Receive.SenderClientId != OwnerClientId || (activeMode != 1 && activeMode != 3) || !float.IsFinite(accuracy) || accuracy < 0 || accuracy > 1 ||
                !float.IsFinite(position.x) || !float.IsFinite(position.y) || !float.IsFinite(position.z) ||
                Vector3.Distance(position, movement.transform.position) > 3.5f || Time.time - lastSeatedUrine < NeedsRules.UrinatingSeconds - .1f) return;
            lastSeatedUrine = Time.time;
            Toilet toilet = activeMode == 1 && activeIndex >= 0 ? host.toilets[activeIndex] : null;
            Input.PlayerInput.ApplyUrination(movement, toilet, null, accuracy, position);
            host.PublishShared(); // the bowl contents are shared
        }
        private float lastSeatedUrine = -999f;
        public void ReportResult(float accuracy, Vector3 position)
        {
            if (IsSpawned && IsOwner) ResultRpc(accuracy, position);
        }
        [Rpc(SendTo.Server)]
        private void ResultRpc(float accuracy, Vector3 position, RpcParams rpc = default)
        {
            var host = ServerFacilities();
            if (host == null || rpc.Receive.SenderClientId != OwnerClientId || activeMode == 0 || !float.IsFinite(accuracy) || accuracy < 0 || accuracy > 1 ||
                !float.IsFinite(position.x) || !float.IsFinite(position.y) || !float.IsFinite(position.z)) return;
            // Squats (1 seat, 3 floor) settle at release; streams (2 urinal, 4 toilet, 5 floor) last UrinatingSeconds.
            float duration = activeMode == 1 || activeMode == 3 ? .1f : NeedsRules.UrinatingSeconds;
            if (Map.PalaceRound.Current != null) duration = activeMode == 1 ? Input.PlayerInput.PalaceBowelSeconds : Input.PlayerInput.PalaceUrineSeconds;
            if (Time.time - began < duration - .1f || Vector3.Distance(position, movement.transform.position) > 3.5f) return; // the aim may land up to ~3 m away
            Toilet toilet = activeMode == 1 || activeMode == 4 ? host.toilets[activeIndex] : null;
            Urinal urinal = activeMode == 2 ? host.urinals[activeIndex] : null;
            if (toilet != null && (!toilet.IsOccupied || toilet.Occupant != movement || (activeMode == 1 && !toilet.Contains(movement)))) return;
            if (urinal != null && (!urinal.IsOccupied || urinal.Occupant != movement || !urinal.Contains(movement))) return;
            if (Map.PalaceRound.Current != null && toilet != null)
            {
                if (activeMode == 1) accuracy = Input.PlayerInput.PalaceBowelAccuracy(movement, toilet);
                Input.PlayerInput.ApplyPalaceResult(movement, toilet, activeMode == 4, accuracy, position, palaceButtSplash);
            }
            else if (activeMode == 4 || activeMode == 5) Input.PlayerInput.ApplyUrination(movement, toilet, null, accuracy, position);
            else Input.PlayerInput.ApplyResult(movement, toilet, urinal, accuracy, position, activeIndex);
            ClearUse();
        }
        private void ClearUse()
        {
            var host = ServerFacilities();
            if (host != null && activeMode == 2 && activeIndex >= 0) host.urinals[activeIndex].Release(movement);
            if (host != null) { foreach (var toilet in host.toilets) if(!toilet.PalaceSeated)toilet.Release(movement); host.PublishShared(); }
            activeMode = 0; activeIndex = -1;
            GetComponent<PlayerNeeds>().Toileting = false;
        }
        public bool RequestWipe(bool requirePaper = false)
        {
            if (!IsSpawned || !IsOwner) return false;
            WipeRpc(requirePaper); return true;
        }
        [Rpc(SendTo.Server)]
        private void WipeRpc(bool requirePaper, RpcParams rpc = default)
        {
            var host = ServerFacilities(); var needs = GetComponent<PlayerNeeds>();
            if (host == null || rpc.Receive.SenderClientId != OwnerClientId || !needs.Unwiped) return;
            bool palace = Map.PalaceRound.Current != null;
            if (palace && (!requirePaper || needs.Toileting || !GetComponent<PlayerAppearance>().PalacePantsLowered || Time.time - lastPalaceWipe < .4f)) return;
            // F without paper wipes by hand (approved 2026-11-24); the server decides which, like offline.
            if (Item.FindCarriedBy(movement) is not PaperRoll roll) { if (!requirePaper) needs.WipeByHand(); return; }
            int amount = Math.Min(needs.PaperRequired, palace ? Math.Min(1, roll.RemainingUses) : roll.RemainingUses);
            if (amount <= 0 || !roll.Use(amount)) return;
            if (palace) { needs.ConsumePalacePaper(); lastPalaceWipe = Time.time; } else needs.ConsumePaper(amount);
            int index = Array.IndexOf(host.items, roll);
            host.SharedItems[index] = Facilities.Snapshot(roll, ItemSnapshot.Carried, OwnerClientId);
            host.PublishShared();
        }
        private float lastPalaceWipe = -999;
        public bool RequestToolbox(Toolbox toolbox)
        {
            if (!IsSpawned || !IsOwner || Facilities.Current == null) return false;
            int index = Array.IndexOf(Facilities.Current.toolboxes, toolbox);
            if (index < 0) return false;
            ToolboxRpc(index); return true;
        }
        [Rpc(SendTo.Server)]
        private void ToolboxRpc(int index, RpcParams rpc = default)
        {
            var host = ServerFacilities();
            if (host == null || rpc.Receive.SenderClientId != OwnerClientId || index < 0 || index >= host.toolboxes.Length) return;
            var box = host.toolboxes[index];
            if (!box.Interact(movement)) return;
            int item = Array.IndexOf(host.items, box.Mop);
            if (item >= 0) host.SharedItems[item] = Facilities.Snapshot(box.Mop, box.Mop.Stored ? ItemSnapshot.Stored : ItemSnapshot.Carried, OwnerClientId);
        }
        public void RequestClean(int index, bool held)
        {
            if (IsSpawned && IsOwner) CleanRpc(index, held);
        }
        [Rpc(SendTo.Server)]
        private void CleanRpc(int index, bool held, RpcParams rpc = default)
        {
            if (!IsServer || rpc.Receive.SenderClientId != OwnerClientId) return;
            if (!held) { cleaningIndex = -1; return; }
            var world = FindFirstObjectByType<Map.Playground>();
            if (world == null || index < 0 || index >= world.Messes.Count || world.Messes[index] == null || !world.Messes[index].CanClean(movement))
            { cleaningIndex = -1; return; }
            if (cleaningIndex != index) { cleaningIndex = index; cleaningBegan = Time.time; }
            cleaningHeartbeat = Time.time;
        }
        private void TickCleaning()
        {
            if (!IsServer || cleaningIndex < 0) return;
            var world = FindFirstObjectByType<Map.Playground>();
            if (Time.time - cleaningHeartbeat > .5f || world == null || cleaningIndex >= world.Messes.Count || world.Messes[cleaningIndex] == null || !world.Messes[cleaningIndex].CanClean(movement))
            { cleaningIndex = -1; return; }
            if (Time.time - cleaningBegan < world.Messes[cleaningIndex].CleaningSeconds) return;
            foreach (var index in world.PuddleTrail(cleaningIndex)) ServerFacilities().RemoveMess(index); // a urine trail goes in one wipe
            GetComponent<PlayerNeeds>().AddDisgust(NeedsRules.CleaningDisgust);
            cleaningIndex = -1;
        }
        private void Update()
        {
            if (IsSpawned) { ReportFlights(); TickCleaning(); TickPalaceWater();
                if (IsServer && activeMode != 0 && Time.time - began > NeedsRules.ToiletingSeconds + 5) ClearUse();
            }
        }

        public override void OnNetworkDespawn()
        {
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
            if (IsServer) { ClearUse(); LandFlightsOf(OwnerClientId); shared?.ReleaseOwned(OwnerClientId); }

        }
    }
}
