using NatureCalls.Player;
using NUnit.Framework;
namespace NatureCalls.Tests
{
    public sealed class PalaceGaitTests
    {
        private static void Tick(PalaceGaitState s,int sample,float seconds,bool released=false,bool eligible=true,bool clearance=true)
        {for(int i=0;i<(int)System.Math.Round(seconds*100);i++)s.Tick(sample,eligible,released,.01f,clearance);}
        private static void Step(PalaceGaitState s,int side,float hold)
        {Tick(s,side,hold);Tick(s,side*2,.14f);Tick(s,0,.01f,true);}
        [Test] public void EqualStepsRemainStableAndSevenUnequalPairsFall()
        {
            var s=new PalaceGaitState();for(int i=0;i<100;i++){Step(s,-1,.2f);Step(s,1,.2f);}Assert.That(s.Balance,Is.Zero);Assert.That(s.Falling,Is.False);
            for(int i=0;i<6;i++){Step(s,-1,.2f);Step(s,1,.55f);}Assert.That(s.Balance,Is.EqualTo(97.2f).Within(.1));Assert.That(s.Falling,Is.False);
            Step(s,-1,.2f);Step(s,1,.55f);Assert.That(s.Falling,Is.True);Assert.That(s.FallSide,Is.EqualTo(1));
        }
        [Test] public void OppositeStepsAndRestRecoverAndInvalidInputIsExcluded()
        {
            var s=new PalaceGaitState();Step(s,-1,.2f);Step(s,1,.55f);Step(s,-1,.55f);Step(s,1,.2f);Assert.That(s.Balance,Is.EqualTo(0).Within(.01));
            Step(s,-1,.2f);Step(s,1,.55f);Tick(s,0,1.2f,true);Assert.That(s.Balance,Is.Zero);
            Tick(s,1,5,false,false);Assert.That(s.Falling,Is.False);
        }
        [Test] public void SingleHoldWarnsFallsWaitsForClearanceAndProtectsRecovery()
        {
            var s=new PalaceGaitState();Tick(s,-1,1.21f);Assert.That(s.HoldWarning,Is.True);Assert.That(s.Falling,Is.False);
            Tick(s,-1,.4f);Assert.That(s.Falling,Is.True);Tick(s,0,3,true,false,false);Assert.That(s.FallSeconds,Is.EqualTo(1.05f));
            Tick(s,0,.76f,true,false,true);Assert.That(s.Falling,Is.False);Assert.That(s.Protection,Is.GreaterThan(.9));Assert.That(s.Balance,Is.Zero);
        }
        [Test] public void TimingDeadzoneAndCapAreAppliedOnlyToCompletedPairs()
        {
            var s=new PalaceGaitState();Step(s,-1,.2f);Assert.That(s.Balance,Is.Zero);Step(s,1,.28f);Assert.That(s.Balance,Is.Zero);
            Step(s,-1,.2f);Step(s,1,1f);Assert.That(s.Balance,Is.EqualTo(19.2f).Within(.05));
        }
    }
}
