using System.Collections.Generic;
using System.Linq;
using NatureCalls.Core;
using NUnit.Framework;

namespace NatureCalls.Tests
{
    public sealed class PrisonTests
    {
        readonly PrisonSettings cfg = new();
        PrisonDay day;
        Sighting[] seen;

        [SetUp] public void Begin()
        {
            day = new PrisonDay(cfg);
            day.Begin(new[] { 0, 1, 2, 3 });
            seen = Enumerable.Range(0,4).Select(_ => new Sighting { OnPost = true }).ToArray();
        }

        List<(Moment what, float at)> Run(float until)
        {
            var moments = new List<(Moment,float)>();
            float left = until - day.Elapsed;
            while (left > 0)
            {
                var moment = day.Advance(ref left);
                if (moment != Moment.None) moments.Add((moment,day.Elapsed));
            }
            return moments;
        }

        [Test] public void OneDayFollowsTheTimetable()
        {
            var moments = Run(1000);
            CollectionAssert.AreEqual(new[]{19.5f,197,367,424},moments.Where(m => m.what == Moment.Check).Select(m => m.at));
            CollectionAssert.AreEqual(new[]{30f,150,200,320,370},moments.Where(m => m.what == Moment.Segment).Select(m => m.at));
            Assert.AreEqual((Moment.LightsOut,490f),moments[^1]);
            Assert.AreEqual(cfg.Duration,day.Elapsed);
            Assert.IsTrue(day.Ended);
            float more = 5;
            Assert.AreEqual(Moment.None,day.Advance(ref more));
            Assert.AreEqual(490,day.Elapsed);
        }

        [Test] public void SmallStepsReachTheSameMoments()
        {
            int checks = 0;
            for (int i = 0; i < 60000 && !day.Ended; i++)
            {
                float step = .01f;
                while (step > 0) if (day.Advance(ref step) == Moment.Check) checks++;
            }
            Assert.AreEqual(4,checks);
            Assert.IsTrue(day.Ended);
        }

        [TestCase(1,0,1,0)]
        [TestCase(2,0,1,1)]
        [TestCase(3,1,1,1)]
        [TestCase(4,1,2,1)]
        public void RanksFollowTheHeadCount(int players,int detained,int lifers,int condemned)
        {
            day = new PrisonDay(cfg);
            day.Begin(Enumerable.Range(0,players).Reverse().ToArray());
            int Count(Rank rank) => day.Inmates.Count(i => i.Present && i.Rank == rank);
            Assert.AreEqual((detained,lifers,condemned),(Count(Rank.Detained),Count(Rank.Lifer),Count(Rank.Condemned)));
            CollectionAssert.AllItemsAreUnique(day.Inmates.Where(i => i.Present).Select(i => i.Cell));
        }

        [Test] public void OnlyTheCondemnedIsLockedByTheTimetable()
        {
            CollectionAssert.AreEqual(new[]{false,false,false,true},Enumerable.Range(0,4).Select(day.Locked));
            Assert.IsTrue(day.MayPull(3));
            Run(31);
            Assert.IsFalse(day.Locked(3));
            Assert.IsFalse(day.MayPull(3));
            Run(151);
            Assert.IsTrue(day.MayPull(3));
            Assert.IsFalse(day.MayPull(1));
            CollectionAssert.AreEqual(new[]{true,false,false,false},Enumerable.Range(0,4).Select(day.LatrineOpen));
        }

        [Test] public void AbsenceLocksForFifteenSecondsAndGoesLast()
        {
            Run(19.5f);
            seen[1].OnPost = seen[3].OnPost = false;
            var verdict = day.Inspect(seen);
            CollectionAssert.AreEqual(new[]{1},verdict.Escorted);
            Assert.IsTrue(day.CellLocked(day.Inmates[1].Cell));
            Run(30.1f);
            Assert.IsTrue(day.LatrineOpen(2));
            Assert.IsFalse(day.LatrineOpen(1));
            Run(34.6f);
            Assert.IsFalse(day.Locked(1));
            Run(37.1f);
            Assert.IsTrue(day.LatrineOpen(1));
        }

        [Test] public void LaborOrderDecidesTheQueue()
        {
            Run(160);
            Assert.IsTrue(day.Owes(1));
            Assert.IsFalse(day.Serve(0));
            Assert.IsTrue(day.Serve(2));
            Assert.IsFalse(day.Serve(2));
            Assert.IsTrue(day.Serve(3));
            Run(197);
            Assert.IsEmpty(day.Inspect(seen).Escorted);
            Assert.IsFalse(day.Serve(1));
            Run(200.1f);
            CollectionAssert.AreEqual(new[]{true,false,true,false},Enumerable.Range(0,4).Select(day.LatrineOpen));
            Run(203.6f);
            Assert.IsTrue(day.LatrineOpen(3));
            Assert.IsFalse(day.LatrineOpen(1));
            Run(207.1f);
            Assert.IsTrue(day.LatrineOpen(1));
        }

        [Test] public void DirtiestTakesTheDetainedsPlace()
        {
            Run(19.5f);
            seen[0].Public = 5;
            seen[1].Public = .99f;
            Assert.IsNull(day.Inspect(seen).Swap);
            Run(197);
            seen[1].Public = 1;
            seen[3].Public = 1.2f;
            var swap = day.Inspect(seen).Swap.Value;
            Assert.AreEqual((0,3,SwapReason.Dirt),(swap.First,swap.Second,swap.Reason));
            Assert.AreEqual(Rank.Condemned,day.Inmates[0].Rank);
            Assert.AreEqual(PrisonDay.DeathCell,day.Inmates[0].Cell);
            Assert.AreEqual(Rank.Detained,day.Inmates[3].Rank);
        }

        [TestCase(false,true,true)]
        [TestCase(true,true,false)]
        [TestCase(false,false,false)]
        public void IdleDetainedLosesToTheFirstWorker(bool mopped,bool dirty,bool swapped)
        {
            Run(160);
            day.Serve(2);
            day.Serve(1);
            if (mopped) day.Mopped(0);
            seen[0].OthersWet = dirty;
            Run(197);
            var verdict = day.Inspect(seen);
            Assert.AreEqual(swapped,verdict.Swap.HasValue);
            if (swapped) Assert.AreEqual((2,SwapReason.Merit),(verdict.Swap.Value.Second,verdict.Swap.Value.Reason));
        }

        [Test] public void NewDetainedIsSparedInTheSameLabor()
        {
            Run(160);
            day.Exchange(0,3,SwapReason.Rope);
            day.Serve(1);
            seen[3].OthersWet = true;
            Run(197);
            Assert.IsNull(day.Inspect(seen).Swap);
        }

        [Test] public void TunnelIsDugInStagesFoundOnceAndCostsALifer()
        {
            for (int i = 0; i < 4; i++) Assert.IsFalse(day.Strike(3));
            Assert.AreEqual(8,day.Tunnel);
            Assert.IsFalse(day.Strike(1));
            Run(19.5f);
            Assert.IsFalse(day.Inspect(seen).TunnelFound);
            Assert.AreEqual(8,day.Tunnel);
            for (int i = 0; i < 5; i++) Assert.IsFalse(day.Strike(3));
            Assert.IsTrue(day.Strike(3));
            Assert.IsFalse(day.MayDig(3));
            seen[2].InTunnel = true;
            Run(197);
            var verdict = day.Inspect(seen);
            Assert.IsTrue(verdict.TunnelFound);
            CollectionAssert.AreEqual(new[]{2},verdict.Escorted);
            Assert.AreEqual(3,day.Informer);
            Assert.IsFalse(day.MayDig(3));
            Assert.IsNull(day.Name(3,0));
            Assert.IsNull(day.Name(1,2));
            Assert.AreEqual(SwapReason.Named,day.Name(3,2).Value.Reason);
            Assert.AreEqual(Rank.Condemned,day.Inmates[2].Rank);
            Assert.AreEqual(Rank.Lifer,day.Inmates[3].Rank);
            Assert.IsTrue(day.MayDig(2));
        }

        [Test] public void ClientsReadTheSegmentFromTheClock()
        {
            var copy = new PrisonDay(cfg);
            foreach (float time in new[]{0f,19.4f,19.6f,150.1f,196.9f,197.1f,423,425,489})
            {
                Run(time);
                copy.Show(time,true,false);
                Assert.AreEqual(day.Index,copy.Index,time.ToString());
                Assert.AreEqual(day.CheckIn,copy.CheckIn,.001f,time.ToString());
            }
        }

        [Test] public void MoppingLeavesHalfAndPaysOldDebt()
        {
            var other = new Portion(new Author(1),StoolKind.Soft,21);
            var left = PrisonWaste.Half(other,Trace.Scrubbed);
            Assert.AreEqual((10,Trace.Scrubbed),((int)left.Value.Amount,left.Value.Trace));
            float credit = PrisonWaste.Credit(other,left);
            Assert.AreEqual(.165f,credit,.0001f);
            var own = PrisonWaste.Pay(new Portion(new Author(2),StoolKind.Soft,30),ref credit);
            Assert.AreEqual(25,own.Value.Amount);
            Assert.AreEqual(.015f,credit,.0001f);
            credit = 1;
            Assert.IsNull(PrisonWaste.Pay(new Portion(new Author(2),StoolKind.Loose,3),ref credit));
            Assert.AreEqual(1-.144f,credit,.0001f);
            Assert.IsNull(PrisonWaste.Half(new Portion(new Author(1),StoolKind.Soft,1),Trace.Scrubbed));
        }

        [Test] public void FourthDepositReturnsEverythingAndBlocks()
        {
            var bowl = new Bowl();
            for (int i = 0; i < 4; i++) bowl.Deposit(new Portion(new Author((ulong)i),StoolKind.Soft,5+i));
            CollectionAssert.AreEqual(new[]{5,6,7,8},bowl.Burst().Select(p => (int)p.Amount));
            Assert.Zero(bowl.Count);
            Assert.IsTrue(bowl.Blocked);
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

        [TestCase(PlayerBodyType.Swift,1.4f,1,.7f)]
        [TestCase(PlayerBodyType.Balanced,1,.8f,1)]
        [TestCase(PlayerBodyType.Tall,.7f,1,1.5f)]
        public void Body(PlayerBodyType type,float crawl,float balance,float push)
        {
            var b = cfg.Body(type);
            CollectionAssert.AreEqual(new[]{crawl,balance,push},new[]{b.Crawl,b.Imbalance,b.Push});
        }
    }
}
