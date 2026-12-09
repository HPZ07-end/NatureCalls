using NatureCalls.Core;
using NUnit.Framework;
namespace NatureCalls.Tests
{
    public sealed class PalaceFlushTests
    {
        [Test] public void TwoDirtyNormalFlushesBlockAndFurtherWaterOverflows()
        {
            var state=new PalaceFlushState{Pollution=100};
            Assert.That(state.Flush(.6f,out var spill),Is.True);Assert.That(state.Pollution,Is.Zero);Assert.That(state.Load,Is.EqualTo(50));Assert.That(spill,Is.Zero);
            state.Refill(6);state.Pollution=100;
            state.Flush(.6f,out spill);Assert.That(state.Blocked,Is.True);Assert.That(state.Pollution,Is.EqualTo(50));Assert.That(state.Extra,Is.EqualTo(1.5f));
            state.Flush(.6f,out spill);Assert.That(spill,Is.EqualTo(.5f));Assert.That(state.Extra,Is.EqualTo(4));Assert.That(state.Pollution,Is.EqualTo(50));
        }
        [Test] public void StrongFlushRequiresSixLitresAndLeavesResidualLoad()
        {
            var s=new PalaceFlushState{Tank=3,Load=100,Pollution=100,Extra=4};
            Assert.That(s.Flush(1,out _),Is.False);Assert.That(s.Tank,Is.EqualTo(3));
            s.Refill(6);Assert.That(s.Flush(1,out var spill),Is.True);Assert.That(s.Load,Is.EqualTo(40));Assert.That(s.Blocked,Is.False);
            Assert.That(s.Tank,Is.Zero);Assert.That(s.Pollution,Is.Zero);Assert.That(s.Extra,Is.Zero);Assert.That(spill,Is.GreaterThan(0));
        }
        [Test] public void PartialFlushesAndEmptyFlushesConserveWater()
        {
            var s=new PalaceFlushState{Tank=1.5f,Pollution=100};s.Flush(.6f,out _);
            Assert.That(s.Tank,Is.Zero);Assert.That(s.Load,Is.EqualTo(25));Assert.That(s.Pollution,Is.EqualTo(50));
            Assert.That(s.Flush(.2f,out _),Is.False);s.Refill(100);Assert.That(s.Tank,Is.EqualTo(6));
            s.Pollution=0;s.Flush(.6f,out _);Assert.That(s.Load,Is.EqualTo(25));
        }
        [TestCase(.1f,0)][TestCase(.4f,1)][TestCase(.85f,1)][TestCase(.851f,2)]
        public void ChargeHasStableThresholds(float seconds,int tier)=>Assert.That(PalaceFlushState.Tier(seconds),Is.EqualTo(tier));
    }
}
