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
        private float cleaningBegan, cleaningHeartbeat;
        public float CleaningProgress => cleaningIndex < 0 ? 0 : Mathf.Clamp01((Time.time - cleaningBegan) / NeedsRules.CleaningSeconds);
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
            if (ServerFacilities() == null || world == null || index < 0 || index >= world.Messes.Count || world.Messes[index] == null || !world.Messes[index].CanClean(movement))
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
        internal bool Active => cleaningIndex >= 0;
        internal void Cancel() => cleaningIndex = -1;
        private void Update() { if (IsSpawned) TickCleaning(); }
    }
}
