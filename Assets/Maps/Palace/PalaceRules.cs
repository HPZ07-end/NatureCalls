using NatureCalls.Core;
using NatureCalls.Player;

namespace NatureCalls.Map
{
    // The scene owns observer, suspicion, collapse and the shared result.
    internal sealed class PalaceRules : IRoundRules
    {
        public double Duration(float reveal, float cleanup) => PalaceRound.Duration;
        public void Advance(float seconds) => PalaceRound.Current?.Advance(seconds);
        public void Begin() => PalaceRound.Current.BeginRound();
        public MatchWinner Evaluate(double elapsed, float tidiness, bool expired, ref MatchPhase phase)
        {
            var round = PalaceRound.Current;
            if (round != null && round.Phase != PalaceRoundPhase.Waiting)
                phase = round.Ended ? MatchPhase.Ended : MatchPhase.Playing;
            // The round presents its own result and waits for an explicit return.
            return MatchWinner.None;
        }
    }
}
