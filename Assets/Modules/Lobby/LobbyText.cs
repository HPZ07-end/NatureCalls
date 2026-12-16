using NatureCalls.Core;

namespace NatureCalls.UI
{
    /// <summary>Concrete lobby sentences. Every refusal names the missing condition, never just "cannot".</summary>
    public static class LobbyText
    {
        public static string Describe(LobbyRefusal refusal, string detail = "") => refusal switch
        {
            LobbyRefusal.None => detail,
            LobbyRefusal.NotInRoom => "不在房间里。",
            LobbyRefusal.NotHost => "只有房主可以开始游戏或选择地图。",
            LobbyRefusal.HostDoesNotReady => "房主不需要准备，直接开始即可。",
            LobbyRefusal.WrongPhase => PhaseHint(detail),
            LobbyRefusal.NotEnoughPlayers => "至少需要 2 名玩家。",
            LobbyRefusal.TooManyPlayers => "房间最多 4 名玩家。",
            LobbyRefusal.NotAllReady => "还有玩家没有准备。",
            LobbyRefusal.RoomFull => "房间已满（最多 4 人）。",
            LobbyRefusal.ColorTaken => "这个颜色已经被占用。",
            LobbyRefusal.MapUnavailable => "这张地图当前不可用。",
            LobbyRefusal.NoMapSelected => "请先选择地图。",
            LobbyRefusal.AlreadyReady => "已经准备好了。",
            LobbyRefusal.NotReady => "还有玩家没有在镜子前准备。",
            _ => "现在不能这样做。"
        };

        private static string PhaseHint(string phase) => phase switch
        {
            "waiting" => "房主开始前，先在房间里准备。",
            "meeting" => "先在镜子前完成准备。",
            "map_door_unlocked" => "先选择地图。",
            "map_selected" => "先长按门把手开门。",
            "departing" => "正在进入地图，请稍候。",
            "in_game" => "本局已经开始。",
            _ => "当前阶段不能这样做。"
        };

        public static string PhaseName(LobbyFlowPhase phase) => phase switch
        {
            LobbyFlowPhase.Entry => "未加入房间",
            LobbyFlowPhase.Waiting => "房间准备",
            LobbyFlowPhase.Meeting => "镜前准备",
            LobbyFlowPhase.MapDoorUnlocked => "地图门已解锁",
            LobbyFlowPhase.MapSelected => "已选地图",
            LobbyFlowPhase.Departing => "出发中",
            LobbyFlowPhase.InGame => "游戏中",
            _ => ""
        };

        public static string ReadyState(bool ready) => ready ? "已准备" : "未准备";
    }
}
