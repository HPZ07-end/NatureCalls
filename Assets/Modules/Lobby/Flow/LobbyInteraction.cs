using NatureCalls.Core;
using NatureCalls.Network;
using NatureCalls.UI;
using NatureCalls.Player;
using Unity.Netcode;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>
    /// Shared lookups for lobby props: the local walker and the current room member.
    /// The lobby MonoBehaviours live in files named after their class (Unity resolves a scene
    /// component through its script file), so this file keeps the shared static helper only.
    /// </summary>
    internal static class LobbyLocal
    {
        public static Movement Player
        {
            get
            {
                var manager = NetworkManager.Singleton;
                var player = manager != null ? manager.LocalClient?.PlayerObject : null;
                if (player != null) return player.GetComponent<Movement>();
                var world = UnityEngine.Object.FindFirstObjectByType<Playground>();
                return world != null ? world.OfflinePlayer : null;
            }
        }

        public static LobbyController OfflineController { get; set; }
        public static LobbyFlow Offline => OfflineController != null ? OfflineController.OfflineFlow : null;

        public static LobbyRoom Room => LobbyRoom.Current;

        public static LobbyMember Member
        {
            get
            {
                var room = Room;
                return room != null && room.TryGetMember(room.LocalClientId, out var member) ? member : default;
            }
        }

        public static bool HasMember
        {
            get
            {
                var room = Room;
                return room != null && room.TryGetMember(room.LocalClientId, out _);
            }
        }

        public static bool InRoom => Room != null;

        public static string ColorName(int color) => LobbyPalette.NameOf(color);
    }
}
