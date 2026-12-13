using System;
namespace NatureCalls.Player
{
    // Plain C# state; durations come from the local clock offline and the server clock online.
    public sealed class PalaceGaitState
    {
        public float Balance { get; private set; }
        public float FallSeconds { get; private set; } = -1;
        public int FallSide { get; private set; }
        public bool Falling => FallSeconds >= 0;
        public float Protection { get; private set; }
        private int previousSample, lastFoot;
        private float sinceStep, previousInterval, idle;
        private bool hasStep, hasInterval;
        public void Suspend() { lastFoot = previousSample = 0; sinceStep = previousInterval = idle = 0; hasStep = hasInterval = false; }
        // sample: +/-1 held, +/-2 landing, 0 both feet planted. Only accepted steps enter here.
        public void Tick(int sample, bool eligible, bool allReleased, float dt, bool clearance, float difficulty = 1)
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
                if (hasStep && hasInterval && Protection <= 0)
                {
                    float difference = Math.Abs(sinceStep - previousInterval);
                    float ratio = difference / ((sinceStep + previousInterval) * .5f);
                    if (difference <= .10001f || ratio <= .25001f) Balance = Math.Max(0, Balance - 10);
                    else
                    {
                        Balance = Math.Min(100, Balance + Math.Min(30, (ratio - .25f) * 40 * difficulty));
                        FallSide = sinceStep > previousInterval ? lastFoot : sample;
                        if (Balance >= 99.999f) FallSeconds = 0;
                    }
                }
                if (hasStep) { previousInterval = sinceStep; hasInterval = true; }
                lastFoot = sample; hasStep = true; sinceStep = 0;
            }
            if (!Falling && sample == 0 && allReleased)
            {
                float before = idle; idle += dt;
                if (idle >= .6f)
                {
                    hasStep = hasInterval = false; lastFoot = 0;
                    Balance = Math.Max(0, Balance - 30 * (Math.Max(0, idle - .6f) - Math.Max(0, before - .6f)));
                }
            }
            else idle = 0;
        }
    }
}
