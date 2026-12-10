using System;
using UnityEngine;

namespace NatureCalls.Plumbing
{
    /// <summary>
    /// 容器层：马桶水箱、洗手台盆、浴缸这类存水容器。
    /// 只记储水量、容量与进水口开关；堵塞属于它下游的 <see cref="LocalPipe"/>，容器不保存任何堵塞值。
    /// 容器存水不会自己流走：排水必须由设备显式调用 <see cref="PlumbingNetwork.Drain"/>。
    /// </summary>
    [Serializable]
    public sealed class Fixture
    {
        [SerializeField] private string id = string.Empty;
        [SerializeField] private string displayName = string.Empty;
        [SerializeField] private float capacity;
        [SerializeField] private float storedLitres;
        [SerializeField] private bool inletOpen = true;
        [SerializeField] private bool dirty;
        [SerializeField] private string pipeId = string.Empty;

        /// <summary>供 Unity 反序列化使用。</summary>
        public Fixture() { }

        public Fixture(string id, float capacity, string displayName = null)
        {
            this.id = (id ?? string.Empty).Trim();
            this.capacity = Math.Max(0f, capacity);
            this.displayName = string.IsNullOrEmpty(displayName) ? this.id : displayName;
        }

        public string Id => id;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? id : displayName;
        /// <summary>可容纳的水量，升。</summary>
        public float Capacity => Math.Max(0f, capacity);
        /// <summary>当前储水量，升。</summary>
        public float StoredLitres => Math.Max(0f, storedLitres);
        public float FreeCapacity => Math.Max(0f, Capacity - StoredLitres);
        public bool IsEmpty => StoredLitres <= 0f;
        public bool IsFull => FreeCapacity <= 0f;
        /// <summary>进水口开关；关闭时不再接受自来水。</summary>
        public bool InletOpen => inletOpen;
        /// <summary>容器里的水是否已被污染；只在排水时向下游传播，不参与堵塞。</summary>
        public bool IsDirty => dirty;
        /// <summary>本容器排水所经过的局部管 id。</summary>
        public string PipeId => pipeId;

        public void SetInletOpen(bool value) => inletOpen = value;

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

        internal void MarkDirty(bool value)
        {
            if (value) dirty = true;
        }

        internal void ClearDirty() => dirty = false;

        internal void SetPipe(string value) => pipeId = (value ?? string.Empty).Trim();

        public override string ToString() =>
            $"{DisplayName}（容器，{StoredLitres:0.###}/{Capacity:0.###} L，进水{(inletOpen ? "开" : "关")}，局部管 {pipeId}）";
    }
}
