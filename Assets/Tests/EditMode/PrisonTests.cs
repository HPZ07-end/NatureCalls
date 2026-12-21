using NatureCalls.Core;
using NUnit.Framework;

namespace NatureCalls.Tests
{
    public sealed class PrisonTests
    {
        readonly PrisonSettings cfg = new();
        [TestCase(1,0,0,0,0,20)]
        [TestCase(0,2,0,0,0,10)]
        [TestCase(0,0,1,0,0,25)]
        [TestCase(0,0,0,1,0,10)]
        [TestCase(0,0,0,0,3,9)]
        public void Inspection(int absent,int cell,int posters,int toilets,int outside,int cost)
        {
            var state = new PrisonState(cfg) { Result = Escape.Playing, Elapsed = 70 };
            Assert.IsTrue(state.Calling);
            Assert.IsFalse(state.Due);
            state.Elapsed += 10;
            Assert.IsTrue(state.Due);
            state.Inspect(absent,cell,posters,toilets,outside);
            Assert.AreEqual(cost,state.Alert);
            Assert.AreEqual(140,state.Next);
            state.Inspect(0,0,0,0,0);
            Assert.AreEqual(cost,state.Alert);
        }
        [Test] public void LooseProbabilityIsRelative()
        {
            int count = 0;
            for (int i=0;i<1000;i++)
                if (StoolRules.Roll(false,0,false,0,(i+.5f)/1000,cfg.LooseBonus) == StoolKind.Loose) count++;
            Assert.AreEqual(210,count);
        }
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void UnevenStepsDoNotCauseImbalanceAtAnyDifficulty(int difficulty)
        {
            var gait = new Player.GaitState();
            gait.Tick(1,true,false,.01f,true,difficulty);
            gait.Tick(-1,true,false,.35f,true,difficulty);
            gait.Tick(1,true,false,.44f,true,difficulty);
            Assert.That(gait.Steps, Is.EqualTo(3));
            Assert.That(gait.Balance, Is.Zero);
            Assert.That(gait.Falling, Is.False);
        }
        [Test] public void Lockdown()
        {
            var state = new PrisonState(cfg) { Result = Escape.Playing };
            state.Inspect(4,2,1,1,2);
            Assert.AreEqual(100,state.Alert);
            Assert.AreEqual(Escape.Failed,state.Evaluate(2,2));
        }
        [Test] public void Strike()
        {
            var p = new Progress();
            for (int i=1;i<=45;i++) Assert.AreEqual(i<=40 && i%5==0,p.Strike(cfg.Wall,cfg.RubbleEvery));
            Assert.AreEqual(40,p.Hits);
        }
        [Test] public void Pocket()
        {
            var p = new Pocket();
            for (int i=0;i<4;i++) Assert.AreEqual(i<3,p.Take(3));
            Assert.AreEqual(0,p.Drop(true,false));
            Assert.AreEqual(2,p.Count);
            Assert.AreEqual(1,p.Drop(false,false));
            p.Take(3);
            Assert.AreEqual(2,p.Drop(true,true));
            Assert.Zero(p.Count);
        }
        [Test] public void Cart()
        {
            var state = new PrisonState(cfg);
            for (int i=0;i<8;i++) Assert.IsTrue(state.Clean(true));
            Assert.IsFalse(state.Clean(true));
            Assert.IsTrue(state.Clean(false));
            state.Dirt = 0;
            Assert.IsTrue(state.Clean(true));
        }
        [TestCase(PlayerBodyType.Swift,1.4f,2,1,1,.8f,1,.7f)]
        [TestCase(PlayerBodyType.Balanced,1,3,1.5f,.8f,1,1,1)]
        [TestCase(PlayerBodyType.Tall,.7f,5,1,1,1.5f,1.3f,1.5f)]
        public void Body(PlayerBodyType type,float crawl,int cap,float endurance,float balance,float dig,float load,float push)
        {
            var b = cfg.Body(type);
            CollectionAssert.AreEqual(new[]{crawl,cap,endurance,balance,dig,load,push},
                new[]{b.Crawl,b.Capacity,b.Endurance,b.Imbalance,b.Dig,b.Load,b.Push});
        }
        [Test] public void ClockStopsWhenPausedAndCannotSettleTwice()
        {
            var state = new PrisonState(cfg) { Result = Escape.Playing };
            for (int i = 0; i < 59999; i++) state.Advance(.01f);
            state.Advance(0);
            state.Advance(-1);
            Assert.AreEqual(Escape.Playing, state.Evaluate(0, 2));
            state.Advance(.02f);
            Assert.AreEqual(Escape.Failed, state.Evaluate(0, 2));
            Assert.AreEqual(Escape.Failed, state.Evaluate(2, 2));
            Assert.AreEqual(600, state.Elapsed);
        }

        [TestCase(600,0,Escape.Failed)]
        [TestCase(600,1,Escape.Partial)]
        [TestCase(480,1,Escape.Playing)]
        [TestCase(599,1,Escape.Playing)]
        [TestCase(599,2,Escape.Won)]
        public void Result(float elapsed,int escaped,Escape result)
        {
            var state = new PrisonState(cfg){Elapsed=elapsed,Result=Escape.Playing};
            Assert.AreEqual(result,state.Evaluate(escaped,2));
        }
    }
}
