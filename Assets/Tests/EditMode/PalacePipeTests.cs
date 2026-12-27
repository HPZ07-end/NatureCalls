using NatureCalls.Core;
using NUnit.Framework;

namespace NatureCalls.Tests
{
    public sealed class PalacePipeTests
    {
        [Test]
        public void StoredWaterNeverExceedsFixtureCapacity()
        {
            var water = new PipeState(2);
            Assert.That(water.Add(3, false), Is.EqualTo(2));
            Assert.That(water.Take(.5f), Is.EqualTo(.5f));
            Assert.That(water.Volume, Is.EqualTo(1.5f));
        }
    }
}
