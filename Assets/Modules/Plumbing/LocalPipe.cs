using System;
using UnityEngine;

namespace NatureCalls.Plumbing
{
    /// <summary>
    /// 设备局部管段层：每个 <see cref="Fixture"/> 专属的一段管子，挂在该设备的容器与房间支管之间。
    /// 只记自己的堵塞值（0–100）、排水能力与排水口开合，不保存任何容器水量；
    /// 它堵住时容器里的水排不动并留在容器里，不会清空容器。
    /// </summary>
    [Serializable]
    public sealed class LocalPipe
    {
        [SerializeField] private string id = string.Empty;
        [SerializeField] private string displayName = string.Empty;
        [SerializeField] private string fixtureId = string.Empty;
        [SerializeField] private string segmentId = string.Empty;
        [SerializeField] private float drainRate;
        [SerializeField] private float load;
        [SerializeField] private bool drainOpen = true;

        /// <summary>供 Unity 反序列化使用。</summary>
        public LocalPipe() { }

        public LocalPipe(string id, float drainRate, string displayName = null)
        {
            this.id = (id ?? string.Empty).Trim();
            this.drainRate = Math.Max(0f, drainRate);
            this.displayName = string.IsNullOrEmpty(displayName) ? this.id : displayName;
        }

        public string Id => id;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? id : displayName;
        /// <summary>本段所属的容器 id。</summary>
        public string FixtureId => fixtureId;
        /// <summary>本段汇入的房间支管 id。</summary>
        public string SegmentId => segmentId;
        /// <summary>健康状态下每秒可通过的水量，升。</summary>
        public float DrainRate => Math.Max(0f, drainRate);
        /// <summary>本段自己的堵塞值 0–100，与其他管段和容器互不影响。</summary>
        public float Load => Math.Max(0f, load);
        /// <summary>按堵塞值折算的通量比例：正常 1、缓慢 0.4、全堵 0。</summary>
        public float Conductance => PlumbingConstants.Conductance(Load);
        /// <summary>当前每秒可通过的水量，升。</summary>
        public float Throughput => DrainRate * Conductance;
        /// <summary>排水口是否打开；关掉后本段不接收容器的水。</summary>
        public bool DrainOpen => drainOpen;
        public bool IsBlocked => Load >= PlumbingConstants.LoadBlocked;

        public void SetDrainOpen(bool value) => drainOpen = value;

        internal void SetFixture(string value) => fixtureId = (value ?? string.Empty).Trim();
        internal void SetSegment(string value) => segmentId = (value ?? string.Empty).Trim();

        internal void AddLoad(float amount)
        {
            if (!float.IsFinite(amount) || amount == 0f) return;
            load = PlumbingConstants.ClampLoad(load + amount);
        }

        internal void ClearLoad() => load = 0f;

        public override string ToString() =>
            $"{DisplayName}（局部管，排水 {DrainRate:0.##} L/s，堵塞 {Load:0.#}，通量 {Conductance:0.##}，支管 {segmentId}）";
    }
}
