using System;
using System.Collections.Generic;
using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Core;
using NatureCalls.Player;
using Unity.Netcode;
using UnityEngine;

namespace NatureCalls.Network
{
    public sealed class GaitSync : PlayerSync
    {
        private void Update() { if (IsSpawned) TickGait(); }

        private readonly NetworkVariable<float> gaitBalance = new();
        private readonly NetworkVariable<float> gaitFall = new(-1);
        private readonly NetworkVariable<int> gaitSide = new();
        private Gait gait;
        private int gaitSample;
        private bool gaitEligible, gaitReleased;
        private float gaitHeartbeat = -99, nextGaitReport;
        private int sentGaitSample = 99;
        private bool sentGaitEligible, sentGaitReleased;
        public void ReportGait(int sample, bool eligible, bool released)
        {
            if (!IsSpawned || !IsOwner) return;
            if (sample == sentGaitSample && eligible == sentGaitEligible && released == sentGaitReleased && Time.time < nextGaitReport) return;
            sentGaitSample = sample; sentGaitEligible = eligible; sentGaitReleased = released; nextGaitReport = Time.time + .05f;
            GaitRpc(sample, eligible, released);
        }
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void GaitRpc(int sample, bool eligible, bool released)
        {
            if (!Map.MapRules.Current.Gait || sample < -2 || sample > 2) return;
            gaitSample = sample; gaitEligible = eligible; gaitReleased = released; gaitHeartbeat = Time.time;
        }
        private void TickGait()
        {
            if (!Map.MapRules.Current.Gait) return;
            gait ??= Gait.Ensure(gameObject);
            if (IsServer)
            {
                gait.Tick(gaitSample, gaitEligible && Time.time - gaitHeartbeat < .25f && !GetComponent<ToiletingSync>().Active, gaitReleased, Time.deltaTime);
                gaitBalance.Value = gait.Balance; gaitFall.Value = gait.FallSeconds; gaitSide.Value = gait.FallSide;
                if (gait.Falling) { GetComponent<CleaningSync>().Cancel(); GetComponent<ToiletingSync>().CancelWipe(); GetComponent<WaterSync>().Cancel(); }
            }
            else gait.Apply(gaitBalance.Value, gaitFall.Value, gaitSide.Value);
        }
    }
}
