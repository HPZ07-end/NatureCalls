using NatureCalls.Core;
using NUnit.Framework;

namespace NatureCalls.Tests
{
    public sealed class BowelTests
    {
        private readonly BowelContext normal = new(StoolKind.Soft);
        private static int Count(BowelState state)
        {
            int count = 0;
            for (int i = 0; i < Bowel.Capacity; i++) if (state.Occupied(i)) count++;
            return count;
        }

        [Test]
        public void FirstWaveAdvancesEveryOtherTickForOnePointTwoSeconds()
        {
            var bowel = new Bowel();
            for (int i = 0; i < 200 && !bowel.State.Contracting; i++) bowel.Advance(Bowel.Step, normal);
            Assert.That(Bowel.WaveDuration * Bowel.Step, Is.EqualTo(1.2).Within(1e-6));
            Assert.That(bowel.State.WaveTicks, Is.EqualTo(23));
            var noProduction = new BowelContext(StoolKind.Soft, rate: 0);
            for (int remaining = 23; remaining > 0; remaining--)
            {
                var before = bowel.State.Cells;
                bowel.Advance(Bowel.Step, noProduction);
                Assert.That(bowel.State.Cells == before, Is.EqualTo(remaining % 2 == 1));
            }
            Assert.IsFalse(bowel.State.Contracting);
        }

        [Test]
        public void SameTimeDifferentFrameCadence()
        {
            var whole = new Bowel();
            var sliced = new Bowel();
            whole.Advance(33, normal);
            for (int i = 0; i < 1980; i++) sliced.Advance(1d / 60, normal);
            Assert.That(sliced.State, Is.EqualTo(whole.State));
            Assert.That(Count(whole.State), Is.EqualTo(36).Within(1));
        }

        [Test]
        public void FillDuringContractionDoesNotJoinWave()
        {
            var bowel = new Bowel();
            for (int i = 0; i < 600; i++)
            {
                var before = bowel.State;
                bowel.Advance(Bowel.Step, normal);
                if (bowel.State.WaveTicks < 2 || !bowel.State.Occupied(0) || Count(before) >= Count(bowel.State)) continue;
                bowel.Advance(Bowel.Step, normal);
                Assert.That(bowel.State.Occupied(0), Is.True);
                Assert.That(bowel.State.Occupied(1), Is.False);
                return;
            }
            Assert.Fail("No overlapping fill and contraction");
        }

        [Test]
        public void NoUrgeUntilArrivalAndNoWaveRequiredAtThreshold()
        {
            var bowel = new Bowel();
            var stall = new BowelContext(StoolKind.Soft, inStall: true);
            for (int i = 0; i < 1200; i++)
            {
                bowel.Advance(Bowel.Step, stall);
                if (bowel.State.AtOutlet == 0) Assert.That(bowel.State.Urge, Is.Zero);
                if (bowel.State.Urge < Bowel.Threshold) Assert.That(bowel.Begin(), Is.False);
                else if (!bowel.State.Contracting)
                {
                    int locked = bowel.State.AtOutlet;
                    int before = Count(bowel.State);
                    Assert.That(bowel.Begin(), Is.True);
                    Assert.That(bowel.Begin(), Is.False);
                    bowel.Advance(8, stall);
                    Assert.That(bowel.State.AtOutlet, Is.GreaterThan(locked));
                    int total = Count(bowel.State);
                    Assert.That(total, Is.GreaterThanOrEqualTo(before));
                    Assert.That(bowel.Finish(), Is.EqualTo(locked));
                    Assert.That(Count(bowel.State), Is.EqualTo(total - locked));
                    Assert.That(bowel.Finish(), Is.Zero);
                    return;
                }
            }
            Assert.Fail("No release window");
        }

        [Test]
        public void UnwipedArrivalTriggersOneFreshWave()
        {
            var bowel = new Bowel();
            for (int i = 0; i < 2000 && !bowel.State.CanRelease; i++) bowel.Advance(Bowel.Step, normal);
            Assert.That(bowel.Begin());
            Assert.That(bowel.Finish(), Is.Positive);
            for (int i = 0; i < 2000 && bowel.State.AtOutlet == 0; i++) bowel.Advance(Bowel.Step, normal);
            Assert.That(bowel.State.AtOutlet, Is.Positive);
            Assert.That(bowel.State.WaveTicks, Is.EqualTo(Bowel.WaveDuration));
            bowel.Advance(Bowel.Step, normal);
            Assert.That(bowel.State.WaveTicks, Is.EqualTo(Bowel.WaveDuration - 1));
        }

        [Test]
        public void WipingCancelsWaveWithoutStoppingProduction()
        {
            var bowel = new Bowel();
            for (int i = 0; i < 150 && !bowel.State.Contracting; i++) bowel.Advance(Bowel.Step, normal);
            Assert.That(bowel.State.Contracting);
            int count = Count(bowel.State);
            bowel.Wipe();
            for (int i = 0; i < 99; i++)
            {
                bowel.Advance(Bowel.Step, normal);
                Assert.That(bowel.State.Contracting, Is.False);
            }
            Assert.That(Count(bowel.State), Is.GreaterThan(count));
        }

        [Test]
        public void LooseAcceleratesAndFullBowelForcesExactlyOneRelease()
        {
            var bowel = new Bowel();
            var loose = new BowelContext(StoolKind.Loose, Exertion.Run, true, true);
            bowel.Advance(35, loose);
            Assert.That(bowel.State.Pain);
            Assert.That(bowel.Forced, Is.False);
            bowel.Advance(6, loose);
            Assert.That(bowel.Forced);
            Assert.That(bowel.Begin());
            Assert.That(bowel.Finish(), Is.EqualTo(64));
            Assert.That(bowel.State.Cells, Is.Zero);
            Assert.That(bowel.Forced, Is.False);
        }
    }
}
