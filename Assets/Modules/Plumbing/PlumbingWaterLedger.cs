using System;
using UnityEngine;

namespace NatureCalls.Plumbing
{
    /// <summary>
    /// 水量账本，保证「水不会凭空产生或消失」可被核对。
    /// 守恒式：管网存水总量 = 初始存水 + 进入系统的自来水 − 排出系统 − 落地溢出 − (设备取走 − 设备归还)。
    /// 任何一步记账对不上，<see cref="Unaccounted"/> 就会偏离 0，说明有代码绕过了管网接口。
    /// </summary>
    [Serializable]
    public sealed class PlumbingWaterLedger
    {
        [SerializeField] private double baseline;
        [SerializeField] private double supplied;
        [SerializeField] private double discharged;
        [SerializeField] private double spilled;
        [SerializeField] private double withdrawn;
        [SerializeField] private double returned;

        /// <summary>开始记账时的存水总量，升。</summary>
        public float Baseline => (float)baseline;
        public float SuppliedLitres => (float)supplied;
        public float DischargedLitres => (float)discharged;
        public float SpilledLitres => (float)spilled;
        public float WithdrawnLitres => (float)withdrawn;
        public float ReturnedLitres => (float)returned;

        /// <summary>仍在设备手里（水桶、碗内、水箱外）、尚未还给管网的水，升。</summary>
        public float ExternalHold => (float)Math.Max(0d, withdrawn - returned);

        /// <summary>未入账的水量，升；绝对值超过容差即守恒被破坏。</summary>
        public float Unaccounted(float storedTotal) =>
            (float)(Math.Max(0d, storedTotal) - (baseline + supplied - discharged - spilled - Math.Max(0d, withdrawn - returned)));

        public bool IsBalanced(float storedTotal, float epsilon = PlumbingConstants.LitreEpsilon) =>
            Math.Abs(Unaccounted(storedTotal)) <= Math.Abs(epsilon);

        /// <summary>把当前存水记为初始存水；场景初始化完成、开始接受供水前调用一次。</summary>
        public void MarkBaseline(float storedTotal) => baseline = Math.Max(0d, storedTotal);

        internal void RecordSupply(float litres) => supplied += Positive(litres);
        internal void RecordDischarge(float litres) => discharged += Positive(litres);
        internal void RecordSpill(float litres) => spilled += Positive(litres);
        internal void RecordWithdraw(float litres) => withdrawn += Positive(litres);
        internal void RecordReturn(float litres) => returned += Positive(litres);

        private static double Positive(float litres) => litres > 0f && float.IsFinite(litres) ? litres : 0d;

        /// <summary>一行诊断，用于日志和测试失败信息。</summary>
        public string Summary(float storedTotal) =>
            $"存水 {storedTotal:0.###} L = 初始 {Baseline:0.###} + 供水 {SuppliedLitres:0.###} " +
            $"− 排出 {DischargedLitres:0.###} − 溢出 {SpilledLitres:0.###} − 设备持有 {ExternalHold:0.###}；" +
            $"未入账 {Unaccounted(storedTotal):0.######} L";
    }
}
