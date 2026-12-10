using UnityEngine;
namespace NatureCalls.Player
{
    public sealed class PalaceGait : MonoBehaviour
    {
        public readonly PalaceGaitState State = new();
        public float Balance { get; private set; }
        public float FallSeconds { get; private set; } = -1;
        public int FallSide { get; private set; }
        public bool HoldWarning { get; private set; }
        public bool Falling => FallSeconds >= 0;
        public float FallAmount => !Falling ? 0 : FallSeconds < .35f ? Mathf.SmoothStep(0, 1, FallSeconds / .35f)
            : FallSeconds <= 1.05f ? 1 : 1 - Mathf.SmoothStep(0, 1, (FallSeconds - 1.05f) / .75f);
        public float Lean => Falling ? FallSide * FallAmount : Mathf.Sign(Balance) * Mathf.InverseLerp(30, 100, Mathf.Abs(Balance));
        public string Prompt => Falling ? (FallSeconds >= 1.05f ? "正在起身 · 需要上方净空" : "失去平衡！")
            : HoldWarning ? "单脚支撑过久 · 松键落脚" : Mathf.Abs(Balance) >= 60 ? "步态不稳 · 调整左右步幅，或松键站稳" : "";
        public bool Eligible => Map.PalaceRound.Current != null && !Map.PalaceRound.Current.Ended &&
            GetComponent<Posture>().State == PostureState.Standing && !GetComponent<Movement>().IsTraversing &&
            !GetComponent<Movement>().Immobile && !GetComponent<Movement>().Airborne && GetComponent<PlayerNeeds>()?.Toileting != true;
        public void Tick(int sample, bool eligible, bool allReleased, float seconds)
        {
            State.Tick(sample, eligible && Eligible, allReleased, seconds, GetComponent<Movement>().HasStandingClearance());
            Apply(State.Balance, State.FallSeconds, State.FallSide, State.HoldWarning);
        }
        public void Apply(float balance, float fall, int side, bool warning)
        { Balance = balance; FallSeconds = fall; FallSide = side; HoldWarning = warning; }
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
        public static PalaceGait Ensure(GameObject target) => target.GetComponent<PalaceGait>() ?? target.AddComponent<PalaceGait>();
    }
}
