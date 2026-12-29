using NatureCalls.Network;
using NatureCalls.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NatureCalls.Map
{
    // Fictional suit connectors, not a real-world AED placement guide.
    internal sealed class SpaceRescuePanel
    {
        private readonly SpaceAudio audio;
        private readonly Movement player;
        private bool restored, exitRequested;
        private readonly float opened = Time.unscaledTime;
        private float closing = -1;
        private readonly Volume blur;
        private readonly UniversalAdditionalCameraData cameraData;
        private readonly bool previousPost;
        private float Reveal => Mathf.SmoothStep(0,1,(Time.unscaledTime-opened)/.38f) *
            (closing < 0 ? 1 : 1-Mathf.SmoothStep(0,1,(Time.unscaledTime-closing)/.24f));
        private float Lift => (1-Reveal)*980;

        internal void Focus(Transform eye)
        {
            if (!target || !eye) return;
            Vector3 delta = target.transform.position + Vector3.up * 1.15f - eye.position;
            if (delta.sqrMagnitude < .36f) return;
            var travel = delta.normalized * (.16f * Reveal);
            if (!Physics.Raycast(eye.position, delta.normalized, .32f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                eye.position += travel;
            eye.rotation = Quaternion.Slerp(eye.rotation, Quaternion.LookRotation(delta), .45f * Reveal);
        }
        private float Elapsed => restored ? Time.unscaledTime - restoredAt : -1;
        internal bool Stable => Elapsed >= 4.2f;
        private float restoredAt;
        private readonly SpacePracticeNeeds target, rescuer;
        private readonly uint emergency;
        private readonly bool[] placed = new bool[2];
        private int drag = -1;
        private Vector2 pointer;
        private bool submitted, pressing;
        internal bool Ready => placed[0] && placed[1];
        internal static Rect Confirm => new(1344, 687, 318, 80);
        private float submittedAt, missUntil;
        private static NatureCalls.UI.HudTheme Theme => NatureCalls.UI.HudTheme.For("SpaceMapV2Prototype");
        private static Color Mint => Theme.Accent;
        private static readonly Color Gold = new(1f, .74f, .28f);
        private static Color Ink => Theme.Ink;
        internal static Rect Pad(int i) => new(1364, 417 + 132 * i, 278, 98);
        internal static Rect Socket(int i) => new(872 + i * 180, 455 + i * 118, 104, 98);
        internal SpaceRescuePanel(Movement player, SpacePracticeNeeds target)
        {
            this.player = player;
            audio = Object.FindFirstObjectByType<SpaceAudio>();
            if (audio) audio.StartMonitor();
            var output = UI.Hud.World?.Camera?.Output;
            if (output && output.TryGetComponent(out cameraData))
            {
                previousPost = cameraData.renderPostProcessing;
                cameraData.renderPostProcessing = true;
            }
            blur = new GameObject("AED focus").AddComponent<Volume>();
            blur.transform.SetParent(player.transform, false);
            blur.isGlobal = true;
            blur.priority = 90;
            blur.weight = 0;
            var depth = blur.profile.Add<DepthOfField>();
            depth.mode.Override(DepthOfFieldMode.Gaussian);
            depth.gaussianStart.Override(.2f);
            depth.gaussianEnd.Override(1.6f);
            depth.gaussianMaxRadius.Override(1f);
            this.target = target;
            emergency = target.Emergency;
            rescuer = player.GetComponent<SpacePracticeNeeds>();
        }

        internal bool Tick(bool cancel)
        {
            if (blur) blur.weight = Reveal;
            if (closing >= 0) return Time.unscaledTime - closing >= .24f;
            if (!target || !rescuer || rescuer.Incapacitated || (!target.LocalPatient && (!LobbyRoom.Current || LobbyRoom.Current.RoundRemaining <= 0)) || !player.Controlled) return true;
            if (target.Emergency != emergency && target.Incapacitated) return true;
            if (!target.Incapacitated)
            {
                if (!submitted) return true;
                if (!restored)
                {
                    restored = true;
                    restoredAt = Time.unscaledTime;
                    if (audio) audio.Recovery(true);
                }

            }
            else
            {
                if ((target.LocalPatient ? player.GetComponent<Input.PlayerInput>().HeldItem is not Facility.SpaceAED :
                    !Facilities.Current || !Facilities.Current.AED || Facilities.Current.AED.PickedUpBy != player) ||
                    !target.InRescueRange(player) || submitted && Time.unscaledTime - submittedAt > 4f)
                {
                    rescuer.Notify("救援中断 · 请靠近队友并重新尝试");
                    return true;
                }
                if (submitted) return false;
            }
            if (cancel || exitRequested)
            {
                closing = Time.unscaledTime;
                drag = -1;
                return false;
            }
            var mouse = Mouse.current;
            if (!Application.isFocused || mouse == null) { pressing = false; drag = -1; return false; }
            var pos = mouse.position.ReadValue();
            float scale = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
            if (scale <= 0) return false;
            var local = new Vector2(pos.x - Screen.width * .5f, Screen.height * .5f - pos.y) / scale;
            Drag(local + new Vector2(960, 540 - Lift), mouse.leftButton.wasPressedThisFrame, mouse.leftButton.wasReleasedThisFrame);
            return false;
        }

        internal void Drag(Vector2 point, bool down, bool up)
        {
            if (restored)
            {
                if (down) pressing = Confirm.Contains(point);
                if (up)
                {
                    exitRequested = pressing && Confirm.Contains(point);
                    pressing = false;
                }
                return;
            }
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
                if (target.LocalPatient) target.SetHealth(SpacePracticeNeeds.MaximumHealth);
                else player.GetComponent<NeedsSync>().FinishSpaceRescueRpc(target.GetComponent<NeedsSync>().OwnerClientId, emergency);
                return;
            }
            if (down)
                for (int i = 0; i < 2; i++)
                    if (!placed[i] && Pad(i).Contains(point)) drag = i;
            if (!up || drag < 0) return;
            bool connected = Socket(drag).Contains(point);
            if (connected) { placed[drag] = true; missUntil = 0; }
            else missUntil = Time.unscaledTime + 1.3f;
            if (audio) audio.PadFeedback(connected, Ready);
            drag = -1;
        }

        // Fictional telemetry only. No simulation or network state is derived from these samples.
        internal static float Sample(float t, bool regular)
        {
            if (!regular)
                return (.43f * Mathf.Sin(31 * t + Mathf.Sin(7 * t)) + .28f * Mathf.Sin(47 * t)
                    + .15f * Mathf.Sin(79 * t)) * (.7f + .3f * Mathf.Sin(9 * t));
            float phase = Mathf.Repeat(t * 1.3f, 1);
            float Peak(float center, float width)
            {
                float x = (phase - center) / width;
                return Mathf.Exp(-x * x);
            }
            return .12f * Peak(.17f, .046f) - .18f * Peak(.33f, .018f) + .94f * Peak(.37f, .016f)
                - .29f * Peak(.41f, .022f) + .24f * Peak(.66f, .085f);
        }

        internal void Close()
        {
            if (cameraData) cameraData.renderPostProcessing = previousPost;
            if (blur)
            {
                blur.enabled = false;
                foreach (var component in blur.profile.components) Object.Destroy(component);
                Object.Destroy(blur.profile);
                Object.Destroy(blur.gameObject);
            }
            if (restored && audio) audio.Recovery(false);
        }

        // Each column keeps the rhythm that was active when the sweep reached it.
        private float Trace(float time)
        {
            float t = time - restoredAt;
            if (!restored || t < 0) return Sample(time, false);
            if (t < .9f) return .91f * Mathf.Exp(-6 * t) * Mathf.Sin(94 * t) + .025f * Mathf.Sin(42 * t);
            return Sample(t - .9f, true) * Mathf.Lerp(.45f, 1, (t - .9f) / 1.6f);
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
            Fill(new Rect(-offset.x, -offset.y, width, height), new Color(.01f,.04f,.075f,.49f*Reveal), 0);
            offset.y += Lift;
            var rubber = new Color(.055f,.105f,.128f);
            var alloy = new Color(.76f,.79f,.76f);
            Fill(new Rect(145,145,1630,825),new Color(0,0,0,.4f),72);
            Fill(new Rect(690,75,540,136),rubber,56);
            Fill(new Rect(731,109,458,75),new Color(.18f,.245f,.25f),34);
            Fill(new Rect(147,122,1626,822),rubber,68);
            Fill(new Rect(158,130,1604,790),alloy,60);
            Fill(new Rect(165,135,1590,770),new Color(.91f,.9f,.84f),55);
            Fill(new Rect(190,158,1540,723),Ink,40);
            foreach (int x in new[]{182,1738})
            foreach (int y in new[]{160,870})
            {
                Fill(new Rect(x-10,y-10,20,20),rubber,10);
                Fill(new Rect(x-6,y-1,12,2),alloy);
            }
            Fill(new Rect(224,195,130,48),Gold,9);
            Text(new Rect(224,195,130,48),"AED",Ink,32);
            Text(new Rect(360,191,1200,52),"空间站医疗终端    /    紧急除颤",Theme.Paper,36);
            for (int i = 0; i < 5; i++)
                Fill(new Rect(1554+i*23,203,16,29),Reveal > .15f*i ? Mint : rubber,3);
            Fill(new Rect(216,304,1488,2),new Color(.32f,.52f,.53f));
            Fill(new Rect(1294,316,410,482),rubber,24);
            for (int i = 0; i < 2; i++)
                Fill(new Rect(1353,406+132*i,300,120),new Color(.025f,.055f,.07f),19);
            Fill(new Rect(1333,678,340,102),Color.black,23);
            float elapsed = Elapsed;
            string stage = Stable ? "生命体征恢复" : elapsed >= 1.5f ? "信号恢复中" :
                restored ? "重新采集" : submitted ? "等待响应" : "信号异常";
            Text(new Rect(460, 242, 1000, 45), restored ? "队友已恢复行动   /   " + stage :
                submitted ? "正在确认救援结果…" : "按住鼠标左键，将两片电极拖到太空服上对应的编号处", Mint);
            float now = Time.unscaledTime;
            var green = new Color(.33f, 1, .59f);
            var red = new Color(1, .42f, .37f);
            Fill(new Rect(214, 316, 462, 482), new Color(.018f, .06f, .09f), 24);
            Text(new Rect(228, 330, 205, 44), "ECG   /   模拟", green, 24);
            Text(new Rect(445, 330, 215, 44), stage, Stable ? green : restored ? Gold : red, 24);
            if (Event.current.type == EventType.Repaint)
            {
                var grid = new Color(.14f, .36f, .32f, .45f);
                for (int x = 235; x <= 655; x += 21) Fill(new Rect(x, 386, 1, 168), grid, 0);
                for (int y = 386; y <= 554; y += 21) Fill(new Rect(235, y, 420, 1), grid, 0);
                const int steps = 210;
                int tick = Mathf.FloorToInt(now * steps / 3f);
                int head = tick % steps;
                float last = 0;
                for (int i = 0; i < steps; i++)
                {
                    int age = (head - i + steps) % steps;
                    float y = 470 - 78 * Trace((tick - age) * 3f / steps);
                    if (i == 0 || age == steps - 1) last = y;
                    var trace = green;
                    trace.a = 1 - .91f * age / steps;
                    Fill(new Rect(235 + 2 * i, Mathf.Min(last, y), 3, Mathf.Abs(y - last) + 3), trace, 0);
                    if (i == head) Fill(new Rect(232 + 2 * i, y - 3, 9, 9), Color.white, 5);
                    last = y;
                }
            }
            void Metric(float x, float y, string label, string value, Color tint, float delay)
            {
                Text(new Rect(x, y, 208, 34), label, tint, 21);
                Text(new Rect(x, y + 32, 208, 54), elapsed >= delay ? value : "--", tint, 38);
            }
            int reading = Mathf.FloorToInt(elapsed);
            Metric(230, 570, "HR   /   bpm", $"{78 + reading % 3 - 1}", green, 1.5f);
            Metric(451, 570, "SpO2   /   %", Stable ? "97" : "95", Color.cyan, 2.3f);
            Metric(230, 675, "BP   /   mmHg", "116/76", Gold, 4.2f);
            Metric(451, 675, "RESP   /   rpm", Stable ? "16" : "17", Color.white, 3.1f);
            Fill(new Rect(697, 316, 576, 482), new Color(.09f,.17f,.23f), 24);
            var origin = offset;
            if (restored)
                offset.y += -10f * Mathf.Exp(-8 * elapsed) * Mathf.Sin(23 * elapsed)
                    + 3 * Mathf.Sin(1.7f * Mathf.Max(0, elapsed - 1.7f));
            var suit = new Color(.72f,.8f,.83f);
            Fill(new Rect(916, 330, 142, 132), suit, 60);
            Fill(new Rect(931, 355, 112, 73), Ink, 34);
            Fill(new Rect(947, 366, 68, 9), Mint);
            Fill(new Rect(784, 462, 404, 205), suit, 60);
            Fill(new Rect(846, 435, 280, 303), new Color(.91f,.94f,.96f), 38);
            Fill(new Rect(849, 712, 274, 27), Ink);
            Fill(new Rect(980, 451, 12, 260), suit);
            for (int i = 0; i < 2; i++)
            {
                var accent = i == 0 ? Gold : Mint;
                var slot = Socket(i);
                if (drag == i && slot.Contains(pointer))
                    Fill(new Rect(slot.x - 8, slot.y - 8, slot.width + 16, slot.height + 16), Color.white);
                Fill(slot, accent);
                if (!placed[i]) Fill(new Rect(slot.x + 5, slot.y + 5, 94, 88), Ink);
                Text(slot, placed[i] ? "已连接" : $"0{i+1}", placed[i] ? Ink : accent, 27);
                var suitOffset = offset;
                offset = origin;
                Fill(Pad(i), placed[i] || drag == i ? new Color(.12f,.21f,.27f) : accent);
                Text(Pad(i), placed[i] ? "已连接" : $"电极片   0{i+1}", placed[i] || drag == i ? Color.white : Ink);
                offset = suitOffset;
            }
            offset = origin;
            Text(new Rect(1314, 335, 380, 62), $"连接进度   {(placed[0]?1:0) + (placed[1]?1:0)} / 2", Color.white);
            bool enabled = restored || Ready && !submitted;
            var key = Confirm;
            if (pressing) key.y += 6;
            Fill(key, restored ? (pressing ? Color.white : Mint) : enabled ? (pressing ? Color.white : Gold) : new Color(.12f,.21f,.27f), 18);
            Text(key, restored ? "退出监护" : submitted ? "电击中…" : "确认电击", enabled ? Ink : suit);
            Text(new Rect(460, 792, 1000, 48), restored ? "监护中    ·    点击退出监护或按 Esc 返回" : submitted ? "正在确认救援结果…" :
                !Ready && Time.unscaledTime < missUntil ? "请对准相同编号再试" :
                Ready ? "连接完成，等待确认    ·    Esc 取消" : "等待电极片连接    ·    Esc 取消", Gold, 24);
            Text(new Rect(460, 832, 1000, 44), "游戏模拟  ·  非急救教学     /     对局计时和耗氧继续", suit, 22);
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
