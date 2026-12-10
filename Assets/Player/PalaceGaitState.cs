using System;
namespace NatureCalls.Player
{
    // Plain C# state; durations come from the local clock offline and the server clock online.
    public sealed class PalaceGaitState
    {
        public float Balance { get; private set; }
        public float HeldSeconds { get; private set; }
        public float FallSeconds { get; private set; } = -1;
        public int FallSide { get; private set; }
        public bool Falling => FallSeconds >= 0;
        public float Protection { get; private set; }
        public bool HoldWarning => HeldSeconds >= 1.2f;
        private int active, pending, lastFoot;
        private float pendingSeconds, idle, cycle = .28f;
        private bool released;
        public void Suspend() { active = pending = lastFoot = 0; HeldSeconds = idle = 0; cycle = .28f; released = false; }
        // sample: +/-1 held, +/-2 landing, 0 both feet planted. Only accepted steps enter here.
        public void Tick(int sample, bool eligible, bool allReleased, float dt, bool clearance)
        {
            if (dt <= 0 || !float.IsFinite(dt)) return;
            if (Falling)
            {
                Suspend();
                if (FallSeconds < 1.05f) FallSeconds = Math.Min(1.05f, FallSeconds + dt);
                else if (clearance) FallSeconds += dt;
                else FallSeconds = 1.05f;
                if (FallSeconds >= 1.8f) { FallSeconds = -1; Balance = 0; Protection = 1; }
                return;
            }
            Protection = Math.Max(0, Protection - dt);
            if (!eligible) { Suspend(); return; }
            cycle += dt;
            int side = Math.Sign(sample);
            if (side != 0 && active == 0 && Math.Abs(sample) == 1 && side != lastFoot && cycle >= .28f)
            { active = side; HeldSeconds = 0; released = false; idle = 0; cycle = 0; }
            if (active != 0)
            {
                if (sample == active && !released)
                {
                    HeldSeconds += dt;
                    if (HeldSeconds + .00001f >= 1.6f && Protection <= 0) Fall(active);
                }
                else released = true;
                if (!Falling && released && (sample == 0 || side != active))
                {
                    float duration = Math.Min(.6f, HeldSeconds);
                    if (Protection <= 0)
                    {
                        if (pending == -active)
                        {
                            float diff = active * (duration - pendingSeconds);
                            if (Math.Abs(diff) <= .08001f) Balance = TowardsZero(Balance, 12);
                            else Balance = Math.Clamp(Balance + Math.Sign(diff) * (Math.Abs(diff) - .08f) * 60, -100, 100);
                            pending = 0;
                            if (Math.Abs(Balance) >= 99.999f) Fall(Math.Sign(Balance));
                        }
                        else { pending = active; pendingSeconds = duration; }
                    }
                    lastFoot = active; active = 0; HeldSeconds = 0;
                }
            }
            if (!Falling && active == 0 && sample == 0 && allReleased)
            {
                float previous = idle; idle += dt;
                Balance = TowardsZero(Balance, 25 * (Math.Max(0, idle - .4f) - Math.Max(0, previous - .4f)));
            }
            else idle = 0;
        }
        private void Fall(int side) { FallSide = side; FallSeconds = 0; }
        private static float TowardsZero(float value, float amount) => Math.Sign(value) * Math.Max(0, Math.Abs(value) - amount);
    }
}
