using System;
using System.Collections.Generic;
using UnityEngine;

namespace NatureCalls.Plumbing
{
    /// <summary>
    /// 管网的水量部分：供水、容器排水、管段下泄、溢出与账本入口。
    /// 与 PlumbingNetwork.cs 的装配部分同属一个类，拆开只为可读性。
    /// 水只有两个出入口：自来水进入容器、公共主管排空；其余全部在容器与管段之间转移。
    /// </summary>
    public sealed partial class PlumbingNetwork
    {
        // ———————————————————————— 推进 ————————————————————————

        /// <summary>
        /// 推进供水、管段下泄与溢流。<paramref name="demands"/> 是各容器本步的取水意向（升每秒）。
        /// 容器不会自己流走：容器排水必须显式调用 <see cref="Drain"/>。
        /// </summary>
        public PlumbingTick Distribute(IReadOnlyList<PlumbingDemand> demands, float seconds)
        {
            EnsureIndex();
            if (!(seconds > 0f) || !float.IsFinite(seconds))
                return new PlumbingTick(0f, 0f, 0f, 0f);
            demands ??= Array.Empty<PlumbingDemand>();

            float supplied = 0f, drained = 0f, spilled = 0f;
            supplies.Clear();
            spills.Clear();
            float left = seconds;
            while (left > 0f)
            {
                float step = Mathf.Min(TickSlice, left);
                supplied += SupplySlice(demands, step);
                drained += DrainSegments(step);
                spilled += OverflowSlice();
                left -= step;
            }
            return new PlumbingTick(seconds, supplied, drained, spilled, supplies.ToArray(), spills.ToArray());
        }

        /// <summary>单个容器的补水便捷入口；同时推进整张网一个步长。</summary>
        public PlumbingMove Supply(string fixtureId, float litresPerSecond, float seconds)
        {
            EnsureIndex();
            if (!TryGetFixture(fixtureId, out Fixture fixture))
                return new PlumbingMove(0f, 0f, 0f);
            if (!(seconds > 0f) || !(litresPerSecond > 0f)) return new PlumbingMove(0f, 0f, 0f);

            singleDemand.Clear();
            singleDemand.Add(new PlumbingDemand(fixtureId, litresPerSecond));
            PlumbingTick tick = Distribute(singleDemand, seconds);
            return new PlumbingMove(litresPerSecond * seconds, tick.SuppliedLitres, 0f);
        }

        // ———————————————————————— 容器排水 ————————————————————————

        /// <summary>
        /// 容器排水：水经局部管流入所属房间支管。
        /// 局部管堵塞、排水口关闭、支管堵塞或支管已满时水排不动，全部留在容器里（回顶），不会清空容器。
        /// </summary>
        public PlumbingMove Drain(Fixture fixture, float seconds)
        {
            EnsureIndex();
            if (!IsMember(fixture) || !(seconds > 0f) || !float.IsFinite(seconds))
                return new PlumbingMove(0f, 0f, 0f);

            LocalPipe pipe = LocalPipeOf(fixture);
            if (pipe == null || !pipe.DrainOpen || pipe.Throughput <= 0f)
                return new PlumbingMove(0f, 0f, 0f);

            PipeSegment branch = SegmentOf(pipe);
            if (branch == null || branch.Conductance <= 0f || branch.FreeCapacity <= 0f)
                return new PlumbingMove(0f, 0f, 0f);

            float requested = Mathf.Min(fixture.StoredLitres, pipe.Throughput * seconds);
            if (requested <= 0f) return new PlumbingMove(0f, 0f, 0f);

            float amount = Mathf.Min(requested, branch.FreeCapacity);
            bool dirty = fixture.IsDirty;
            float moved = fixture.Release(amount);
            float accepted = branch.Accept(moved, dirty);
            if (accepted < moved) fixture.Restore(moved - accepted);
            return new PlumbingMove(requested, accepted, 0f);
        }

        /// <summary>
        /// 一次性排水（冲水这类爆发式排水）：不受局部管每秒流量限制，只看局部管是否堵塞与支管余量。
        /// 接不下的部分留在容器里，由调用方决定保留位置。
        /// </summary>
        public PlumbingMove DrainVolume(Fixture fixture, float litres)
        {
            EnsureIndex();
            if (!IsMember(fixture) || !(litres > 0f) || !float.IsFinite(litres))
                return new PlumbingMove(0f, 0f, 0f);

            LocalPipe pipe = LocalPipeOf(fixture);
            if (pipe == null || !pipe.DrainOpen || pipe.Conductance <= 0f)
                return new PlumbingMove(litres, 0f, 0f);

            PipeSegment branch = SegmentOf(pipe);
            if (branch == null || branch.Conductance <= 0f || branch.FreeCapacity <= 0f)
                return new PlumbingMove(litres, 0f, 0f);

            float amount = Mathf.Min(litres, Mathf.Min(fixture.StoredLitres, branch.FreeCapacity));
            if (amount <= 0f) return new PlumbingMove(litres, 0f, 0f);

            bool dirty = fixture.IsDirty;
            float moved = fixture.Release(amount);
            float accepted = branch.Accept(moved, dirty);
            if (accepted < moved) fixture.Restore(moved - accepted);
            return new PlumbingMove(litres, accepted, 0f);
        }

        // ———————————————————————— 设备临时持有 ————————————————————————
        /// <summary>设备从容器取水（例如用水桶接水），水离开管网由设备持有。</summary>
        public PlumbingMove Draw(Fixture fixture, float litres)
        {
            EnsureIndex();
            if (!IsMember(fixture) || !(litres > 0f) || !float.IsFinite(litres))
                return new PlumbingMove(0f, 0f, 0f);
            float taken = fixture.Release(litres);
            if (taken > 0f) Ledger.RecordWithdraw(taken);
            return new PlumbingMove(litres, taken, 0f);
        }

        /// <summary>设备把水倒回容器；容器装不下时多出的水落地并记进账本。</summary>
        public PlumbingMove Return(Fixture fixture, float litres, bool dirty)
        {
            EnsureIndex();
            if (!IsMember(fixture) || !(litres > 0f) || !float.IsFinite(litres))
                return new PlumbingMove(0f, 0f, 0f);
            float accepted = fixture.Accept(litres, dirty);
            float overflow = Mathf.Max(0f, litres - accepted);
            if (accepted > 0f) Ledger.RecordReturn(accepted);
            if (overflow > 0f)
            {
                // 设备手里的水泼到地面：结清持有量，同时记一次溢出。
                Ledger.RecordReturn(overflow);
                Ledger.RecordSpill(overflow);
            }
            return new PlumbingMove(litres, accepted, overflow);
        }

        /// <summary>把容器里的水直接排到地面。</summary>
        public PlumbingMove Spill(Fixture fixture, float litres)
        {
            EnsureIndex();
            if (!IsMember(fixture) || !(litres > 0f) || !float.IsFinite(litres))
                return new PlumbingMove(0f, 0f, 0f);
            float released = fixture.Release(litres);
            if (released > 0f) Ledger.RecordSpill(released);
            return new PlumbingMove(litres, released, 0f);
        }

        /// <summary>把管段里的水直接排到地面，例如检修开盖时的少量释放。</summary>
        public PlumbingMove Spill(PipeSegment segment, float litres)
        {
            EnsureIndex();
            if (!IsMember(segment) || !(litres > 0f) || !float.IsFinite(litres))
                return new PlumbingMove(0f, 0f, 0f);
            float released = segment.Release(litres);
            if (released > 0f) Ledger.RecordSpill(released);
            return new PlumbingMove(litres, released, 0f);
        }

        /// <summary>设备持有的水被倒掉（水桶泼地）；不经过管网节点，只结清账本。</summary>
        public PlumbingMove SpillHeld(float litres)
        {
            if (!(litres > 0f) || !float.IsFinite(litres)) return new PlumbingMove(0f, 0f, 0f);
            float settled = Mathf.Min(litres, Ledger.ExternalHold);
            if (settled <= 0f) return new PlumbingMove(litres, 0f, 0f);
            Ledger.RecordReturn(settled);
            Ledger.RecordSpill(settled);
            return new PlumbingMove(litres, 0f, settled);
        }

        // ———————————————————————— 堵塞 ————————————————————————

        /// <summary>
        /// 给局部管加减堵塞值。强冲降低的就是这里：<c>AddLoad(pipe, -PlumbingConstants.StrongFlushRelief)</c>，
        /// 只影响这一段，不会解除支管或主管的堵塞。
        /// </summary>
        public void AddLoad(LocalPipe pipe, float load)
        {
            if (IsMember(pipe)) pipe.AddLoad(load);
        }

        /// <summary>给指定管段加减堵塞值；支管与主管各记各的。</summary>
        public void AddLoad(PipeSegment segment, float load)
        {
            if (IsMember(segment)) segment.AddLoad(load);
        }

        /// <summary>清堵只清这一段的堵塞值，不动任何存水。</summary>
        public void ClearLoad(LocalPipe pipe)
        {
            if (IsMember(pipe)) pipe.ClearLoad();
        }

        public void ClearLoad(PipeSegment segment)
        {
            if (IsMember(segment)) segment.ClearLoad();
        }

        // ———————————————————————— 内部实现 ————————————————————————

        private float SupplySlice(IReadOnlyList<PlumbingDemand> demands, float step)
        {
            if (!(step > 0f)) return 0f;
            slots.Clear();
            branchDemand.Clear();
            float total = 0f;
            for (int i = 0; i < demands.Count; i++)
            {
                PlumbingDemand demand = demands[i];
                if (!TryGetFixture(demand.FixtureId, out Fixture fixture)) continue;
                if (!fixture.InletOpen || fixture.FreeCapacity <= 0f) continue;
                PipeSegment branch = SegmentOf(fixture);
                if (branch == null) continue;
                float rate = demand.LitresPerSecond * PathSupplyScale(branch);
                if (rate <= 0f) continue;
                rate = Mathf.Min(rate, fixture.FreeCapacity / step);
                if (rate <= 0f) continue;
                branchDemand.TryGetValue(branch.Id, out float used);
                branchDemand[branch.Id] = used + rate;
                total += rate;
                slots.Add(new SupplySlot { Fixture = fixture, Branch = branch, Rate = rate });
            }
            if (total <= 0f) return 0f;

            float globalScale = Mathf.Min(1f, PlumbingConstants.TotalSupplyLitresPerSecond / total);
            float supplied = 0f;
            for (int i = 0; i < slots.Count; i++)
            {
                SupplySlot slot = slots[i];
                branchDemand.TryGetValue(slot.Branch.Id, out float zone);
                float zoneScale = zone <= 0f ? 0f : Mathf.Min(1f, PlumbingConstants.BranchSupplyLitresPerSecond / zone);
                float accepted = slot.Fixture.Accept(slot.Rate * Mathf.Min(globalScale, zoneScale) * step, false);
                if (accepted <= 0f) continue;
                Ledger.RecordSupply(accepted);
                supplied += accepted;
                supplies.Add(new PlumbingSupply(slot.Fixture.Id, accepted));
            }
            return supplied;
        }

        /// <summary>推进所有管段：先主管（排空即离开系统），再支管（汇入主管）。</summary>
        private float DrainSegments(float step)
        {
            if (!(step > 0f)) return 0f;
            if (segmentOrder == null || segmentOrder.Count != segments.Count) BuildSegmentOrder();
            float drained = 0f;
            for (int i = 0; i < segmentOrder.Count; i++)
            {
                PipeSegment segment = segmentOrder[i];
                if (segment == null || !segment.DrainOpen || segment.StoredLitres <= 0f || segment.Conductance <= 0f) continue;
                float amount = Mathf.Min(segment.StoredLitres, segment.EffectiveDrainRate * step);
                if (amount <= 0f) continue;

                if (segment.Kind == PipeSegmentKind.Main)
                {
                    float released = segment.Release(amount);
                    if (released <= 0f) continue;
                    Ledger.RecordDischarge(released);
                    drained += released;
                    continue;
                }

                PipeSegment parent = ParentOf(segment);
                if (parent == null || parent.Conductance <= 0f) continue;
                amount = Mathf.Min(amount, parent.FreeCapacity);
                if (amount <= 0f) continue;
                bool dirty = segment.IsDirty;
                float moved = segment.Release(amount);
                float accepted = parent.Accept(moved, dirty);
                if (accepted < moved) segment.Restore(moved - accepted);
            }
            return drained;
        }

        private float OverflowSlice()
        {
            float spilled = 0f;
            for (int i = 0; i < fixtures.Count; i++)
            {
                Fixture fixture = fixtures[i];
                if (fixture == null) continue;
                float excess = fixture.StoredLitres - fixture.Capacity;
                if (excess <= 0f) continue;
                float released = fixture.Release(excess);
                if (released <= 0f) continue;
                Ledger.RecordSpill(released);
                spills.Add(new PlumbingSpill(fixture.Id, released, fixture.IsDirty));
                spilled += released;
            }
            for (int i = 0; i < segments.Count; i++)
            {
                PipeSegment segment = segments[i];
                if (segment == null) continue;
                float excess = segment.StoredLitres - segment.Capacity;
                if (excess <= 0f) continue;
                float released = segment.Release(excess);
                if (released <= 0f) continue;
                Ledger.RecordSpill(released);
                spills.Add(new PlumbingSpill(segment.Id, released, segment.IsDirty));
                spilled += released;
            }
            return spilled;
        }

        /// <summary>清水供水能力沿「支管→主管」逐级相乘；与排污堵塞无关。</summary>
        private float PathSupplyScale(PipeSegment branch)
        {
            float scale = 1f;
            PipeSegment current = branch;
            int guard = 0;
            while (current != null && guard++ <= MaxDepth)
            {
                scale *= current.SupplyScale;
                current = ParentOf(current);
            }
            return scale;
        }
    }
}
