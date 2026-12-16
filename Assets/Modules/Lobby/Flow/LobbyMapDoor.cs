using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Network;
using NatureCalls.UI;
using UnityEngine;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.Map
{
    /// <summary>
    /// The map door on the left of the meeting hall. Long-press twists the handle: first to open the map
    /// chooser, then (after a map is chosen) to open the door and depart.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class LobbyMapDoor : InteractableComponent, IHoldInteractable
    {
        public Transform Handle;
        public Transform Leaf;
        public float OpenAngle = 100;
        public float HandleAngle = 95;
        [Min(.1f)] public float InteractionDistance = 2.2f;

        public float HoldSeconds => LobbyHold.MapOpenSeconds;
        public override float Distance => InteractionDistance;

        public override bool CanInteract(InteractionContext context) => context.Player != null &&
            Vector3.Distance(context.Player.transform.position, transform.position) <= InteractionDistance;

        public override string Prompt(InteractionContext context)
        {
            var room = LobbyLocal.Room;
            if (room == null) return "地图门 · 先创建或加入房间";
            return room.Phase.Value switch
            {
                LobbyPhase.Waiting => "地图门 · 房间开始后解锁",
                LobbyPhase.Meeting => $"地图门 · 全员在镜子前准备后解锁（{room.MeetingReadyMembers()}/{room.Members.Count}）",
                LobbyPhase.MapDoorUnlocked when room.IsLeader => "长按 E 拧动把手 · 选择地图",
                LobbyPhase.MapDoorUnlocked => "地图门 · 等待房主选图",
                LobbyPhase.MapSelected when room.IsLeader => $"长按 E 开门 · 前往{MapName(room.SelectedMap.Value)}",
                LobbyPhase.MapSelected => "地图门 · 等待房主开门",
                LobbyPhase.Departing => "地图门 · 正在开门",
                _ => "地图门"
            };
        }

        private static string MapName(int catalogIndex)
        {
            var room = LobbyLocal.Room;
            if (room?.Maps == null || catalogIndex < 0 || catalogIndex >= room.Maps.Count) return "地图";
            return room.Maps[catalogIndex].DisplayName;
        }

        public override bool Perform(InteractionContext context)
        {
            var room = LobbyLocal.Room;
            if (room == null) { LobbyRoom.PublishFeedback("先创建或加入房间。"); return true; }
            switch (room.Phase.Value)
            {
                case LobbyPhase.MapDoorUnlocked:
                    if (!room.IsLeader) { LobbyRoom.PublishFeedback("只有房主可以选图。"); return true; }
                    LobbyController.RequestMapPanel();
                    LobbyRoom.PublishFeedback("地图门开了缝：选择地图后，再长按把手开门。");
                    return true;
                case LobbyPhase.MapSelected:
                    if (!room.IsLeader) { LobbyRoom.PublishFeedback("只有房主可以开门。"); return true; }
                    room.ConfirmMap();
                    return true;
                case LobbyPhase.Meeting:
                    LobbyRoom.PublishFeedback($"还有 {room.Members.Count - room.MeetingReadyMembers()} 名玩家没有在镜子前准备。");
                    return true;
                default:
                    LobbyRoom.PublishFeedback("地图门现在锁着。");
                    return true;
            }
        }

        private void Update()
        {
            if (Handle == null) return;
            var input = LobbyLocal.Player != null ? LobbyLocal.Player.GetComponent<PlayerInput>() : null;
            bool holding = input != null && ReferenceEquals(input.HoldTarget, this);
            float target = holding ? input.HoldProgress : 0;
            Handle.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(0, HandleAngle, target));
        }
    }
}
