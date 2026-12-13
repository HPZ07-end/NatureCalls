using NatureCalls.Core;
using NatureCalls.Player;

namespace NatureCalls.Map
{
    internal interface IRoundRules
    {
        double Duration(float reveal, float cleanup);
        void Begin();
        void Advance(float seconds);
        MatchWinner Evaluate(double elapsed, float tidiness, bool expired, ref MatchPhase phase);
    }

    internal sealed class VersusRules : IRoundRules
    {
        public double Duration(float reveal, float cleanup) => reveal + Match.RoundSeconds + cleanup;
        public void Advance(float seconds) => Match.TickOfflineRound();
        public void Begin() => MatchContext.Phase = MatchPhase.Reveal;

        public MatchWinner Evaluate(double elapsed, float tidiness, bool expired, ref MatchPhase phase)
        {
            if (phase == MatchPhase.Ended) return MatchWinner.None;
            if (phase == MatchPhase.Reveal && elapsed >= 0) phase = MatchPhase.Playing;
            if (phase == MatchPhase.Playing && tidiness <= 0) return MatchWinner.Saboteur;
            return expired ? MatchWinner.Keepers : MatchWinner.None;
        }
    }
}
