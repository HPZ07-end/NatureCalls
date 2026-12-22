using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Network;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>
    /// The mirror of one compartment slot. Long-press is the second preparation; the frame shows that
    /// player's color and whether they are ready. Color itself is changed at the swatch beneath it.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class LobbyMirrorStation : InteractableComponent, IHoldInteractable
    {
        public int Slot;
        public Renderer Frame;
        public Transform ReadyMark;
        public Transform StandingPoint;
        public TextMesh Label;
        [Min(.1f)] public float InteractionDistance = 2.2f;

        public float HoldSeconds => LobbyHold.ReadySeconds;
        public override float Distance => InteractionDistance;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private MaterialPropertyBlock block;

        private void Start()
        {
            if (Label == null) return;
            Label.transform.localPosition = new Vector3(0, 2.08f, .08f);
            Label.characterSize = .019f;
            LobbyBodyButton.Create(this, 0, PlayerBodyType.Swift, "矮");
            LobbyBodyButton.Create(this, 1, PlayerBodyType.Balanced, "中");
            LobbyBodyButton.Create(this, 2, PlayerBodyType.Tall, "高");
            if (ReadyMark == null) return;
            ReadyMark.localPosition = new Vector3(0, 2.29f, .14f);
            ReadyMark.localScale = new Vector3(.24f, .07f, .07f);
            var lamp = ReadyMark.gameObject.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = new Color(.52f, 1f, .67f);
            lamp.range = .6f;
            lamp.intensity = .032f;
            lamp.shadows = LightShadows.None;
        }

        private bool Near(Movement player)
        {
            if (player == null) return false;
            var anchor = StandingPoint != null ? StandingPoint.position : transform.position;
            return Vector3.Distance(player.transform.position, anchor) <= InteractionDistance;
        }

        public override bool CanInteract(InteractionContext context) => Near(context.Player);

        public override string Prompt(InteractionContext context) =>
            PromptFor(LobbyLocal.Room, LobbyLocal.Member, LobbyLocal.InRoom, LobbyLocal.HasMember);

        /// <summary>Shared with the HUD so the prompt never needs the component instance.</summary>
        public string PromptFor(LobbyRoom room, LobbyMember member, bool inRoom, bool hasMember)
        {
            if (LobbyLocal.Offline is { } solo)
                return Slot != 0 ? "请使用 1 号镜子" : solo.Find(0).MeetingReady
                    ? "长按 E 取消准备 · 左侧地图门选图" : "色块按 E 换色 · 镜前长按 E 准备";
            if (!inRoom) return "镜子 · 先在马桶前创建或加入房间";
            if (!hasMember) return "镜子 · 未占用";
            if (!SlotOccupied(room)) return "镜子 · 未占用";
            if (member.Slot != Slot) return $"玩家 {Slot + 1} 的镜子 · 已选{LobbyPalette.NameOf(ColorOf(room))}";
            return room.Phase.Value switch
            {
                LobbyPhase.Waiting => "镜子 · 房主开始后才能使用",
                LobbyPhase.Meeting => member.MeetingReady
                    ? $"已准备 · {LobbyPalette.NameOf(member.Color)} · 长按 E 取消"
                    : $"长按 E 在镜子前准备 · 当前{LobbyPalette.NameOf(member.Color)} · 旁边台面换色",
                LobbyPhase.MapDoorUnlocked => "已准备 · 左侧地图门已解锁 · 长按 E 取消准备",
                LobbyPhase.MapSelected => "已准备 · 房主开门后出发",
                _ => "镜子"
            };
        }

        private int ColorOf(LobbyRoom room)
        {
            foreach (var member in room.Members)
                if (member.Slot == Slot) return member.Color;
            return Slot;
        }

        public override bool Perform(InteractionContext context)
        {
            var room = LobbyLocal.Room;
            if (LobbyLocal.Offline is { } flow && Slot == 0)
            {
                flow.SetMeetingReady(0, !flow.Find(0).MeetingReady);
                LobbyRoom.PublishFeedback(flow.AllMeetingReady ? "左侧地图门已解锁 · 短按 E 选图" : "已取消准备");
                return true;
            }
            if (room == null) { LobbyRoom.PublishFeedback("先从马桶前的界面创建或加入房间。"); return true; }
            var member = LobbyLocal.Member;
            if (!LobbyLocal.HasMember) return true;
            if (member.Slot != Slot) { LobbyRoom.PublishFeedback($"这是玩家 {Slot + 1} 的镜子。"); return true; }
            if (room.Phase.Value == LobbyPhase.Waiting) { LobbyRoom.PublishFeedback("等房主开始后，镜子才能准备。"); return true; }
            if (room.Phase.Value != LobbyPhase.Meeting && room.Phase.Value != LobbyPhase.MapDoorUnlocked)
            { LobbyRoom.PublishFeedback("现在不能准备。"); return true; }
            room.SetMeetingReady(!member.MeetingReady);
            return true;
        }

        private void Update()
        {
            var room = LobbyLocal.Room;
            int color = room != null ? ColorOf(room) : Slot;
            var member = LobbyLocal.Member;
            bool mine = LobbyLocal.HasMember && member.Slot == Slot;
            bool ready = false;
            if (room != null)
                foreach (var occupant in room.Members)
                    if (occupant.Slot == Slot) ready = occupant.MeetingReady;
            if (LobbyLocal.Offline is { } offline && Slot == 0)
            {
                mine = true;
                ready = offline.Find(0).MeetingReady;
                color = offline.Find(0).Color;
            }
            var tint = room == null && !mine ? new Color(.72f, .70f, .64f) : LobbyPalette.ColorOf(color);
            if (!mine) tint = Color.Lerp(tint, new Color(.55f, .53f, .50f), .55f);
            Paint(Frame, tint, ready ? .22f : .04f);
            if (ReadyMark != null) ReadyMark.gameObject.SetActive(ready);
            if (Label != null)
            {
                bool occupied = mine || room != null && SlotOccupied(room);
                var caption = !occupied ? "未占用" :
                    $"玩家 {Slot + 1}{(mine ? "（你）" : "")} · {LobbyPalette.NameOf(color)}\n{(ready ? "已准备" : "未准备")}";
                if (Label.text != caption) Label.text = caption;
                Label.color = ready ? new Color(.96f, .80f, .42f)
                    : occupied ? new Color(.90f, .87f, .78f) : new Color(.58f, .56f, .52f);
            }
        }

        private bool SlotOccupied(LobbyRoom room)
        {
            foreach (var member in room.Members)
                if (member.Slot == Slot) return true;
            return false;
        }

        private void Paint(Renderer target, Color color, float emission)
        {
            if (target == null) return;
            block ??= new MaterialPropertyBlock();
            target.GetPropertyBlock(block);
            block.SetColor(BaseColor, color);
            block.SetColor(EmissionColor, color * emission);
            target.SetPropertyBlock(block);
        }
    }
}
