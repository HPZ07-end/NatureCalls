namespace NatureCalls.Plumbing
{
    /// <summary>
    /// Palace 统一供排水的批准数值，集中在此，不得散落到设备脚本。
    /// 语义来源：GLOSSARY「Palace 统一供排水修订」「Palace 水量与供水故障」。
    /// 改动这些数值属于语义变化，需要人类批准后才能写入。
    /// </summary>
    public static class PlumbingConstants
    {
        // —— 储水容器 ——
        /// <summary>马桶水箱容量，升。</summary>
        public const float ToiletTankLitres = 6f;
        /// <summary>碗内额外容水，升。</summary>
        public const float ToiletBowlExtraLitres = 4f;
        /// <summary>洗手台盆容量，升。</summary>
        public const float SinkBasinLitres = 2f;
        /// <summary>浴缸容量，升。</summary>
        public const float BathLitres = 20f;
        /// <summary>水桶容量，升。</summary>
        public const float BucketLitres = 3f;
        /// <summary>公共汇合段暂存容量，升。</summary>
        public const float MainRetentionLitres = 8f;

        // —— 供水 ——
        /// <summary>全场总供水上限，升每秒。</summary>
        public const float TotalSupplyLitresPerSecond = 4f;
        /// <summary>单条房间支管供水上限，升每秒。</summary>
        public const float BranchSupplyLitresPerSecond = 3f;
        /// <summary>单个水龙头出水量，升每秒。</summary>
        public const float TapLitresPerSecond = 1f;
        /// <summary>马桶自动补水速度，升每秒。</summary>
        public const float ToiletRefillLitresPerSecond = .5f;
        /// <summary>水桶接水或倒水速度，升每秒。</summary>
        public const float BucketTransferLitresPerSecond = 1f;
        /// <summary>进水接头漏水速度，升每秒。</summary>
        public const float InletLeakLitresPerSecond = .2f;
        /// <summary>供水调节器故障后的供水能力比例。</summary>
        public const float RegulatorSupplyScale = .4f;

        // —— 健康排水 ——
        /// <summary>马桶排水速度，升每秒。</summary>
        public const float ToiletDrainLitresPerSecond = 4f;
        /// <summary>洗手台排水速度，升每秒。</summary>
        public const float SinkDrainLitresPerSecond = 1.2f;
        /// <summary>浴缸排水速度，升每秒。</summary>
        public const float BathDrainLitresPerSecond = 2f;
        /// <summary>房间支管排水速度，升每秒。</summary>
        public const float BranchDrainLitresPerSecond = 6f;
        /// <summary>公共主管排水速度，升每秒。</summary>
        public const float MainDrainLitresPerSecond = 8f;

        // —— 堵塞 ——
        /// <summary>堵塞值正常区间上限；低于此值排水全通。</summary>
        public const float LoadNormalCeiling = 59f;
        /// <summary>排水开始受限的堵塞值；60–99 时排水能力降为 40%。</summary>
        public const float LoadSlowFloor = 60f;
        /// <summary>全堵阈值。</summary>
        public const float LoadBlocked = 100f;
        /// <summary>排水缓慢时的通量比例。</summary>
        public const float SlowConductance = .4f;
        /// <summary>洗手台排放杂物带来的堵塞值。</summary>
        public const float SinkWasteLoad = 10f;
        /// <summary>浴缸排放脏水带来的堵塞值。</summary>
        public const float BathWasteLoad = 20f;
        /// <summary>污物正常或强冲流经房间支管带来的堵塞值。</summary>
        public const float BranchWasteLoad = 10f;
        /// <summary>污物正常或强冲流经公共主管带来的堵塞值。</summary>
        public const float MainWasteLoad = 5f;
        /// <summary>满水强冲降低的局部堵塞值。</summary>
        public const float StrongFlushRelief = 60f;

        // —— 守恒校验 ——
        /// <summary>水量守恒比对的容差，升。</summary>
        public const float LitreEpsilon = .001f;

        /// <summary>堵塞值 → 通量比例：正常 1、缓慢 0.4、全堵 0。</summary>
        public static float Conductance(float load)
        {
            if (load >= LoadBlocked) return 0f;
            if (load >= LoadSlowFloor) return SlowConductance;
            return 1f;
        }

        /// <summary>把堵塞值收进 0–100。</summary>
        public static float ClampLoad(float load)
        {
            if (!(load > 0f)) return 0f;
            return load > LoadBlocked ? LoadBlocked : load;
        }
    }
}
