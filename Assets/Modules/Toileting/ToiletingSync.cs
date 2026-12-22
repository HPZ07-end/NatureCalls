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

        public bool RequestSeat(Toilet toilet)
        {
            if (!IsSpawned || !IsOwner || toilets == null) return false;
            var index = Array.IndexOf(toilets, toilet);
            if (index < 0 || toilet.IsOccupied && !(toilet.Seated && toilet.Occupant==movement)) return false;
            SeatToiletRpc(index);
            return true;
        }
        // The host checks the seat is free and the player stands in its stall, then lets the owner sit down.
        [Rpc(SendTo.Server)]
        private void SeatToiletRpc(int index, RpcParams rpc = default)
        {
            var host = ServerFacilities();
            if (rpc.Receive.SenderClientId != OwnerClientId || host == null || index < 0 || index >= host.toilets.Length || (host.toilets[index].IsOccupied && !(host.toilets[index].Seated && host.toilets[index].Occupant==movement))) return;
            var toilet = host.toilets[index];
            if (!toilet.Contains(movement)) return;
            if (Map.MapRules.Current.Full && !Input.PlayerInput.CanBeginToileting(movement, toilet)) return;
            var needs = GetComponent<PlayerNeeds>();
            if (Map.Match.Frozen || Active || posture.IsCrawling || needs.Vomiting || !needs.CanRelease ||
                Map.MapRules.Current.Full && !needs.Reserve()) return;
            activeMode = Use.Seat; activeIndex = index; began = Time.time;
            fullDuration = Input.PlayerInput.BowelSeconds / movement.PalaceEffects.Release(began);
            needs.Toileting = true;
            toilet.ApplySharedOccupant(movement);
            Map.PalaceRound.Current?.RecordUse(toilet);
            host.PublishShared();
            buttSplash = UnityEngine.Random.value < Input.ToiletingFx.ButtSplashChance;
            SeatGrantedRpc(index, buttSplash, fullDuration);
        }
        private bool buttSplash;
        public void RequestCancelToileting()
        {
            if (IsSpawned && IsOwner) CancelToiletingRpc();
        }
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void CancelToiletingRpc()
        {
            if (Active) ClearUse();
        }

        [Rpc(SendTo.Owner)]
        private void SeatGrantedRpc(int index, bool splash, float duration)
        {
            if (Map.MapRules.Current.Full)
            {
                if (toilets != null && index >= 0 && index < toilets.Length) GetComponent<Input.PlayerInput>().BeginToileting(toilets[index], splash, duration);
                return;
            }
            if (toilets == null || index < 0 || index >= toilets.Length || posture.IsSquatting) return;
            GetComponent<Input.PlayerInput>().BeginGranted(toilets[index]);
        }


        /// <summary>Host only: records a dropping left where a player toileted outside a stall.</summary>
        public void AddDropping(Vector3 position)
        {
            var host = ServerFacilities();
            if (host != null) host.AddMess(MessKind.Dropping, position);
        }

        private enum Use : byte { None, Seat, Floor }
        private Use activeMode;
        private int activeIndex = -1;
        private float began, fullDuration;
        public bool RequestOutside()
        {
            if (!IsSpawned || !IsOwner) return false;
            BeginOutsideRpc();
            return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void BeginOutsideRpc()
        {
            var needs = GetComponent<PlayerNeeds>();
            if (Active || posture.IsCrawling || Facilities.Current == null ||
                !Input.PlayerInput.CanReleaseOutside(movement) || Map.MapRules.Current.Full && !needs.Reserve()) return;
            activeMode = Use.Floor;
            began = Time.time;
            fullDuration = Input.PlayerInput.BowelSeconds / movement.PalaceEffects.Release(began);
            needs.Toileting = true;
            OutsideGrantedRpc(fullDuration);
        }

        [Rpc(SendTo.Owner)]
        private void OutsideGrantedRpc(float duration)
        {
            var input = GetComponent<Input.PlayerInput>();
            if (Map.MapRules.Current.Full) input.BeginOutside(duration);
            else input.BeginGranted(null);
        }

        internal void Interrupt()
        {
            if (!Active) return;
            ClearUse();
            AbortSquatRpc();
        }

        [Rpc(SendTo.Owner)]
        private void AbortSquatRpc() => GetComponent<Input.PlayerInput>().AbortSquat();

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        internal void StartReleaseRpc()
        {
            if (Map.Match.Frozen || !Active || Map.MapRules.Current.Full || !GetComponent<PlayerNeeds>().Reserve()) return;
            began = Time.time;
        }

        public void ReportResult(float accuracy, Vector3 position)
        {
            if (IsSpawned && IsOwner) ResultRpc(accuracy, position);
        }
        [Rpc(SendTo.Server)]
        private void ResultRpc(float accuracy, Vector3 position, RpcParams rpc = default)
        {
            var host = ServerFacilities();
            if (Map.Match.Frozen || host == null || rpc.Receive.SenderClientId != OwnerClientId || activeMode == 0 || !float.IsFinite(accuracy) || accuracy < 0 || accuracy > 1 ||
                !float.IsFinite(position.x) || !float.IsFinite(position.y) || !float.IsFinite(position.z)) return;
            float duration = Map.MapRules.Current.Full ? fullDuration : StoolRules.ReleaseSeconds(GetComponent<PlayerNeeds>().NextStoolKind);
            if (Time.time - began < duration - .1f || Vector3.Distance(position, movement.transform.position) > 3.5f) return;
            Toilet toilet = activeMode == Use.Seat ? host.toilets[activeIndex] : null;
            if (toilet != null && (!toilet.IsOccupied || toilet.Occupant != movement || !toilet.Contains(movement))) return;
            if (Map.MapRules.Current.Full && toilet != null)
                Input.PlayerInput.ApplyResult(movement, toilet, 1f, position, buttSplash);
            else Input.PlayerInput.ApplyResult(movement, toilet, toilet ? 1f : 0f, position, activeIndex);
            ClearUse();
        }
        private void ClearUse()
        {
            var host = ServerFacilities();
            GetComponent<PlayerNeeds>().CancelRelease();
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
            // Simple toileting consumes the available paper immediately.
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
            if (IsServer && Active && Time.time - began > NeedsRules.ToiletingSeconds + 5) Interrupt();
        }
        public override void OnNetworkDespawn() { if (IsServer) ClearUse(); }
    }
}
