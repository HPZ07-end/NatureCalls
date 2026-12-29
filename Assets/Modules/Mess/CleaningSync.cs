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
    public sealed class CleaningSync : PlayerSync
    {
        private int cleaningIndex = -1;
        private float work, cleaningHeartbeat, sweepUntil, requiredWork;
        public float CleaningProgress => cleaningIndex < 0 || requiredWork <= 0 ? 0 : Mathf.Clamp01(work / requiredWork);
        public void RequestClean(int index, bool held, bool sweeping = false)
        {
            if (IsSpawned && IsOwner) CleanRpc(index, held, sweeping);
        }
        [Rpc(SendTo.Server)]
        private void CleanRpc(int index, bool held, bool sweeping, RpcParams rpc = default)
        {
            if (!IsServer || rpc.Receive.SenderClientId != OwnerClientId) return;
            if (!held) { cleaningIndex = -1; return; }
            var world = FindFirstObjectByType<Map.Playground>();
            if (ServerFacilities() == null || world == null || index < 0 || index >= world.Messes.Count || world.Messes[index] == null || !world.Messes[index].CanClean(movement))
            { cleaningIndex = -1; return; }
            if (cleaningIndex != index) { cleaningIndex = index; work = Map.MapRules.Current.Prison ? world.Messes[index].Work : 0; }
            cleaningHeartbeat = Time.time;
            sweepUntil = sweeping ? Time.time + .18f : 0;
        }
        private void TickCleaning()
        {
            if (!IsServer || cleaningIndex < 0) return;
            var world = FindFirstObjectByType<Map.Playground>();
            if (Time.time - cleaningHeartbeat > .5f || world == null || cleaningIndex >= world.Messes.Count || world.Messes[cleaningIndex] == null || !world.Messes[cleaningIndex].CanClean(movement))
            { cleaningIndex = -1; return; }
            bool sweeping = sweepUntil > Time.time;
            work += Time.deltaTime * GetComponent<PlayerNeeds>().CleaningSpeedMultiplier * (sweeping ? Mop.SweepSpeed : 1f);
            world.Messes[cleaningIndex].Work = work;
            requiredWork = world.Messes[cleaningIndex].CleaningSeconds;
            if (work < requiredWork) return;
            world.Messes[cleaningIndex].Work = 0;
            if (!Mop.Finish(world, world.Messes[cleaningIndex], movement, sweeping)) { cleaningIndex = -1; return; }
            GetComponent<PlayerNeeds>().AddDisgust(NeedsRules.CleaningDisgust);
            cleaningIndex = -1;
        }
        internal bool Active => cleaningIndex >= 0;
        internal void Cancel() => cleaningIndex = -1;
        private void Update() { if (IsSpawned) TickCleaning(); }
    }
}
