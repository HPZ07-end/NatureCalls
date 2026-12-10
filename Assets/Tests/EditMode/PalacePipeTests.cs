using NatureCalls.Core;
using NUnit.Framework;

namespace NatureCalls.Tests
{
    public sealed class PalacePipeTests
    {
        [Test]
        public void BlockageAndRepairPreserveWater()
        {
            var p=new PalacePipeState(8,6){Load=100};p.Add(7,true);
            Assert.That(p.DrainTo(null,1),Is.Zero);
            p.Clear();Assert.That(p.Volume,Is.EqualTo(7));Assert.That(p.Dirty,Is.True);
            Assert.That(p.DrainTo(null,1),Is.EqualTo(6));Assert.That(p.Volume,Is.EqualTo(1));
        }
        [Test]
        public void DownstreamCapacityLimitsTransfer()
        {
            var fixture=new PalacePipeState(20,2);var branch=new PalacePipeState(8,6){Load=100};
            fixture.Add(10,true);branch.Add(7,false);
            Assert.That(fixture.DrainTo(branch,2),Is.EqualTo(1));Assert.That(branch.Dirty,Is.True);
            Assert.That(fixture.Volume+branch.Volume,Is.EqualTo(17));
            Assert.That(fixture.DrainTo(branch,1),Is.Zero);
        }
        [Test]
        public void PartialBlockageReducesRateAndOverflowIsConserved()
        {
            var p=new PalacePipeState(2,1.2f){Load=60};p.Add(5,true);
            float drained=p.DrainTo(null,1),overflow=p.Overflow();
            Assert.That(drained,Is.EqualTo(.48f).Within(.0001));
            Assert.That(drained+overflow+p.Volume,Is.EqualTo(5).Within(.0001));
        }
        [Test]
        public void LocalRepairDoesNotClearSharedBlockage()
        {
            var local=new PalacePipeState(4,4){Load=100};var branch=new PalacePipeState(8,6){Load=100};
            local.Clear();Assert.That(branch.Conductance,Is.Zero);Assert.That(local.Conductance,Is.EqualTo(1));
        }
        [Test]
        public void SupplyBudgetIsProportional()
        {
            float scale=PalacePipeState.SupplyScale(5,4);
            Assert.That(5*scale,Is.EqualTo(4));Assert.That(PalacePipeState.SupplyScale(0,4),Is.Zero);
        }
    }
}
