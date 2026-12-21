using NatureCalls.Core;
using NatureCalls.Player;
using Unity.Netcode;
using UnityEngine;

namespace NatureCalls.Network
{
    /// <summary>Shares a player's identity color (by room slot) and outfit; both are written by the host.</summary>
    [RequireComponent(typeof(NetworkObject), typeof(PlayerAppearance))]
    public sealed class AvatarAppearance : NetworkBehaviour
    {
        public NetworkVariable<int> ColorIndex = new(0);
        // Server-write; -1 (direct play without a Lobby room) shows the identity color instead.
        public NetworkVariable<int> OutfitIndex = new(-1);
        public NetworkVariable<PlayerBodyType> BodyType = new(PlayerBodyType.Balanced);
        private readonly NetworkVariable<bool> pantsState = new(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private PlayerAppearance appearance;

        public override void OnNetworkSpawn()
        {
            appearance = GetComponent<PlayerAppearance>();
            if (IsServer)
            {
                // The lobby mirror owns the identity color; outside a room the connection slot does.
                var room = LobbyRoom.Current;
                ColorIndex.Value = room != null && room.TryGetMember(OwnerClientId, out var member)
                    ? member.Color : Session.Instance.Slot(OwnerClientId);
            }
            ColorIndex.OnValueChanged += AppearanceChanged;
            OutfitIndex.OnValueChanged += AppearanceChanged;
            BodyType.OnValueChanged += BodyTypeChanged;
            pantsState.OnValueChanged += PantsChanged;
            appearance.SetPants(pantsState.Value);
            RefreshAppearance();
            if (IsOwner && OutfitIndex.Value < 0) SetDirectBodyTypeRpc(LocalProfile.BodyType);
            name = "Player " + (ColorIndex.Value + 1) + (IsOwner ? " (you)" : " (remote)");
        }

        private void AppearanceChanged(int previous, int current) => RefreshAppearance();
        private void BodyTypeChanged(PlayerBodyType previous, PlayerBodyType current) => RefreshAppearance();
        private void PantsChanged(bool previous, bool lowered) => appearance.SetPants(lowered);

        internal void PublishPants(bool lowered)
        {
            if (IsSpawned && IsOwner && Map.MapRules.Current.UsesClothing) pantsState.Value = lowered;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SetDirectBodyTypeRpc(PlayerBodyType bodyType)
        {
            if (OutfitIndex.Value < 0 && OutfitSelection.IsValidBodyType(bodyType)) BodyType.Value = bodyType;
        }

        private void RefreshAppearance()
        {
            appearance.SetBodyType(BodyType.Value);
            if (OutfitIndex.Value >= 0 && appearance.Catalog != null && appearance.Catalog.Contains(OutfitIndex.Value))
                appearance.ApplyOutfit(OutfitIndex.Value);
            else
                appearance.ApplyIdentityColor(LobbyPalette.ColorOf(ColorIndex.Value));
        }

        public override void OnNetworkDespawn()
        {
            ColorIndex.OnValueChanged -= AppearanceChanged;
            OutfitIndex.OnValueChanged -= AppearanceChanged;
            BodyType.OnValueChanged -= BodyTypeChanged;
            pantsState.OnValueChanged -= PantsChanged;
        }
    }
}
