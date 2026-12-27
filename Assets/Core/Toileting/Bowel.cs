using System;

namespace NatureCalls.Core
{
    public enum Exertion : byte { Rest, Walk, Run, Crouch }

    // Sampled at the gameplay boundary. No dependency on a particular movement or interaction controller.
    public readonly struct BowelContext
    {
        public readonly Exertion Activity;
        public readonly bool NearMess, NearToilet, InStall;
        public readonly StoolKind Kind;
        public readonly float Rate;
        public BowelContext(StoolKind kind, Exertion activity = Exertion.Rest, bool nearMess = false,
            bool nearToilet = false, bool inStall = false, float rate = 1)
        {
            if (!(rate >= 0 && rate <= 100)) throw new ArgumentOutOfRangeException(nameof(rate));
            Activity = activity;
            NearMess = nearMess;
            NearToilet = nearToilet;
            InStall = inStall;
            Kind = kind;
            Rate = rate;
        }
    }

    // An immutable HUD/network projection. Cell zero is the inlet, 63 is the outlet.
    public readonly struct BowelState
    {
        public readonly ulong Cells;
        public readonly int Urge;
        public readonly byte WaveTicks;
        public readonly bool Pain;
        public BowelState(ulong cells, int urge, byte waveTicks, bool pain)
        {
            Cells = cells;
            Urge = urge;
            WaveTicks = waveTicks;
            Pain = pain;
        }

        public bool Occupied(int index) => (uint)index < Bowel.Capacity && (Cells & (1UL << index)) != 0;
        public bool CanRelease => Occupied(Bowel.Capacity - 1) && Urge >= Bowel.Threshold;
        public bool Slowed => AtOutlet >= Bowel.Capacity / 2;
        public bool Contracting => WaveTicks != 0;
        public int AtOutlet
        {
            get
            {
                int count = 0;
                for (ulong bits = Cells; (bits & Bowel.Outlet) != 0; bits <<= 1) count++;
                return count;
            }
        }
    }

    /// <summary>Fixed-step, authority-only simulation. The first tuning pass uses 20 ticks per second.</summary>
    public sealed class Bowel
    {
        public const int Capacity = 64, Threshold = 40, WaveDuration = 24;
        public const double Step = .05;
        internal const ulong Outlet = 1UL << (Capacity - 1);
        private const int Protection = 100, PainDelay = 100;
        private ulong cells, wave;
        private double remainder, clock, production, impulse;
        private int urge, protection, painTicks, reserved;
        private byte ticks;
        private bool unwiped, relieved, wasInside;
        public BowelState State => new(cells, urge, ticks, cells == ulong.MaxValue);
        public bool Forced => painTicks >= PainDelay && reserved == 0;
        public bool Protected => protection > 0;
        public bool Releasing => reserved > 0;

        public void Advance(double seconds, in BowelContext context)
        {
            if (!(seconds >= 0) || double.IsInfinity(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
            remainder += seconds;
            while (remainder + 1e-9 >= Step)
            {
                remainder -= Step;
                Tick(context);
            }
        }

        private void Tick(in BowelContext context)
        {
            if (!context.InStall) relieved = false;
            bool entering = context.InStall && !wasInside;
            wasInside = context.InStall;
            double elapsed = Step * context.Rate;
            bool loose = context.Kind == StoolKind.Loose;
            // u(t) is a square pulse. v(t) is a periodic drive, modified independently by surroundings.
            if (clock % 6 < 3) production += elapsed * (loose ? 4 : 2);
            double activity = context.Activity switch
            {
                Exertion.Run => 1.6, Exertion.Walk => 1.2, Exertion.Crouch => 1.4, _ => 1
            };
            if (protection > 0) protection--;
            else if (ticks == 0)
            {
                impulse += elapsed * (.25 + .05 * Math.Sin(clock)) * activity *
                    (context.NearMess ? 1.3 : 1) * (context.NearToilet ? 1.4 : 1) * (loose ? 1.6 : 1);
                if (impulse >= 1) { impulse -= 1; Contract(); }
            }
            clock += elapsed;
            bool arrived = false;
            if (ticks > 0)
            {
                // Twelve advances over 1.2 s. The HUD uses this same phase counter.
                if ((ticks & 1) == 0) arrived = Push(wave);
                if (--ticks == 0) wave = 0;
            }
            while (production >= 1)
            {
                production -= 1;
                if (cells == ulong.MaxValue) continue;
                arrived |= Push(cells);
                cells |= 1;
            }
            if (unwiped && arrived)
            {
                unwiped = false;
                Contract();
            }
            if ((cells & Outlet) != 0)
            {
                if (entering && !relieved) urge += 10;
                urge = Math.Min(1000, urge + (context.InStall && !relieved ? 2 : 1));
            }
            if (cells == ulong.MaxValue) painTicks = Math.Min(PainDelay, painTicks + 1);
            else painTicks = 0;
        }

        // Move from the outlet back towards the inlet. Only the original cohort receives the extra step.
        private bool Push(ulong moving)
        {
            ulong before = cells;
            for (ulong bit = Outlet >> 1; bit != 0 && moving != 0; bit >>= 1)
            {
                if ((moving & bit) == 0) continue;
                moving &= ~bit;
                ulong next = bit << 1;
                if ((cells & next) != 0) continue;
                cells = (cells & ~bit) | next;
                if ((wave & bit) != 0) wave = (wave & ~bit) | next;
            }
            return (before & Outlet) == 0 && (cells & Outlet) != 0;
        }

        private void Contract()
        {
            wave = cells;
            ticks = WaveDuration;
        }

        public bool Begin()
        {
            if (Releasing || !(State.CanRelease || Forced)) return false;
            reserved = State.AtOutlet;
            return true;
        }

        public void Cancel() => reserved = 0;

        // Only remove the contiguous portion that was at the outlet when release started.
        public int Finish()
        {
            int amount = reserved;
            if (amount == 0) return 0;
            reserved = 0;
            cells &= ulong.MaxValue >> (amount - 1) >> 1;
            wave &= cells;
            urge = 0;
            painTicks = 0;
            relieved = true;
            unwiped = true;
            return amount;
        }

        public void Wipe()
        {
            unwiped = false;
            protection = Protection;
            wave = ticks = 0;
            impulse = 0;
        }
    }
}
