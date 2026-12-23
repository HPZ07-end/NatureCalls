using NatureCalls.Map;
using Unity.Netcode;
using UnityEngine;

namespace NatureCalls.Network
{
    // Fixtures use the shared interaction requests. Only what targets a person or moves the owner needs its own call.
    public sealed class PrisonSync : PlayerSync
    {
        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (!MapRules.Current.Prison) return;
            var room = LobbyRoom.Current;
            int slot = room && room.TryGetMember(OwnerClientId, out var member) ? member.Slot : (int)OwnerClientId;
            if (slot >= 0 && slot < Core.PrisonDay.Places) Prison.Current.Register(movement, slot);
        }

        /// <summary>The Condemned gives a Lifer away after the tunnel was found.</summary>
        internal static void Name(Prison prison, Prison.Prisoner from, int slot)
        {
            if (from.Player.TryGetComponent<PrisonSync>(out var sync) && sync.IsSpawned) sync.NameRpc(slot);
            else prison.Name(from.Slot, slot);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void NameRpc(int slot)
        {
            if (!ServerFacilities() || !Prison.Current || slot < 0 || slot >= Core.PrisonDay.Places) return;
            if (Prison.Current.Find(movement) is { } from) Prison.Current.Name(from.Slot, slot);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        internal void PushRpc(Vector3 delta)
        {
            if (MapRules.Current.PlayerPush && movement.Controlled) GetComponent<CharacterController>().Move(delta);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        internal void PlaceRpc(Vector3 at, float yaw) => movement.Place(at, yaw);
    }
}
