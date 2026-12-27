using System;
using System.Collections.Generic;
using UnityEngine;

namespace NatureCalls.Plumbing
{
    /// <summary>
    /// legacy: 已从运行时移除。清水由 PlumbingSystem 供应，堵塞由 Toilet 管理，旧网络在共享源码清理阶段删除。
    /// 结构：容器 <see cref="Fixture"/> → 设备局部管 <see cref="LocalPipe"/> → 房间支管 → 公共主管（后两者都是 <see cref="PipeSegment"/>）。
    /// 三层各记各的状态：容器只记储水量与进水口，局部管与管段各自记堵塞值，互不覆盖。
    /// 本类不是 MonoBehaviour，也不是 ScriptableObject：暂不挂到场景，由后续编排组件持有并序列化。
    /// </summary>
    [Serializable]
    public sealed partial class PlumbingNetwork
    {
        /// <summary>定步长，保证不同帧率下推进结果一致。</summary>
        private const float TickSlice = .05f;
        /// <summary>沿上级链回溯的最大层数，用于防御错误数据造成的死循环。</summary>
        private const int MaxDepth = 64;

        [SerializeField] private List<PipeSegment> segments = new List<PipeSegment>();
        [SerializeField] private List<LocalPipe> localPipes = new List<LocalPipe>();
        [SerializeField] private List<Fixture> fixtures = new List<Fixture>();
        [SerializeField] private PlumbingWaterLedger ledger = new PlumbingWaterLedger();

        [NonSerialized] private Dictionary<string, PipeSegment> segmentIndex;
        [NonSerialized] private Dictionary<string, LocalPipe> localPipeIndex;
        [NonSerialized] private Dictionary<string, Fixture> fixtureIndex;
        [NonSerialized] private PipeSegment main;
        [NonSerialized] private List<PipeSegment> segmentOrder;
        [NonSerialized] private readonly Dictionary<string, float> branchDemand =
            new Dictionary<string, float>(8, StringComparer.Ordinal);
        [NonSerialized] private readonly List<SupplySlot> slots = new List<SupplySlot>(16);
        [NonSerialized] private readonly List<PlumbingSupply> supplies = new List<PlumbingSupply>(16);
        [NonSerialized] private readonly List<PlumbingSpill> spills = new List<PlumbingSpill>(16);
        [NonSerialized] private readonly List<PlumbingDemand> singleDemand = new List<PlumbingDemand>(1);

        private struct SupplySlot
        {
            public Fixture Fixture;
            public PipeSegment Branch;
            public float Rate;
        }

        // ———————————————————————— 只读视图 ————————————————————————

        public IReadOnlyList<Fixture> Fixtures
        {
            get
            {
                EnsureIndex();
                return fixtures;
            }
        }

        public IReadOnlyList<LocalPipe> LocalPipes
        {
            get
            {
                EnsureIndex();
                return localPipes;
            }
        }

        public IReadOnlyList<PipeSegment> Segments
        {
            get
            {
                EnsureIndex();
                return segments;
            }
        }

        public PipeSegment Main
        {
            get
            {
                EnsureIndex();
                return main;
            }
        }

        public PlumbingWaterLedger Ledger
        {
            get
            {
                if (ledger == null) ledger = new PlumbingWaterLedger();
                return ledger;
            }
        }

        /// <summary>容器与管段里全部存水合计，升；局部管不存水。</summary>
        public float StoredLitres
        {
            get
            {
                EnsureIndex();
                float total = 0f;
                for (int i = 0; i < fixtures.Count; i++)
                    if (fixtures[i] != null) total += fixtures[i].StoredLitres;
                for (int i = 0; i < segments.Count; i++)
                    if (segments[i] != null) total += segments[i].StoredLitres;
                return total;
            }
        }

        /// <summary>账本与存水是否守恒；false 说明有代码绕过了本类的水量接口。</summary>
        public bool IsBalanced => Ledger.IsBalanced(StoredLitres);

        // ———————————————————————— 索引与查询 ————————————————————————

        /// <summary>按序列化数据重建查找表；数据被外部改动后调用。</summary>
        public void Rebuild()
        {
            if (segments == null) segments = new List<PipeSegment>();
            if (localPipes == null) localPipes = new List<LocalPipe>();
            if (fixtures == null) fixtures = new List<Fixture>();
            segmentIndex = new Dictionary<string, PipeSegment>(segments.Count, StringComparer.Ordinal);
            localPipeIndex = new Dictionary<string, LocalPipe>(localPipes.Count, StringComparer.Ordinal);
            fixtureIndex = new Dictionary<string, Fixture>(fixtures.Count, StringComparer.Ordinal);
            main = null;
            for (int i = 0; i < segments.Count; i++)
            {
                PipeSegment segment = segments[i];
                if (segment == null) continue;
                if (!string.IsNullOrEmpty(segment.Id)) segmentIndex[segment.Id] = segment;
                if (segment.Kind == PipeSegmentKind.Main && main == null) main = segment;
            }
            for (int i = 0; i < localPipes.Count; i++)
                if (localPipes[i] != null && !string.IsNullOrEmpty(localPipes[i].Id)) localPipeIndex[localPipes[i].Id] = localPipes[i];
            for (int i = 0; i < fixtures.Count; i++)
                if (fixtures[i] != null && !string.IsNullOrEmpty(fixtures[i].Id)) fixtureIndex[fixtures[i].Id] = fixtures[i];
            segmentOrder = null;
        }

        public bool TryGetFixture(string id, out Fixture fixture)
        {
            EnsureIndex();
            if (string.IsNullOrEmpty(id))
            {
                fixture = null;
                return false;
            }
            return fixtureIndex.TryGetValue(id, out fixture);
        }

        public bool TryGetLocalPipe(string id, out LocalPipe pipe)
        {
            EnsureIndex();
            if (string.IsNullOrEmpty(id))
            {
                pipe = null;
                return false;
            }
            return localPipeIndex.TryGetValue(id, out pipe);
        }

        public bool TryGetSegment(string id, out PipeSegment segment)
        {
            EnsureIndex();
            if (string.IsNullOrEmpty(id))
            {
                segment = null;
                return false;
            }
            return segmentIndex.TryGetValue(id, out segment);
        }

        /// <summary>容器排水经过的局部管；没有接线时返回 null。</summary>
        public LocalPipe LocalPipeOf(Fixture fixture)
        {
            if (fixture == null) return null;
            return TryGetLocalPipe(fixture.PipeId, out LocalPipe pipe) ? pipe : null;
        }

        public LocalPipe LocalPipeOf(string fixtureId)
        {
            return TryGetFixture(fixtureId, out Fixture fixture) ? LocalPipeOf(fixture) : null;
        }

        public Fixture FixtureOf(LocalPipe pipe)
        {
            if (pipe == null) return null;
            return TryGetFixture(pipe.FixtureId, out Fixture fixture) ? fixture : null;
        }

        /// <summary>局部管汇入的房间支管。</summary>
        public PipeSegment SegmentOf(LocalPipe pipe)
        {
            if (pipe == null) return null;
            return TryGetSegment(pipe.SegmentId, out PipeSegment segment) ? segment : null;
        }

        /// <summary>容器排水最终汇入的支管。</summary>
        public PipeSegment SegmentOf(Fixture fixture) => SegmentOf(LocalPipeOf(fixture));

        public PipeSegment ParentOf(PipeSegment segment)
        {
            if (segment == null) return null;
            return TryGetSegment(segment.ParentId, out PipeSegment parent) ? parent : null;
        }

        /// <summary>到公共主管的层数：主管 0、支管 1。</summary>
        public int DepthOf(PipeSegment segment)
        {
            int depth = 0;
            PipeSegment current = segment;
            while (current != null && !string.IsNullOrEmpty(current.ParentId) && depth <= MaxDepth)
            {
                current = ParentOf(current);
                depth++;
            }
            return depth;
        }

        public bool IsMember(Fixture fixture) =>
            fixture != null && TryGetFixture(fixture.Id, out Fixture found) && ReferenceEquals(found, fixture);

        public bool IsMember(LocalPipe pipe) =>
            pipe != null && TryGetLocalPipe(pipe.Id, out LocalPipe found) && ReferenceEquals(found, pipe);

        public bool IsMember(PipeSegment segment) =>
            segment != null && TryGetSegment(segment.Id, out PipeSegment found) && ReferenceEquals(found, segment);

        // ———————————————————————— 组装 ————————————————————————

        /// <summary>加入主管或支管；支管必须指明所属主管。</summary>
        public bool AddSegment(PipeSegment segment, string parentId, out string error)
        {
            EnsureIndex();
            if (segment == null)
            {
                error = "管段不能为空。";
                return false;
            }
            if (!CheckNewId(segment.Id, out error)) return false;
            parentId = (parentId ?? string.Empty).Trim();
            if (segment.Kind == PipeSegmentKind.Main)
            {
                if (main != null && !ReferenceEquals(main, segment))
                {
                    error = "已经有公共主管 " + main.Id + "，不能再加入第二个。";
                    return false;
                }
                if (!string.IsNullOrEmpty(parentId))
                {
                    error = "公共主管不能有上级。";
                    return false;
                }
            }
            else
            {
                if (!TryGetSegment(parentId, out PipeSegment parent))
                {
                    error = "房间支管的上级不存在：" + parentId;
                    return false;
                }
                if (parent.Kind != PipeSegmentKind.Main)
                {
                    error = "房间支管只能连到公共主管。";
                    return false;
                }
            }

            segment.SetParent(parentId);
            segments.Add(segment);
            segmentIndex[segment.Id] = segment;
            if (segment.Kind == PipeSegmentKind.Main) main = segment;
            segmentOrder = null;
            error = string.Empty;
            return true;
        }

        /// <summary>给一个容器加入专属局部管，并接到指定房间支管。</summary>
        public bool AddLocalPipe(LocalPipe pipe, string segmentId, out string error)
        {
            EnsureIndex();
            if (pipe == null)
            {
                error = "局部管不能为空。";
                return false;
            }
            if (!CheckNewId(pipe.Id, out error)) return false;
            if (!TryGetSegment((segmentId ?? string.Empty).Trim(), out PipeSegment branch))
            {
                error = "局部管要接的房间支管不存在：" + segmentId;
                return false;
            }
            if (branch.Kind != PipeSegmentKind.Branch)
            {
                error = "局部管只能接到房间支管，不能直接接公共主管。";
                return false;
            }
            pipe.SetSegment(branch.Id);
            localPipes.Add(pipe);
            localPipeIndex[pipe.Id] = pipe;
            error = string.Empty;
            return true;
        }

        /// <summary>加入容器并接到它的局部管；一个局部管只对应一个容器。</summary>
        public bool AddFixture(Fixture fixture, string localPipeId, out string error)
        {
            EnsureIndex();
            if (fixture == null)
            {
                error = "容器不能为空。";
                return false;
            }
            if (!CheckNewId(fixture.Id, out error)) return false;
            if (!TryGetLocalPipe((localPipeId ?? string.Empty).Trim(), out LocalPipe pipe))
            {
                error = "容器要接的局部管不存在：" + localPipeId;
                return false;
            }
            if (!string.IsNullOrEmpty(pipe.FixtureId))
            {
                error = "局部管 " + pipe.Id + " 已经接了容器 " + pipe.FixtureId + "。";
                return false;
            }
            fixture.SetPipe(pipe.Id);
            pipe.SetFixture(fixture.Id);
            fixtures.Add(fixture);
            fixtureIndex[fixture.Id] = fixture;
            error = string.Empty;
            return true;
        }

        /// <summary>结构自检；返回全部问题，空列表表示三层接线完整且合法。</summary>
        public IReadOnlyList<string> Validate()
        {
            EnsureIndex();
            List<string> problems = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            int mains = 0;
            for (int i = 0; i < segments.Count; i++)
            {
                PipeSegment segment = segments[i];
                if (segment == null)
                {
                    problems.Add("存在空管段。");
                    continue;
                }
                if (string.IsNullOrEmpty(segment.Id))
                {
                    problems.Add("存在没有 id 的管段。");
                    continue;
                }
                if (!seen.Add(segment.Id)) problems.Add("id 重复：" + segment.Id);
                if (segment.Kind == PipeSegmentKind.Main)
                {
                    mains++;
                    if (!string.IsNullOrEmpty(segment.ParentId)) problems.Add("公共主管 " + segment.Id + " 不应有上级。");
                }
                else if (string.IsNullOrEmpty(segment.ParentId))
                {
                    problems.Add("房间支管 " + segment.Id + " 没有上级。");
                }
                else if (!TryGetSegment(segment.ParentId, out PipeSegment parent) || parent.Kind != PipeSegmentKind.Main)
                {
                    problems.Add("房间支管 " + segment.Id + " 的上级不是公共主管。");
                }
                if (!float.IsFinite(segment.DrainRate)) problems.Add("管段 " + segment.Id + " 的排水速度不是有限值。");
                if (segment.StoredLitres > segment.Capacity + PlumbingConstants.LitreEpsilon)
                    problems.Add("管段 " + segment.Id + " 的存水超过容量。");
            }
            if (mains == 0) problems.Add("缺少公共主管。");
            if (mains > 1) problems.Add("公共主管不唯一。");

            for (int i = 0; i < localPipes.Count; i++)
            {
                LocalPipe pipe = localPipes[i];
                if (pipe == null)
                {
                    problems.Add("存在空局部管。");
                    continue;
                }
                if (string.IsNullOrEmpty(pipe.Id))
                {
                    problems.Add("存在没有 id 的局部管。");
                    continue;
                }
                if (!seen.Add(pipe.Id)) problems.Add("id 重复：" + pipe.Id);
                if (!TryGetSegment(pipe.SegmentId, out PipeSegment branch) || branch.Kind != PipeSegmentKind.Branch)
                    problems.Add("局部管 " + pipe.Id + " 没有接入房间支管。");
                if (string.IsNullOrEmpty(pipe.FixtureId)) problems.Add("局部管 " + pipe.Id + " 没有对应容器。");
                else if (!TryGetFixture(pipe.FixtureId, out Fixture owner)) problems.Add("局部管 " + pipe.Id + " 的容器 " + pipe.FixtureId + " 不存在。");
                else if (owner.PipeId != pipe.Id) problems.Add("局部管 " + pipe.Id + " 与容器 " + owner.Id + " 的引用不一致。");
            }

            for (int i = 0; i < fixtures.Count; i++)
            {
                Fixture fixture = fixtures[i];
                if (fixture == null)
                {
                    problems.Add("存在空容器。");
                    continue;
                }
                if (string.IsNullOrEmpty(fixture.Id))
                {
                    problems.Add("存在没有 id 的容器。");
                    continue;
                }
                if (!seen.Add(fixture.Id)) problems.Add("id 重复：" + fixture.Id);
                if (!TryGetLocalPipe(fixture.PipeId, out LocalPipe pipe)) problems.Add("容器 " + fixture.Id + " 没有局部管。");
                else if (pipe.FixtureId != fixture.Id) problems.Add("容器 " + fixture.Id + " 与局部管 " + pipe.Id + " 的引用不一致。");
                if (fixture.StoredLitres > fixture.Capacity + PlumbingConstants.LitreEpsilon)
                    problems.Add("容器 " + fixture.Id + " 的存水超过容量。");
            }
            return problems;
        }

        /// <summary>把当前存水记为初始存水；接线完成、开始供水前调用一次。</summary>
        public void MarkBaseline() => Ledger.MarkBaseline(StoredLitres);

        public string DescribeConservation() => Ledger.Summary(StoredLitres);

        // ———————————————————————— 内部索引 ————————————————————————

        private void EnsureIndex()
        {
            if (segmentIndex == null || localPipeIndex == null || fixtureIndex == null) Rebuild();
        }

        private bool CheckNewId(string id, out string error)
        {
            if (string.IsNullOrEmpty(id))
            {
                error = "id 不能为空。";
                return false;
            }
            if (ContainsId(id))
            {
                error = "id 重复：" + id;
                return false;
            }
            error = string.Empty;
            return true;
        }

        private bool ContainsId(string id) =>
            segmentIndex.ContainsKey(id) || localPipeIndex.ContainsKey(id) || fixtureIndex.ContainsKey(id);

        private void BuildSegmentOrder()
        {
            segmentOrder = new List<PipeSegment>(segments.Count);
            for (int i = 0; i < segments.Count; i++)
                if (segments[i] != null) segmentOrder.Add(segments[i]);
            // 深度升序：先排主管，再排支管，上游才不会把水推进已经满了的管段。
            segmentOrder.Sort((a, b) => DepthOf(a).CompareTo(DepthOf(b)));
        }
    }
}
