using System;
using System.Collections.Generic;
using Unity.Netcode;

namespace NatureCalls.Network
{
    public sealed partial class LobbyRoom
    {
        // Only send the opaque room name to connected members. Never derive it from a public room code.
        readonly Dictionary<ulong, string> voiceMembers = new();
        string voiceKey;
        internal string VoiceKey { get; private set; }
        string groupChannel, spatialChannel;
        internal string VoiceChannel(bool spatial) => spatial ? spatialChannel : groupChannel;
        readonly Dictionary<ulong, string> voiceIds = new();
        internal string VoiceId(ulong client) => voiceIds.TryGetValue(client, out var id) ? id : null;

        [Rpc(SendTo.Server)]
        internal void RegisterVoiceRpc(string playerId, RpcParams rpc = default)
        {
            ulong client = rpc.Receive.SenderClientId;
            if (!TryGetMember(client, out _) || string.IsNullOrWhiteSpace(playerId) || playerId.Length > 64 ||
                voiceMembers.ContainsKey(client) || voiceMembers.ContainsValue(playerId)) return;
            voiceMembers.Add(client, playerId);
            voiceKey ??= Guid.NewGuid().ToString("N");
            foreach (var pair in voiceMembers)
            {
                SendVoiceMember(client, pair.Key, pair.Value);
                if (pair.Key != client) SendVoiceMember(pair.Key, client, playerId);
            }
        }

        void RemoveVoiceMember(ulong client)
        {
            if (!voiceMembers.Remove(client)) return;
            voiceKey = Guid.NewGuid().ToString("N");
            foreach (ulong target in voiceMembers.Keys)
                foreach (var pair in voiceMembers)
                    SendVoiceMember(target, pair.Key, pair.Value);
        }

        void SendVoiceMember(ulong target, ulong member, string id) =>
            VoiceMemberRpc(voiceKey, member, id, RpcTarget.Single(target, RpcTargetUse.Temp));

        [Rpc(SendTo.SpecifiedInParams)]
        void VoiceMemberRpc(string key, ulong client, string id, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != NetworkManager.ServerClientId) return;
            if (VoiceKey != key)
            {
                voiceIds.Clear();
                VoiceKey = key;
                groupChannel = key + "-all";
                spatialChannel = key + "-near";
            }
            voiceIds[client] = id;
        }
    }
}
