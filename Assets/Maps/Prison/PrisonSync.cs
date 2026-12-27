using NatureCalls.Map;
using Unity.Netcode;
using UnityEngine;

namespace NatureCalls.Network
{
    public sealed class PrisonSync : PlayerSync
    {
        float next;
        bool held;
        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (!MapRules.Current.Prison) return;
            var room = LobbyRoom.Current;
            int slot = room && room.TryGetMember(OwnerClientId,out var member) ? member.Slot : (int)OwnerClientId;
            if (slot >= 0 && slot < 4) Prison.Current.Register(movement,slot);
        }
        public void Send(bool interact, bool hold)
        {
            if (!IsOwner || !IsSpawned || !interact && held == hold && (!hold || Time.time < next)) return;
            held = hold;
            next = Time.time + .1f;
            ActionRpc(interact,hold,movement.Pitch >= 25);
        }
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        void ActionRpc(bool interact, bool hold, bool ground)
        {
            if (MapRules.Current.Prison && ServerFacilities()) Prison.Current.Request(movement,interact,hold,ground);
        }
        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        internal void PushRpc(Vector3 delta)
        {
            if (MapRules.Current.PlayerPush && movement.Controlled) GetComponent<CharacterController>().Move(delta);
        }
    }
}
