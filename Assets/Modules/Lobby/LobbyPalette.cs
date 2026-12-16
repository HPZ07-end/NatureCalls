using UnityEngine;

namespace NatureCalls.Player
{
    /// <summary>
    /// The four identity colors of a lobby slot: matte polymer-clay tones, one per compartment and mirror.
    /// Order is the room-slot order used by <see cref="LobbyParticipant.Color"/> and the mirror swatches.
    /// </summary>
    public static class LobbyPalette
    {
        public static readonly Color[] Colors =
        {
            new(.12f, .5f, .9f),   // 蓝
            new(.95f, .35f, .15f), // 橙
            new(.65f, .3f, .85f),  // 紫
            new(.15f, .75f, .4f)   // 绿
        };

        public static readonly string[] Names = { "蓝色", "橙色", "紫色", "绿色" };

        public static int Count => Colors.Length;
        public static int Clamp(int index) => index < 0 || index >= Colors.Length ? 0 : index;
        public static Color ColorOf(int index) => Colors[Clamp(index)];
        public static string NameOf(int index) => Names[Clamp(index)];
        public static int Next(int index) => (Clamp(index) + 1) % Colors.Length;
    }
}
