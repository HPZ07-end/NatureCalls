using System;
using UnityEngine;

namespace NatureCalls.Plumbing
{
    /// <summary>
    /// 支管 / 主管层：房间支管与公共主管各自独立的一段管子。
    /// 每段只记自己的存水、容量、排水能力、堵塞值与供水能力，不和别的管段或容器共用状态。
    /// </summary>
    [Serializable]
    public sealed class PipeSegment
    {
        [SerializeField] private string id = string.Empty;
        [SerializeField] private string displayName = string.Empty;
        [SerializeField] private PipeSegmentKind kind;
        [SerializeField] private string parentId = string.Empty;
        [SerializeField] private float capacity;
        [SerializeField] private float storedLitres;
        [SerializeField] private float drainRate;
        [SerializeField] private float load;
        [SerializeField] private bool drainOpen = true;
        [SerializeField, Range(0f, 1f)] private float supplyScale = 1f;
        [SerializeField] private bool dirty;

        /// <summary>供 Unity 反序列化使用。</summary>
        public PipeSegment() { }

        public PipeSegment(string id, PipeSegmentKind kind, float capacity, float drainRate, string displayName = null)
        {
            this.id = (id ?? string.Empty).Trim();
            this.kind = kind;
            this.capacity = Math.Max(0f, capacity);
            this.drainRate = Math.Max(0f, drainRate);
            this.displayName = string.IsNullOrEmpty(displayName) ? this.id : displayName;
        }

        public string Id => id;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? id : displayName;
        public PipeSegmentKind Kind => kind;
        /// <summary>上游管段 id；公共主管为空。</summary>
        public string ParentId => parentId;
        /// <summary>本段可暂存的水量，升。</summary>
        public float Capacity => Math.Max(0f, capacity);
        public float StoredLitres => Math.Max(0f, storedLitres);
        public float FreeCapacity => Math.Max(0f, Capacity - StoredLitres);
        public bool IsEmpty => StoredLitres <= 0f;
        /// <summary>健康状态下每秒可下泄的水量，升。</summary>
        public float DrainRate => Math.Max(0f, drainRate);
        /// <summary>本段自己的堵塞值 0–100；支管与主管的堵塞互不覆盖。</summary>
        public float Load => Math.Max(0f, load);
        public float Conductance => PlumbingConstants.Conductance(Load);
        public float EffectiveDrainRate => DrainRate * Conductance;
        public bool IsBlocked => Load >= PlumbingConstants.LoadBlocked;
        /// <summary>本段当前的清水供水能力比例；调节器故障时降到 0.4，关支路阀时为 0。</summary>
        public float SupplyScale => Mathf.Clamp01(supplyScale);
        public bool DrainOpen => drainOpen;
        public bool IsDirty => dirty;

        public void SetDrainOpen(bool value) => drainOpen = value;
        public void SetSupplyScale(float value) => supplyScale = Mathf.Clamp01(value);

        internal void SetParent(string value) => parentId = (value ?? string.Empty).Trim();

        internal float Accept(float litres, bool markDirty)
        {
            if (!(litres > 0f) || !float.IsFinite(litres)) return 0f;
            float accepted = Math.Min(litres, FreeCapacity);
            if (accepted <= 0f) return 0f;
            storedLitres += accepted;
            if (markDirty) dirty = true;
            return accepted;
        }

        internal float Release(float litres)
        {
            if (!(litres > 0f) || !float.IsFinite(litres)) return 0f;
            float released = Math.Min(litres, StoredLitres);
            if (released <= 0f) return 0f;
            storedLitres -= released;
            if (storedLitres < PlumbingConstants.LitreEpsilon) storedLitres = 0f;
            return released;
        }

        internal void Restore(float litres)
        {
            if (!(litres > 0f) || !float.IsFinite(litres)) return;
            storedLitres = Math.Min(Capacity, storedLitres + litres);
        }

        // Legacy maps count beyond the blocking threshold and clear the whole segment at once.
        internal bool LegacyLoad { get; set; }

        internal void AddLoad(float amount)
        {
            if (!float.IsFinite(amount) || amount == 0f) return;
            load = LegacyLoad ? Math.Max(0f, load + amount) : PlumbingConstants.ClampLoad(load + amount);
        }

        internal void ClearLoad() => load = 0f;

        public override string ToString() =>
            $"{DisplayName}（{kind}，{StoredLitres:0.###}/{Capacity:0.###} L，排水 {DrainRate:0.##} L/s，堵塞 {Load:0.#}）";
    }
}
