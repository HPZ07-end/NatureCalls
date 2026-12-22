using UnityEngine;
namespace NatureCalls.Player
{
    public sealed class Gait : MonoBehaviour
    {
        public readonly GaitState State = new();
        public float Balance { get; private set; }
        public float FallSeconds { get; private set; } = -1;
        public int FallSide { get; private set; }
        public bool Falling => FallSeconds >= 0;
        public float FallAmount => !Falling ? 0 : FallSeconds < .35f ? Mathf.SmoothStep(0, 1, FallSeconds / .35f)
            : FallSeconds <= 1.05f ? 1 : 1 - Mathf.SmoothStep(0, 1, (FallSeconds - 1.05f) / .75f);
        public float Lean => Falling ? FallSide * FallAmount : (FallSide == 0 ? 1 : FallSide) * Mathf.InverseLerp(30, 100, Mathf.Abs(Balance));
        public string Prompt => Falling ? (FallSeconds >= 1.05f ? "正在起身 · 需要上方净空" : "失去平衡！")
            : Mathf.Abs(Balance) >= 60 ? "步态不稳 · 稳住脚步，或松键站稳" : "";
        public bool Eligible => Map.MapRules.Current.Gait && !NatureCalls.Map.Match.Frozen &&
            GetComponent<Posture>().State == PostureState.Standing && !GetComponent<Movement>().IsTraversing &&
            !GetComponent<Movement>().Immobile && !GetComponent<Movement>().Stunned && !GetComponent<Movement>().Airborne && GetComponent<PlayerNeeds>()?.Toileting != true;
        // Crouch and crawl still have footfalls even though they suspend balance checks.
        int lowSteps, lastSample;
        public int Steps => State.Steps + lowSteps;
        public void Tick(int sample, bool eligible, bool allReleased, float seconds)
        {
            if (Mathf.Abs(sample) == 1 && sample != lastSample && !Falling &&
                GetComponent<Posture>().State is PostureState.Squatting or PostureState.Crawling &&
                GetComponent<PlayerNeeds>()?.Toileting != true) lowSteps++;
            lastSample = sample;
            State.Tick(sample, eligible && Eligible, allReleased, seconds, GetComponent<Movement>().HasStandingClearance(), Map.MapRules.Current.GaitDifficulty,
                Map.MapRules.Current.Prison ? Map.Prison.Current.Imbalance(GetComponent<Movement>()) : 1);
            Apply(State.Balance, State.FallSeconds, State.FallSide);
        }
        public void Apply(float balance, float fall, int side)
        { Balance = balance; FallSeconds = fall; FallSide = side; }
        private AudioSource steps;
        private AudioClip footstep;
        private int previousSample;
        public void PlayStepSound(int sample)
        {
            if (Mathf.Abs(sample) == 2 && sample != previousSample && !NatureCalls.Core.RuntimeMode.Dedicated)
            {
                if (steps == null)
                {
                    steps = gameObject.AddComponent<AudioSource>(); steps.playOnAwake = false; steps.spatialBlend = .6f; steps.volume = .18f;
                    const int count = 2205; var data = new float[count]; uint noise = 17;
                    for (int i = 0; i < count; i++) { noise = unchecked(noise * 1664525 + 1013904223); data[i] = ((noise & 65535) / 32768f - 1) * Mathf.Exp(-i / 360f); }
                    footstep = AudioClip.Create("Palace foot contact", count, 1, 22050, false); footstep.SetData(data, 0);
                }
                steps.pitch = Mathf.Abs(Balance) >= 60 ? .7f : 1; steps.PlayOneShot(footstep);
            }
            previousSample = sample;
        }
        private void OnDestroy() { if (footstep != null) Destroy(footstep); }
        public static Gait Ensure(GameObject target) => target.GetComponent<Gait>() ?? target.AddComponent<Gait>();
    }
}
