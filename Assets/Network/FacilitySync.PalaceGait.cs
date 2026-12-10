using NatureCalls.Player;
using Unity.Netcode;
using UnityEngine;
namespace NatureCalls.Network
{
    public sealed partial class FacilitySync
    {
        private readonly NetworkVariable<float> gaitBalance = new();
        private readonly NetworkVariable<float> gaitFall = new(-1);
        private readonly NetworkVariable<int> gaitSide = new();
        private readonly NetworkVariable<bool> gaitWarning = new();
        private PalaceGait gait;
        private int gaitSample;
        private bool gaitEligible, gaitReleased;
        private float gaitHeartbeat = -99, nextGaitReport;
        private int sentGaitSample = 99;
        private bool sentGaitEligible, sentGaitReleased;
        public void ReportPalaceGait(int sample, bool eligible, bool released)
        {
            if (!IsSpawned || !IsOwner) return;
            if (sample == sentGaitSample && eligible == sentGaitEligible && released == sentGaitReleased && Time.time < nextGaitReport) return;
            sentGaitSample = sample; sentGaitEligible = eligible; sentGaitReleased = released; nextGaitReport = Time.time + .05f;
            PalaceGaitRpc(sample, eligible, released);
        }
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void PalaceGaitRpc(int sample, bool eligible, bool released)
        {
            if (Map.PalaceRound.Current == null || sample < -2 || sample > 2) return;
            gaitSample = sample; gaitEligible = eligible; gaitReleased = released; gaitHeartbeat = Time.time;
        }
        private void TickPalaceGait()
        {
            if (Map.PalaceRound.Current == null) return;
            gait ??= PalaceGait.Ensure(gameObject);
            if (IsServer)
            {
                gait.Tick(gaitSample, gaitEligible && Time.time - gaitHeartbeat < .25f && activeMode == 0, gaitReleased, Time.deltaTime);
                gaitBalance.Value = gait.Balance; gaitFall.Value = gait.FallSeconds; gaitSide.Value = gait.FallSide; gaitWarning.Value = gait.HoldWarning;
                if (gait.Falling) { cleaningIndex = -1; palaceWiping = false; waterTarget = null; }
            }
            else gait.Apply(gaitBalance.Value, gaitFall.Value, gaitSide.Value, gaitWarning.Value);
        }
    }
}
