using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Network;
using NatureCalls.UI;
using UnityEngine;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.Map
{
    /// <summary>
    /// The map door on the left of the meeting hall. Tap to open the map
    /// chooser, then hold to open the door and depart.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class LobbyMapDoor : InteractableComponent, IHoldInteractable
    {
        public Transform Handle;
        public Transform Leaf;
        public float OpenAngle = 100;
        public float HandleAngle = 95;
        [Min(.1f)] public float InteractionDistance = 2.2f;

        internal bool Selecting => LobbyLocal.Offline?.Phase == LobbyFlowPhase.MapDoorUnlocked ||
            LobbyLocal.Room != null && LobbyLocal.Room.Phase.Value == LobbyPhase.MapDoorUnlocked;
        public float HoldSeconds => LobbyHold.MapOpenSeconds;
        public override float Distance => InteractionDistance;

        public override bool CanInteract(InteractionContext context) => context.Player != null &&
            Vector3.Distance(context.Player.transform.position, transform.position) <= InteractionDistance;

        public override string Prompt(InteractionContext context)
        {
            var room = LobbyLocal.Room;
            if (LobbyLocal.Offline is { } flow)
                return flow.Phase switch
                {
                    LobbyFlowPhase.MapDoorUnlocked => "短按 E 拉把手 · 选择地图",
                    LobbyFlowPhase.MapSelected => "长按 E 开门 · Esc 重选",
                    _ => "地图门 · 先在 1 号镜子前长按 E 准备"
                };
            if (room == null) return "地图门 · 先创建或加入房间";
            return room.Phase.Value switch
            {
                LobbyPhase.Waiting => "地图门 · 房间开始后解锁",
                LobbyPhase.Meeting => $"地图门 · 全员在镜子前准备后解锁（{room.MeetingReadyMembers()}/{room.Members.Count}）",
                LobbyPhase.MapDoorUnlocked when room.IsLeader => "短按 E 拉把手 · 选择地图",
                LobbyPhase.MapDoorUnlocked => "地图门 · 等待房主选图",
                LobbyPhase.MapSelected when room.IsLeader => $"长按 E 开门 · 前往{MapName(room.SelectedMap.Value)} · Esc 重选",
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
            if (Selecting && (room == null || room.IsLeader)) pullUntil = Time.unscaledTime + .18f;
            if (LobbyLocal.Offline is { } flow)
            {
                if (flow.Phase == LobbyFlowPhase.MapDoorUnlocked) LobbyController.RequestMapPanel();
                else if (flow.Phase == LobbyFlowPhase.MapSelected) LobbyLocal.OfflineController.DepartOffline();
                else LobbyRoom.PublishFeedback("先在 1 号镜子前准备。");
                return true;
            }
            if (room == null) { LobbyRoom.PublishFeedback("先创建或加入房间。"); return true; }
            switch (room.Phase.Value)
            {
                case LobbyPhase.MapDoorUnlocked:
                    if (!room.IsLeader) { LobbyRoom.PublishFeedback("只有房主可以选图。"); return true; }
                    LobbyController.RequestMapPanel();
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

        private float pullUntil;
        private TextMesh instruction;
        private Renderer lever;
        private MaterialPropertyBlock highlight;
        private bool lit;

        private void Awake()
        {
            instruction = transform.Find("长按 E 拧动把手")?.GetComponent<TextMesh>();
            if (Handle != null) lever = Handle.Find("Lever")?.GetComponent<Renderer>();
        }

        private void Update()
        {
            if (Handle == null) return;
            var room = LobbyLocal.Room;
            bool available = room != null && (room.Phase.Value == LobbyPhase.MapDoorUnlocked ||
                room.Phase.Value == LobbyPhase.MapSelected);
            available |= LobbyLocal.Offline?.Phase is LobbyFlowPhase.MapDoorUnlocked or LobbyFlowPhase.MapSelected;
            if (instruction != null)
            {
                instruction.gameObject.SetActive(!available || Selecting && LobbyLocal.Player?.GetComponent<PlayerInput>()?.MapChooser == null);
                string hint = !available ? "镜前准备后解锁" : Selecting ? "短按 E 选图" : "长按 E 开门";
                if (instruction.text != hint) instruction.text = hint;
            }
            if (lever != null && available != lit)
            {
                lit = available;
                highlight ??= new MaterialPropertyBlock();
                if (lit) highlight.SetColor("_BaseColor", new Color(1f, .72f, .24f));
                lever.SetPropertyBlock(lit ? highlight : null);
            }
            var input = available && (room == null || room.IsLeader) ? LobbyLocal.Player?.GetComponent<PlayerInput>() : null;
            bool holding = input != null && ReferenceEquals(input.HoldTarget, this);
            float target = holding ? input.HoldProgress : Time.unscaledTime < pullUntil ? .5f : 0f;
            Handle.localRotation = Quaternion.RotateTowards(Handle.localRotation,
                Quaternion.Euler(0, 0, HandleAngle * target), 360f * Time.deltaTime);
        }
    }
}
