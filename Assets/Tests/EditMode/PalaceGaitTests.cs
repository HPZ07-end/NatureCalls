using NatureCalls.Player;
using NUnit.Framework;
namespace NatureCalls.Tests
{
    public sealed class PalaceGaitTests
    {
        private static void Tick(PalaceGaitState s,int sample,float seconds,bool released=false,bool eligible=true,bool clearance=true)
        {for(int i=0;i<(int)System.Math.Round(seconds*100);i++)s.Tick(sample,eligible,released,.01f,clearance);}
        private static void Step(PalaceGaitState s,int side,float interval,float hold=.06f)
        {Tick(s,side,hold);Tick(s,side*2,.14f);Tick(s,0,interval-hold-.14f,true);}
        [Test] public void UnequalIntervalsFallOnSeventhStartAndClearanceProtectsRecovery()
        {
            var s=new PalaceGaitState();
            for(int i=0;i<5;i++)Step(s,i%2==0?-1:1,i%2==0?.3f:.7f);
            Assert.That(s.Balance,Is.EqualTo(66).Within(.1));Assert.That(s.Falling,Is.False);
            Step(s,1,.7f);s.Tick(-1,true,false,.01f,true);Assert.That(s.Falling,Is.True);
            Tick(s,0,3,true,false,false);Assert.That(s.FallSeconds,Is.EqualTo(1.05f));
            Tick(s,0,.76f,true,false);Assert.That(s.Falling,Is.False);Assert.That(s.Protection,Is.GreaterThan(.9));
        }
        [Test] public void EqualStartIntervalsIgnoreDifferentHoldDurationsAndLongHoldNeverFalls()
        {
            var s=new PalaceGaitState();for(int i=0;i<40;i++)Step(s,i%2==0?-1:1,.55f,i%2==0?.06f:.35f);
            Assert.That(s.Balance,Is.Zero);Tick(s,-1,10);Assert.That(s.Falling,Is.False);Assert.That(s.Balance,Is.Zero);
        }
        [Test] public void StableRhythmAndStoppingRecoverAndRestartNeedsThreeStarts()
        {
            var s=new PalaceGaitState();Step(s,-1,.3f);Step(s,1,.7f);Step(s,-1,.5f);Assert.That(s.Balance,Is.EqualTo(22).Within(.01));
            Step(s,1,.5f);Step(s,-1,.5f);Assert.That(s.Balance,Is.LessThan(22));
            Tick(s,0,2,true);Assert.That(s.Balance,Is.Zero);
            Step(s,-1,.3f);Step(s,1,.7f);Assert.That(s.Balance,Is.Zero);
        }
        [Test] public void DeadzoneInvalidInputsAndRepeatedSameFootDoNotAccumulate()
        {
            var s=new PalaceGaitState();for(int i=0;i<20;i++)Step(s,i%2==0?-1:1,i%2==0?.4f:.5f);
            Assert.That(s.Balance,Is.Zero);for(int i=0;i<20;i++)Step(s,1,.3f);Assert.That(s.Balance,Is.Zero);
            Tick(s,-1,5,false,false);Assert.That(s.Falling,Is.False);
        }
    }
}
