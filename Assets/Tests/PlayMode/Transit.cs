using NatureCalls.Player;
using NUnit.Framework;

namespace NatureCalls.Tests
{
    internal static class Transit
    {
        public static void Ready(Movement player) => Reach(player, false);
        public static void Full(Movement player) => Reach(player, true);
        public static void Reserve(Movement player)
        {
            Ready(player);
            Assert.That(player.GetComponent<PlayerNeeds>().Reserve(), Is.True);
        }

        private static void Reach(Movement player, bool full)
        {
            var needs = player.GetComponent<PlayerNeeds>();
            if (!needs.Ticking) needs.BeginRound(0);
            for (int i = 0; i < 4000; i++)
            {
                if (full ? needs.Transit.Pain : needs.CanRelease) return;
                needs.Advance(.05f);
            }
            Assert.Fail($"Transit failed to reach target. Cells {needs.Transit.Cells}, urge {needs.Transit.Urge}");
        }
    }
}
