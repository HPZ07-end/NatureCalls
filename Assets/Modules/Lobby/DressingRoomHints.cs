using NatureCalls.Map;
using NatureCalls.Network;
using NatureCalls.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.UI
{
    /// <summary>Bottom-screen prompt for the DressingRoom: offline walker or the networked lobby avatar.</summary>
    public sealed class DressingRoomHints : MonoBehaviour
    {
        public Playground World;
        public LobbyController Lobby;
        public Text Label;

        private void Start()
        {
            if (!Label) return;
            var theme = HudTheme.For("DressingRoom");
            Label.color = theme.Paper;
            if (!Label.TryGetComponent<Outline>(out var outline)) outline = Label.gameObject.AddComponent<Outline>();
            outline.effectColor = theme.Ink;
            outline.effectDistance = new Vector2(1,-1);
        }

        private void LateUpdate()
        {
            var manager = NetworkManager.Singleton;
            var avatar = manager != null ? manager.LocalClient?.PlayerObject : null;
            var player = avatar != null ? avatar.GetComponent<Movement>() : null;
            if (player == null && World != null) player = World.OfflinePlayer;
            Label.enabled = player != null && (Lobby == null || (!Lobby.IsOutfitPanelOpen && !Lobby.IsLobbyOpen));
            if (!Label.enabled) return;
            var toilets = World != null ? World.GetComponentInChildren<ToiletLobby>() : null;
            if (toilets == null) toilets = FindFirstObjectByType<ToiletLobby>();
            if (toilets != null && toilets.Transitioning) { Label.enabled = false; return; }
            var input = player.GetComponent<PlayerInput>();
            input.RefreshFocus();
            var focus = input.FocusPrompt;
            var stool = DressingRoomStool.CarriedBy(player);
            var prompt = stool == null ? focus : "F  放下凳子";
            Label.text = string.IsNullOrEmpty(prompt) ? IdleHint(toilets) : prompt;
        }

        private static string IdleHint(ToiletLobby toilets)
        {
            var room = LobbyRoom.Current;
            if (room == null)
                return toilets != null && toilets.Inside
                    ? "近距离看向马桶，选择联机方式 · 返回门按 E"
                    : "WASD 前后左右移动 · 鼠标观察\n对准镜子按 E 换装 · 马桶旁的面板创建或加入房间";
            return room.Phase.Value switch
            {
                LobbyPhase.Waiting => "房间里按准备 · 房主开始后隔间门解锁 · 转身开门",
                LobbyPhase.Meeting => "走到自己隔间对面的镜子 · 长按 E 准备 · 旁边台面换色",
                LobbyPhase.MapDoorUnlocked => "全员已准备 · 地图门在左侧 · 房主长按把手选择地图",
                LobbyPhase.MapSelected => "地图已选 · 房主长按门把手开门",
                LobbyPhase.Departing => "正在开门…",
                _ => ""
            };
        }
    }
}
