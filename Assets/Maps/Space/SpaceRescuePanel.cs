using NatureCalls.Network;
using NatureCalls.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NatureCalls.Map
{
    // Fictional suit connectors, not a real-world AED placement guide.
    internal sealed class SpaceRescuePanel
    {
        private readonly Movement player;
        private readonly SpacePracticeNeeds target, rescuer;
        private readonly uint emergency;
        private readonly bool[] placed = new bool[2];
        private int drag = -1;
        private Vector2 pointer;
        private bool submitted, pressing;
        internal bool Ready => placed[0] && placed[1];
        internal static Rect Confirm => new(1110, 687, 318, 80);
        private float submittedAt, missUntil;
        private static readonly Color Mint = new(.24f, .92f, .8f);
        private static readonly Color Gold = new(1f, .74f, .28f);
        private static readonly Color Ink = new(.045f, .095f, .14f);
        internal static Rect Pad(int i) => new(1130, 417 + 132 * i, 278, 98);
        internal static Rect Socket(int i) => new(638 + i * 180, 455 + i * 118, 104, 98);
        internal SpaceRescuePanel(Movement player, SpacePracticeNeeds target)
        {
            this.player = player;
            this.target = target;
            emergency = target.Emergency;
            rescuer = player.GetComponent<SpacePracticeNeeds>();
        }

        internal bool Tick(bool cancel)
        {
            if (!target || !rescuer || rescuer.Incapacitated || !LobbyRoom.Current ||
                LobbyRoom.Current.RoundRemaining <= 0 || !player.Controlled) return true;
            if (!target.Incapacitated || target.Emergency != emergency)
            {
                if (submitted && Time.unscaledTime - submittedAt < .65f) return false;
                rescuer.Notify("救援成功 · 队友已恢复行动");
                return true;
            }
            if (!Facilities.Current || !Facilities.Current.AED || Facilities.Current.AED.PickedUpBy != player ||
                !target.InRescueRange(player) || submitted && Time.unscaledTime - submittedAt > 4f)
            {
                rescuer.Notify("救援中断 · 请靠近队友并重新尝试");
                return true;
            }
            if (submitted) return false;
            if (cancel) return true;
            var mouse = Mouse.current;
            if (!Application.isFocused || mouse == null) { pressing = false; drag = -1; return false; }
            var pos = mouse.position.ReadValue();
            float scale = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
            if (scale <= 0) return false;
            var local = new Vector2(pos.x - Screen.width * .5f, Screen.height * .5f - pos.y) / scale;
            Drag(local + new Vector2(960, 540), mouse.leftButton.wasPressedThisFrame, mouse.leftButton.wasReleasedThisFrame);
            return false;
        }

        internal void Drag(Vector2 point, bool down, bool up)
        {
            if (submitted) return;
            pointer = point;
            if (Ready)
            {
                if (down) pressing = Confirm.Contains(point);
                if (!up) return;
                bool confirm = pressing && Confirm.Contains(point);
                pressing = false;
                if (!confirm) return;
                submitted = true;
                submittedAt = Time.unscaledTime;
                player.GetComponent<NeedsSync>().FinishSpaceRescueRpc(target.GetComponent<NeedsSync>().OwnerClientId, emergency);
                return;
            }
            if (down)
                for (int i = 0; i < 2; i++)
                    if (!placed[i] && Pad(i).Contains(point)) drag = i;
            if (!up || drag < 0) return;
            if (Socket(drag).Contains(point)) placed[drag] = true;
            else missUntil = Time.unscaledTime + 1.3f;
            drag = -1;
        }

        internal void Draw(float width, float height, GUIStyle style)
        {
            var offset = new Vector2(width * .5f - 960, height * .5f - 540);
            void Fill(Rect r, Color c, float radius = 12)
            {
                r.position += offset;
                GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, radius);
            }
            void Text(Rect r, string s, Color c, int size = 28)
            {
                r.position += offset;
                style.normal.textColor = c;
                style.fontSize = size;
                GUI.Label(r, s, style);
            }
            int oldSize = style.fontSize;
            var oldColor = style.normal.textColor;
            Fill(new Rect(-offset.x, -offset.y, width, height), new Color(0, .025f, .06f, .82f), 0);
            Fill(new Rect(410, 145, 1100, 790), Ink, 32);
            Text(new Rect(460, 176, 1000, 65), "AED   /   紧急除颤", Color.white, 42);
            Text(new Rect(460, 242, 1000, 45), "按住鼠标左键，将两片电极拖到太空服上对应的编号处", Mint);
            Fill(new Rect(463, 316, 576, 482), new Color(.09f,.17f,.23f), 24);
            var suit = new Color(.72f,.8f,.83f);
            Fill(new Rect(682, 330, 142, 132), suit, 60);
            Fill(new Rect(697, 355, 112, 73), Ink, 34);
            Fill(new Rect(713, 366, 68, 9), Mint);
            Fill(new Rect(550, 462, 404, 205), suit, 60);
            Fill(new Rect(612, 435, 280, 303), new Color(.91f,.94f,.96f), 38);
            Fill(new Rect(615, 712, 274, 27), Ink);
            Fill(new Rect(746, 451, 12, 260), suit);
            for (int i = 0; i < 2; i++)
            {
                var accent = i == 0 ? Gold : Mint;
                var slot = Socket(i);
                Fill(slot, accent);
                if (!placed[i]) Fill(new Rect(slot.x + 5, slot.y + 5, 94, 88), Ink);
                Text(slot, placed[i] ? "已连接" : $"0{i+1}", placed[i] ? Ink : accent, 27);
                Fill(Pad(i), placed[i] || drag == i ? new Color(.12f,.21f,.27f) : accent);
                Text(Pad(i), placed[i] ? "已连接" : $"电极片   0{i+1}", placed[i] || drag == i ? Color.white : Ink);
            }
            Text(new Rect(1080, 335, 380, 62), $"连接进度   {(placed[0]?1:0) + (placed[1]?1:0)} / 2", Color.white);
            Fill(Confirm, Ready && !submitted ? (pressing ? Color.white : Gold) : new Color(.12f,.21f,.27f), 18);
            Text(Confirm, submitted ? "电击中…" : "确认电击", Ready && !submitted ? Ink : suit);
            Text(new Rect(460, 792, 1000, 48), submitted ? "正在确认救援结果…" :
                !Ready && Time.unscaledTime < missUntil ? "请对准相同编号再试" :
                Ready ? "连接完成，等待确认    ·    Esc 取消" : "等待电极片连接    ·    Esc 取消", Gold, 24);
            Text(new Rect(460, 850, 1000, 50), "游戏模拟  ·  非急救教学     /     对局计时和耗氧继续", suit, 22);
            if (drag >= 0)
            {
                var r = new Rect(pointer.x - 45, pointer.y - 42, 90, 84);
                Fill(r, drag == 0 ? Gold : Mint);
                Text(r, $"0{drag+1}", Ink);
            }
            style.fontSize = oldSize;
            style.normal.textColor = oldColor;
        }
    }
}
