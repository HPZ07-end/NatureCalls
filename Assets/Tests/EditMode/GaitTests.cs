using NatureCalls.Player;
using NUnit.Framework;
namespace NatureCalls.Tests
{
    public sealed class GaitTests
    {
        private static void Tick(GaitState s,int sample,float seconds,bool released=false,bool eligible=true,bool clearance=true)
        {for(int i=0;i<(int)System.Math.Round(seconds*100);i++)s.Tick(sample,eligible,released,.01f,clearance);}
        private static void Step(GaitState s,int side,float interval,float hold=.06f)
        {Tick(s,side,hold);Tick(s,side*2,.14f);Tick(s,0,interval-hold-.14f,true);}
        [Test] public void UnequalWalkingIntervalsNeverAccumulateBalanceOrFall()
        {
            var state = new GaitState();
            for (int i = 0; i < 100; i++) Step(state, i % 2 == 0 ? -1 : 1, i % 2 == 0 ? .3f : .7f);
            Assert.That(state.Balance, Is.Zero);
            Assert.That(state.Falling, Is.False);
            Assert.That(state.Steps, Is.GreaterThan(50));
        }
        [Test] public void EqualStartIntervalsIgnoreDifferentHoldDurationsAndLongHoldNeverFalls()
        {
            var s=new GaitState();for(int i=0;i<40;i++)Step(s,i%2==0?-1:1,.55f,i%2==0?.06f:.35f);
            Assert.That(s.Balance,Is.Zero);Tick(s,-1,10);Assert.That(s.Falling,Is.False);Assert.That(s.Balance,Is.Zero);
        }
        [Test] public void StoppingAndRestartingPreserveStableWalking()
        {
            var s=new GaitState();Step(s,-1,.3f);Step(s,1,.7f);Step(s,-1,.5f);Assert.That(s.Balance,Is.Zero);
            Step(s,1,.5f);Step(s,-1,.5f);Assert.That(s.Balance,Is.Zero);
            Tick(s,0,2,true);Assert.That(s.Balance,Is.Zero);
            Step(s,-1,.3f);Step(s,1,.7f);Assert.That(s.Balance,Is.Zero);
        }
        [Test] public void DeadzoneInvalidInputsAndRepeatedSameFootDoNotAccumulate()
        {
            var s=new GaitState();for(int i=0;i<20;i++)Step(s,i%2==0?-1:1,i%2==0?.4f:.5f);
            Assert.That(s.Balance,Is.Zero);for(int i=0;i<20;i++)Step(s,1,.3f);Assert.That(s.Balance,Is.Zero);
            Tick(s,-1,5,false,false);Assert.That(s.Falling,Is.False);
        }
    }
}
