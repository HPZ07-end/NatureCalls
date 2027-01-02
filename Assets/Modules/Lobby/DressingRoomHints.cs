using NatureCalls.Map;
using NatureCalls.Core;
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
            Label.rectTransform.anchoredPosition = new Vector2(0, HandBar.Top1080 + 48);
            Label.horizontalOverflow = HorizontalWrapMode.Overflow;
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
            Label.enabled = !Archive.ArchiveController.Reading && player != null && (Lobby == null || (!Lobby.IsOutfitPanelOpen && !Lobby.IsLobbyOpen));
            if (!Label.enabled) return;
            var toilets = World != null ? World.GetComponentInChildren<ToiletLobby>() : null;
            if (toilets == null) toilets = FindFirstObjectByType<ToiletLobby>();
            if (toilets != null && toilets.Transitioning) { Label.enabled = false; return; }
            var input = player.GetComponent<PlayerInput>();
            input.RefreshFocus();
            var feedback = Lobby != null ? Lobby.InteractionFeedback(input.Focus) : "";
            if (!string.IsNullOrEmpty(feedback)) { Label.text = feedback; return; }
            var focus = input.FocusPrompt;
            var stool = DressingRoomStool.CarriedBy(player);
            var prompt = stool == null ? focus : "F  放下凳子";
            // The lesson already guides the player through the room.
            Label.text = !string.IsNullOrEmpty(prompt) ? prompt : Archive.TutorialDirector.Active ? "" : IdleHint(toilets);
        }

        private static string IdleHint(ToiletLobby toilets)
        {
            var room = LobbyRoom.Current;
            if (LobbyLocal.Offline != null)
                return LobbyLocal.Offline.Phase switch
                {
                    LobbyFlowPhase.Meeting => "对面色块按 E 换色 · 镜前准备",
                    LobbyFlowPhase.MapDoorUnlocked => "左侧地图门 · 短按 E 选图",
                    LobbyFlowPhase.MapSelected => "地图门开门出发 · Esc 重选",
                    _ => "正在出发…"
                };
            if (room == null)
                return toilets != null && toilets.Inside
                    ? "近距离看向马桶，选择联机方式 · 返回门按 E"
                    : "靠近马桶看向水面 · E 打开大厅";
            return room.Phase.Value switch
            {
                LobbyPhase.Waiting => "对准马桶按 E 查看房间 · 全员准备后由房主开始",
                LobbyPhase.Meeting => "转身按 E 开门 · 对面色块按 E 换色 · 去镜子前准备",
                LobbyPhase.MapDoorUnlocked => "全员已准备 · 地图门在左侧 · 房主短按 E 选图",
                LobbyPhase.MapSelected => "地图已选 · 等房主开门",
                LobbyPhase.Departing => "正在开门…",
                _ => ""
            };
        }
    }
}
