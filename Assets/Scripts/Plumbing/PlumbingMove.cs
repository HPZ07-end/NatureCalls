using System;

namespace NatureCalls.Plumbing
{
    /// <summary>一次取水 / 排水 / 溢出的结果：请求量、实际完成量、溢出量。</summary>
    public readonly struct PlumbingMove
    {
        public PlumbingMove(float requested, float granted, float overflow)
        {
            Requested = Math.Max(0f, requested);
            Granted = Math.Max(0f, granted);
            Overflow = Math.Max(0f, overflow);
        }

        public float Requested { get; }
        /// <summary>真正进入或离开节点的水量，升。</summary>
        public float Granted { get; }
        /// <summary>因为节点已满而直接落到地面的水量，升；它同样记进账本。</summary>
        public float Overflow { get; }
        /// <summary>既没有完成也没有溢出、被存量或容量拒绝的部分，升。</summary>
        public float Rejected => Math.Max(0f, Requested - Granted - Overflow);

        public override string ToString() =>
            $"请求 {Requested:0.###} L，完成 {Granted:0.###} L，溢出 {Overflow:0.###} L，拒绝 {Rejected:0.###} L";
    }

    /// <summary>一个设备节点在本步内希望得到的水量，由设备的运行逻辑给出。</summary>
    public readonly struct PlumbingDemand
    {
        public PlumbingDemand(string fixtureId, float litresPerSecond)
        {
            FixtureId = fixtureId;
            LitresPerSecond = Math.Max(0f, litresPerSecond);
        }

        /// <summary>设备节点的 id。</summary>
        public string FixtureId { get; }
        /// <summary>期望流量，升每秒；实际分配会再乘上供水配额与节点效率。</summary>
        public float LitresPerSecond { get; }
    }

    /// <summary>一次供排水推进的汇总，供调用方做诊断与守恒核对。</summary>
    public readonly struct PlumbingTick
    {
        private static readonly PlumbingSupply[] None = new PlumbingSupply[0];

        public PlumbingTick(float seconds, float supplied, float drained, float spilled, PlumbingSupply[] supplies = null)
            : this(seconds, supplied, drained, spilled, supplies, null) { }

        public PlumbingTick(float seconds, float supplied, float drained, float spilled, PlumbingSupply[] supplies, PlumbingSpill[] spills)
        {
            Seconds = Math.Max(0f, seconds);
            SuppliedLitres = Math.Max(0f, supplied);
            DrainedLitres = Math.Max(0f, drained);
            SpilledLitres = Math.Max(0f, spilled);
            Supplies = supplies ?? None;
            Spills = spills ?? NoSpills;
        }

        private static readonly PlumbingSpill[] NoSpills = new PlumbingSpill[0];

        public float Seconds { get; }
        /// <summary>本步从自来水进入设备节点的水量，升。</summary>
        public float SuppliedLitres { get; }
        /// <summary>本步从公共主管排出的水量，升。</summary>
        public float DrainedLitres { get; }
        /// <summary>本步落地溢出的水量，升。</summary>
        public float SpilledLitres { get; }
        /// <summary>本步每个容器实际收到的水量，供设备同步自己的水箱刻度。</summary>
        public PlumbingSupply[] Supplies { get; }
        /// <summary>本步发生溢出的节点，供表现层在对应溢出口留下污物。</summary>
        public PlumbingSpill[] Spills { get; }

        public override string ToString() =>
            $"{Seconds:0.###} s：供水 {SuppliedLitres:0.###} L，排出 {DrainedLitres:0.###} L，溢出 {SpilledLitres:0.###} L";
    }

    /// <summary>本步某个容器实际收到的补水量。</summary>
    public readonly struct PlumbingSupply
    {
        public PlumbingSupply(string fixtureId, float litres)
        {
            FixtureId = fixtureId;
            Litres = Math.Max(0f, litres);
        }

        public string FixtureId { get; }
        public float Litres { get; }
    }

    /// <summary>本步某个节点溢出的水量，供表现层在对应溢出口留下污物。</summary>
    public readonly struct PlumbingSpill
    {
        public PlumbingSpill(string nodeId, float litres, bool dirty)
        {
            NodeId = nodeId;
            Litres = Math.Max(0f, litres);
            Dirty = dirty;
        }

        public string NodeId { get; }
        public float Litres { get; }
        public bool Dirty { get; }
    }
}
