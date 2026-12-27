using NatureCalls.Core;
using NUnit.Framework;

namespace NatureCalls.Tests
{
    public sealed class BowlTests
    {
        [Test]
        public void FootprintCountsOverlapsOncePerFloor()
        {
            var area = new Footprint();
            var portion = new Portion(new Author(0), StoolKind.Soft, 3);
            area.Cover(0, 0, 10, portion);
            int first = area.Tiles;
            Assert.That(first, Is.Positive);
            area.Cover(0, 0, 10, portion);
            Assert.That(area.Tiles, Is.EqualTo(first));
            area.Cover(0, 3, 10, portion);
            Assert.That(area.Tiles, Is.EqualTo(2 * first));
            Assert.That(Footprint.TileArea, Is.EqualTo(.0025));
        }

        [TestCase(0, 0, false)]
        [TestCase(1, 0, false)]
        [TestCase(2, 1, false)]
        [TestCase(3, 2, true)]
        [TestCase(4, 3, true)]
        public void FlushKeepsAuthorsInOrder(int count, int returns, bool blocked)
        {
            var bowl = new Bowl();
            for (int i = 0; i < count; i++)
                bowl.Deposit(new Portion(new Author((ulong)i), StoolKind.Soft, 64 - i));
            var output = bowl.Flush();
            Assert.That(output.Length, Is.EqualTo(returns));
            Assert.That(bowl.Blocked, Is.EqualTo(blocked));
            for (int i = 0; i < returns; i++)
            {
                Assert.That(output[i].Author.Id, Is.EqualTo(i));
                Assert.That(output[i].Amount, Is.EqualTo(64 - i));
            }
            Assert.That(bowl.Count, Is.Zero);
            Assert.That(bowl.Flush(), Is.Empty);
            if (!blocked) return;
            bowl.Deposit(output[0]);
            bowl.Flush();
            Assert.That(bowl.Count, Is.EqualTo(1));
            bowl.Unblock();
            bowl.Flush();
            Assert.That(bowl.Count, Is.Zero);
        }

        [Test]
        public void LooseCoversMoreAndDriesAtTheSameDeadline()
        {
            var normal = new Portion(default, StoolKind.Soft, 10);
            var loose = new Portion(default, StoolKind.Loose, 10);
            Assert.That(loose.Area, Is.GreaterThan(normal.Area));
            Assert.That(loose.CleaningTime(40), Is.LessThan(normal.CleaningTime(40)));
            Assert.That(loose.CleaningTime(40), Is.GreaterThan(loose.CleaningTime(0)));
            Assert.That(loose.CleaningTime(Portion.DrySeconds), Is.EqualTo(float.PositiveInfinity));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new Portion(default, StoolKind.Loose, 65));
        }
    }
}
