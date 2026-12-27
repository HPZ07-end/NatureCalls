using System;
namespace NatureCalls.Player
{
    // Plain C# state; durations come from the local clock offline and the server clock online.
    public sealed class GaitState
    {
        public float Balance { get; private set; }
        public float FallSeconds { get; private set; } = -1;
        public int FallSide { get; private set; }
        public bool Falling => FallSeconds >= 0;
        public float Protection { get; private set; }
        public int Steps { get; private set; }
        public void Impact(float amount)
        {
            if (Falling || Protection > 0) return;
            Balance = Math.Clamp(Balance + amount, 0, 100);
            FallSide = 1;
            if (Balance >= 100) FallSeconds = 0;
        }
        private int previousSample, lastFoot;
        private float sinceStep, idle;
        private bool hasStep;
        public void Suspend() { lastFoot = previousSample = 0; sinceStep = idle = 0; hasStep = false; }
        // sample: +/-1 held, +/-2 landing, 0 both feet planted. Only accepted steps enter here.
        public void Tick(int sample, bool eligible, bool allReleased, float dt, bool clearance, float difficulty = 1, float multiplier = 1)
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
            sinceStep += dt;
            bool start = Math.Abs(sample) == 1 && sample != previousSample;
            previousSample = sample;
            if (start && sample != lastFoot && (!hasStep || sinceStep >= .27999f))
            {
                Steps++;
                lastFoot = sample; hasStep = true; sinceStep = 0;
            }
            if (!Falling && sample == 0 && allReleased)
            {
                float before = idle; idle += dt;
                if (idle >= .6f)
                {
                    hasStep = false; lastFoot = 0;
                    Balance = Math.Max(0, Balance - 30 * (Math.Max(0, idle - .6f) - Math.Max(0, before - .6f)));
                }
            }
            else idle = 0;
        }
    }
}
