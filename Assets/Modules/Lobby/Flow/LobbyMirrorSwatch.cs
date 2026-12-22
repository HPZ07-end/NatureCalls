using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Network;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>The clay swatch beside a mirror: press E to take the next free color.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class LobbyMirrorSwatch : InteractableComponent
    {
        public LobbyMirrorStation Station;
        public Renderer Swatch;
        [Min(.1f)] public float InteractionDistance = 2.2f;

        public override float Distance => InteractionDistance;

        public override bool CanInteract(InteractionContext context) =>
            context.Player != null && Station != null &&
            Vector3.Distance(context.Player.transform.position, transform.position) <= InteractionDistance;

        public override string Prompt(InteractionContext context)
        {
            var room = LobbyLocal.Room;
            if (LobbyLocal.Offline != null && Station.Slot == 0)
                return LobbyLocal.Offline.Find(0).MeetingReady ? "长按镜子取消准备后换色" : "E 换色";
            if (room == null) return "色块 · 先创建或加入房间";
            var member = LobbyLocal.Member;
            if (!LobbyLocal.HasMember || Station == null || member.Slot != Station.Slot)
                return "色块 · 只有这个隔间的主人能换色";
            if (room.Phase.Value != LobbyPhase.Meeting) return "色块 · 现在不能换色";
            if (member.MeetingReady) return "已准备 · 长按镜子取消后才能换色";
            return $"E 换色 · 当前{LobbyPalette.NameOf(member.Color)}";
        }

        public override bool Perform(InteractionContext context)
        {
            var room = LobbyLocal.Room;
            if (LobbyLocal.Offline is { } flow && Station.Slot == 0)
            {
                int selected = LobbyPalette.Next(flow.Find(0).Color);
                if (flow.SetColor(0, selected) == LobbyRefusal.None)
                    context.Player.GetComponent<PlayerAppearance>().ApplyIdentityColor(LobbyPalette.ColorOf(selected));
                return true;
            }
            if (room == null) { LobbyRoom.PublishFeedback("先创建或加入房间。"); return true; }
            var member = LobbyLocal.Member;
            if (Station == null || !LobbyLocal.HasMember || member.Slot != Station.Slot)
            { LobbyRoom.PublishFeedback("只有这个隔间的主人能换色。"); return true; }
            if (member.MeetingReady) { LobbyRoom.PublishFeedback("长按镜子取消准备后才能换色。"); return true; }
            if (room.Phase.Value != LobbyPhase.Meeting) return true;
            var next = LobbyPalette.Next(member.Color);
            while (next != member.Color)
            {
                bool confirmed = false;
                foreach (var other in room.Members)
                    if (other.Color == next && other.MeetingReady) confirmed = true;
                if (!confirmed) { room.SetColor(next); return true; }
                next = LobbyPalette.Next(next);
            }
            LobbyRoom.PublishFeedback("其他颜色均已确认，可请队友长按镜子取消准备。");
            return true;
        }

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private MaterialPropertyBlock block;

        private void Update()
        {
            if (Swatch == null) return;
            var room = LobbyLocal.Room;
            int color = room != null && Station != null ? ColorOf(room, Station.Slot) : 0;
            if (LobbyLocal.Offline != null && Station.Slot == 0) color = LobbyLocal.Offline.Find(0).Color;
            block ??= new MaterialPropertyBlock();
            Swatch.GetPropertyBlock(block);
            block.SetColor(BaseColor, LobbyPalette.ColorOf(color));
            Swatch.SetPropertyBlock(block);
        }

        private static int ColorOf(LobbyRoom room, int slot)
        {
            foreach (var member in room.Members)
                if (member.Slot == slot) return member.Color;
            return slot;
        }
    }
}
