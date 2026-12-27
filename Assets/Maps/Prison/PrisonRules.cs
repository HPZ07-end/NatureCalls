using NatureCalls.Core;
using NatureCalls.Player;

namespace NatureCalls.Map
{
    internal sealed class PrisonRules : IRoundRules
    {
        public double Duration(float reveal, float cleanup) => MapRules.Current.PrisonSettings.Duration;
        public void Begin() => Prison.Current.Begin();
        public void Advance(float seconds)
        {
            if (Prison.Current) Prison.Current.Advance(seconds);
        }
        public MatchWinner Evaluate(double elapsed, float tidiness, bool expired, ref MatchPhase phase)
        {
            phase = Prison.Current.Ended ? MatchPhase.Ended : MatchPhase.Playing;
            return MatchWinner.None;
        }
    }
}
