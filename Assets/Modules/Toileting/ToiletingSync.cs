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
    public sealed partial class ToiletingSync : PlayerSync
    {
        private Toilet[] toilets => Facilities.Current != null ? Facilities.Current.toilets : null;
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
            if (index < 0 || toilet.IsOccupied && !(toilet.Seated && toilet.Occupant==movement)) return false;
            SeatToiletRpc(index, false, movement.Pitch);
            return true;
        }
        public bool RequestUrination(Toilet toilet)
        {
            if (!IsSpawned || !IsOwner || toilets == null) return false;
            int index = Array.IndexOf(toilets, toilet); if (index < 0 || toilet.IsOccupied && !(toilet.Seated && toilet.Occupant==movement)) return false;
            SeatToiletRpc(index, true, movement.Pitch); return true;
        }

        // The host checks the seat is free and the player stands in its stall, then lets the owner sit down.
        [Rpc(SendTo.Server)]
        private void SeatToiletRpc(int index, bool urine = false, float lookPitch = 0, RpcParams rpc = default)
        {
            var host = ServerFacilities();
            if (rpc.Receive.SenderClientId != OwnerClientId || host == null || index < 0 || index >= host.toilets.Length || (host.toilets[index].IsOccupied && !(host.toilets[index].Seated && host.toilets[index].Occupant==movement))) return;
            var toilet = host.toilets[index];
            if (!toilet.Contains(movement)) return;
            if (Map.MapRules.Current.Full && (!float.IsFinite(lookPitch) || Mathf.Abs(lookPitch) > movement.PitchLimit ||
                !Input.PlayerInput.CanBeginToileting(movement, toilet, urine, lookPitch))) return;
            if (activeMode != 0 || posture.IsCrawling) return;
            activeMode = urine ? (byte)4 : (byte)1; activeIndex = index; began = Time.time;
            GetComponent<PlayerNeeds>().Toileting = true;
            toilet.ApplySharedOccupant(movement);
              Map.PalaceRound.Current?.RecordUse(toilet);
            host.PublishShared();
            buttSplash = UnityEngine.Random.value < Input.ToiletingFx.ButtSplashChance;
            SeatGrantedRpc(index, urine, buttSplash);
        }
        private bool buttSplash;
        public void RequestCancelToileting()
        {
            if (IsSpawned && IsOwner && Map.MapRules.Current.Full) CancelToiletingRpc();
        }
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void CancelToiletingRpc()
        {
            if (Map.MapRules.Current.Full) ClearUse();
        }

        [Rpc(SendTo.Owner)]
        private void SeatGrantedRpc(int index, bool urine, bool splash)
        {
            if (Map.MapRules.Current.Full)
            {
                if (toilets != null && index >= 0 && index < toilets.Length) GetComponent<Input.PlayerInput>().BeginToileting(toilets[index], urine, splash);
                return;
            }
            if (toilets == null || index < 0 || index >= toilets.Length || posture.IsSquatting) return;
            GetComponent<Input.PlayerInput>().BeginGranted(toilets[index], null);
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
            if (Map.MapRules.Current.Full) return;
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
            if (Map.MapRules.Current.Full && Map.MapRules.Current.Clothing && !GetComponent<PlayerAppearance>().PantsLowered) return;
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
            if (Map.MapRules.Current.Full) duration = activeMode == 1 ? Input.PlayerInput.BowelSeconds : Input.PlayerInput.UrineSeconds;
            if (Time.time - began < duration - .1f || Vector3.Distance(position, movement.transform.position) > 3.5f) return; // the aim may land up to ~3 m away
            Toilet toilet = activeMode == 1 || activeMode == 4 ? host.toilets[activeIndex] : null;
            Urinal urinal = activeMode == 2 ? host.urinals[activeIndex] : null;
            if (toilet != null && (!toilet.IsOccupied || toilet.Occupant != movement || (activeMode == 1 && !toilet.Contains(movement)))) return;
            if (urinal != null && (!urinal.IsOccupied || urinal.Occupant != movement || !urinal.Contains(movement))) return;
            if (Map.MapRules.Current.Full && toilet != null)
            {
                if (activeMode == 1) accuracy = Input.PlayerInput.BowelAccuracy(movement, toilet);
                Input.PlayerInput.ApplyResult(movement, toilet, activeMode == 4, accuracy, position, buttSplash);
            }
            else if (activeMode == 4 || activeMode == 5) Input.PlayerInput.ApplyUrination(movement, toilet, null, accuracy, position);
            else Input.PlayerInput.ApplyResult(movement, toilet, urinal, accuracy, position, activeIndex);
            ClearUse();
        }
        private void ClearUse()
        {
            var host = ServerFacilities();
            if (host != null && activeMode == 2 && activeIndex >= 0) host.urinals[activeIndex].Release(movement);
            if (host != null) { foreach (var toilet in host.toilets) if(!toilet.Seated)toilet.Release(movement); host.PublishShared(); }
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
            if (host == null || rpc.Receive.SenderClientId != OwnerClientId || !needs.Unwiped || Map.MapRules.Current.Full) return;
            // legacy: instantaneous wiping remains available outside Palace.
            if (Item.FindCarriedBy(movement) is not PaperRoll roll) { if (!requirePaper) needs.WipeByHand(); return; }
            int amount = Math.Min(needs.PaperRequired, roll.RemainingUses);
            if (amount <= 0 || !roll.Use(amount)) return;
            needs.ConsumePaper(amount);
            int index = Array.IndexOf(host.items, roll);
            host.SharedItems[index] = Facilities.Snapshot(roll, ItemSnapshot.Carried, OwnerClientId);
            host.PublishShared();
        }
        internal bool Active => activeMode != 0;
        internal void CancelWipe() => autoWiping = false;
        private void Update()
        {
            if (!IsSpawned) return;
            TickWipe();
            if (IsServer && Active && Time.time - began > NeedsRules.ToiletingSeconds + 5) ClearUse();
        }
        public override void OnNetworkDespawn() { if (IsServer) ClearUse(); }
    }
}
