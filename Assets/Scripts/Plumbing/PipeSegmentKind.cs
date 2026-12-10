namespace NatureCalls.Plumbing
{
    /// <summary>管网主干上的管段角色。</summary>
    public enum PipeSegmentKind : byte
    {
        /// <summary>公共主管：树的根，只有它排空时水才离开系统。</summary>
        Main = 0,
        /// <summary>房间支管：挂在公共主管下，末端接各设备的局部管。</summary>
        Branch = 1
    }
}
