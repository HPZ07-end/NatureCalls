using NatureCalls.Facility;
using NatureCalls.UI;
using NatureCalls.Network;
using UnityEngine;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.Map
{
    /// <summary>Space status for practice and network play. Practice-only controls stay local.</summary>
    public sealed class SpacePracticeHud : MonoBehaviour
    {
        private Playground world;
        private SpacePracticeRound round;
        private SpaceWallDamagePreview wall;
        private static HudTheme Theme => HudTheme.For("SpaceMapV2Prototype");
        private GUIStyle label, centered, clock, heading, standings, detail;

        private void Awake()
        {
            world = GetComponent<Playground>();
            if (!Core.RuntimeMode.Dedicated) gameObject.AddComponent<SpaceAudio>();
            round = GetComponent<SpacePracticeRound>();
            var marker = GameObject.Find("C high wall preview");
            wall = marker != null ? marker.GetComponent<SpaceWallDamagePreview>() : null;
        }

        // A single small atlas for the three animated instruments, independent of screen resolution.
        private const int Side = 88;
        private Texture2D gauges;
        private readonly Color32[] pixels = new Color32[3 * Side * Side];
        private float refresh, shownUrge = -1, previousHealth = -1, hurt, sway, beat;
        private Vector3 previousPosition;

        private void OnDestroy()
        {
            if (gauges) Destroy(gauges);
        }

        private void Instruments(Vector3 position, float air, float hp, float urge, bool producing, bool leaking)
        {
            float t = Time.unscaledTime;
            if (gauges && t < refresh) return;
            float dt = gauges ? Mathf.Clamp(t - refresh + .05f, 0, .1f) : 0;
            refresh = t + .05f;
            if (!gauges)
            {
                gauges = new Texture2D(3 * Side, Side, TextureFormat.RGBA32, false)
                    { wrapMode = TextureWrapMode.Clamp, name = "Space vitals" };
                shownUrge = urge;
            }
            if (previousHealth > hp) hurt = 1;
            previousHealth = hp;
            hurt = Mathf.Max(0, hurt - dt * 3);
            beat = Mathf.Repeat(beat + dt * (hp < .2f ? 1.5f : hp < .4f ? 1.1f : 1), 1);
            float pulse = hp <= 0 ? 0 : Mathf.Pow(Mathf.Max(0, Mathf.Cos(beat * 6.283f)), 8);
            sway = Mathf.Lerp(sway, Mathf.Clamp((position - previousPosition).magnitude * 4, 0, 1), dt * 6);
            previousPosition = position;
            shownUrge = Mathf.MoveTowards(shownUrge, urge, dt * 1.5f);
            var gas = air < .15f ? new Color(1,.26f,.18f) : air < .3f ? new Color(1,.62f,.12f) : new Color(.18f,.86f,1);
            var steel = new Color(.7f,.81f,.83f);
            var red = Color.Lerp(new Color(.44f,.49f,.52f), new Color(1,.19f,.31f), Mathf.Sqrt(hp));
            float size = .72f + .28f * shownUrge;
            for (int i = 0; i < Side; i++)
            for (int j = 0; j < Side; j++)
            {
                int index = j * Side * 3 + i;
                float x = (i + .5f) * 2 / Side - 1, y = (j + .5f) * 2 / Side - 1;
                float u = Mathf.Abs(x);
                float light = .89f - .18f*x + .14f*y;
                Color c = Color.clear;
                float shell = x*x + Mathf.Pow(Mathf.Max(0, Mathf.Abs(y+.1f)-.45f), 2);
                if (shell < .19f) c = steel * light;
                if (shell < .123f)
                {
                    c = y < -.89f + 1.59f * air ? gas : new Color(.12f,.24f,.3f);
                    if (air > 0 && y < -.89f + 1.59f * air)
                    {
                        float step = Mathf.Repeat(y - t * (producing ? 1.6f : leaking ? 1 : .35f), .43f);
                        float dx = x - .17f * Mathf.Sin(14 * (y-step));
                        if (dx*dx + step*step < .004f) c = Color.white;
                    }
                    if (x < -.21f || x > .17f && Mathf.Repeat(y+.6f,.24f)<.032f) c = Color.Lerp(c,Color.white,.45f);
                }
                if (u < .16f && y > .72f && y < .92f || u < .26f && y > .84f && y < .94f) c = steel;
                pixels[index] = c;

                float scale = .8f + pulse*.085f - hurt*.13f;
                float a = x/scale, b = (y+.09f)/scale;
                float h = a*a+b*b- .86f;
                bool inside = h*h*h < a*a*b*b*b;
                c = inside ? red * (light - .28f*(a*a+b*b) + .2f) : Color.clear;
                if (inside && (x+.38f)*(x+.38f) + 3*(y-.53f)*(y-.53f)<.017f) c = Color.Lerp(c, Color.white,.75f);
                if (inside) c.a = 1;
                pixels[index+Side] = c;

                float r = x*x/(size*size) + Mathf.Pow((y-.08f)/(.78f*size),2);
                c = Color.clear;
                if (u < .11f && y < 0 && y > -.91f || y > .3f && y < .9f && Mathf.Abs(u - .73f*y) < .06f)
                    c = new Color(1,.56f,.62f);
                if (r < .79f)
                {
                    float level = .08f + size*(1.32f*shownUrge-.66f + sway*.085f*Mathf.Sin(5*x+7*t));
                    c = r > .63f ? new Color(1,.52f,.6f) : y < level ? new Color(1,.78f,.12f) : new Color(.93f,.66f,.72f,.72f);
                    if (r < .63f && Mathf.Abs(y-level)<.027f && shownUrge > 0) c = new Color(1,.95f,.6f);
                    if (x < -.2f && y > .22f && r > .36f && r < .47f) c = Color.white;
                    c *= light;
                }
                pixels[index+2*Side] = c;
            }
            gauges.SetPixels32(pixels);
            gauges.Apply(false);
        }

        private void Dial(Rect rect, int index) =>
            GUI.DrawTextureWithTexCoords(rect, gauges, new Rect(index/3f,0,1f/3,1));

        private void OnGUI()
        {
            if (world == null || Hud.ControlsOpen) return;
            bool online = Match.Mode == MatchMode.Networked;
            if (online ? !LobbyRoom.Current || !world.Camera : !round) return;
            var player = online ? world.Camera.Target : world.OfflinePlayer;
            if (!player) return;
            var input = player.GetComponent<PlayerInput>();
            var needs = player.GetComponent<SpacePracticeNeeds>();
            if (input == null) return;
            var sync = online ? player.GetComponent<NeedsSync>() : null;
            if (online && (!sync || !sync.IsOwner)) return;
            float health = online ? sync.SpaceHealth : needs != null ? needs.Health : 0;
            float air = online ? LobbyRoom.Current.SpaceAir : round.Air;
            var shared = online ? Facilities.Current : null;
            if (online && !shared) return;
            bool leaking = online ? shared.LeakingWall != null : round.LeakCount > 0;
            bool polluted = online ? shared.PollutionWeight > 0 : round.Pollution > 0;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { fontSize = 27, alignment = TextAnchor.MiddleLeft, wordWrap = true };
                centered = new GUIStyle(GUI.skin.label) { richText = true, fontSize = 27, alignment = TextAnchor.MiddleCenter, wordWrap = true };
                clock = new GUIStyle(GUI.skin.label) { fontSize = 42, alignment = TextAnchor.MiddleCenter };
                if (HandwritingFont.Shared != null) { label.font = HandwritingFont.Shared; centered.font = HandwritingFont.Shared; clock.font = HandwritingFont.Shared; }
                label.normal.textColor = centered.normal.textColor = clock.normal.textColor = Theme.Paper;
                heading = new GUIStyle(clock) { fontSize = 54, fontStyle = FontStyle.Bold };
                standings = new GUIStyle(centered) { fontSize = 34, wordWrap = false };
                detail = new GUIStyle(centered) { fontSize = 24 };
                detail.normal.textColor = Theme.Accent;
            }
            var previousMatrix = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
            if (scale <= 0) return;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float width = Screen.width / scale, height = Screen.height / scale;
            var result = online ? shared.Result : round.Result;
            if (result.Ended)
            {
                DrawResult(result, width, height, online ? shared.ReturnIn : result.ReturnAt - Time.unscaledTimeAsDouble);
                GUI.matrix = previousMatrix;
                return;
            }
            if ((online || Archive.TutorialJourney.Playing) && input.Rescue != null)
            {
                input.Rescue.Draw(width, height, centered);
                GUI.matrix = previousMatrix;
                return;
            }
            var clockRect = new Rect(width * .5f - 140, 22, 280, 80);
            Theme.Frame(clockRect);
            GUI.Label(clockRect, Core.RoundClock.Format(online ? LobbyRoom.Current.RoundRemaining : round.Remaining), clock);
            // Leave room for the exit button and expanded objective list.
            const float left = 24, statusOffset = 286;
            Theme.Frame(new Rect(left, statusOffset + 24, 390, 216));
            float bladder = Mathf.Clamp01((needs ? needs.Bladder : 0f) / Core.NeedsRules.UrgencyMax);
            bool producing = online ? shared.SpaceProcessing > 0 : round.OxygenProcessing;
            Instruments(player.transform.position, air / SpacePracticeRound.MaximumAir,
                Mathf.Clamp01(health / SpacePracticeNeeds.MaximumHealth), bladder, producing, leaking);
            Dial(new Rect(left+8,statusOffset+34,92,92),0);
            Dial(new Rect(left+12,statusOffset+137,84,84),1);
            GUI.Label(new Rect(left+104,statusOffset+41,265,36), $"空气   {air:0.0}%", label);
            string state = leaking ? (polluted ? "漏气 / 污染" : "漏气") : polluted ? "污染" : producing ? "制氧中" : "正常";
            detail.normal.textColor = air < SpaceAudio.CriticalAir ? new Color(1,.35f,.25f) :
                air < SpaceAudio.AirWarning || polluted || leaking ? new Color(1,.69f,.32f) : Theme.Accent;
            GUI.Label(new Rect(left+90,statusOffset+80,274,34),
                (air < SpaceAudio.CriticalAir ? "危急 · " : air < SpaceAudio.AirWarning ? "偏低 · " : "") + state, detail);
            detail.normal.textColor = Theme.Accent;
            GUI.Label(new Rect(left+104,statusOffset+145,265,40), $"生命   {health:0} / 100", label);
            GUI.Label(new Rect(left+90,statusOffset+184,274,34),
                health <= 0 ? "等待救援" : health < 20 ? "危急" : health < 40 ? "虚弱" : "稳定", detail);
            float mid = height*.5f + 264;
            float right = width-111;
            int remaining = needs ? needs.UrineCountdown : 0;
            float jitter = bladder > .9f ? 3*Mathf.Sin(Time.unscaledTime*30) : 0;
            Dial(new Rect(right-64+jitter,mid,128,128),2);
            Theme.Frame(new Rect(right-106,mid+130,206,88));
            detail.normal.textColor = remaining > 0 ? new Color(1,.46f,.23f) : new Color(1,.83f,.4f);
            GUI.Label(new Rect(right-104,mid+137,202,34), $"尿意  {Mathf.FloorToInt(bladder*100)}%", detail);
            GUI.Label(new Rect(right-104,mid+172,202,34), remaining > 0 ? $"失禁倒计时 {remaining}s" :
                needs && needs.Bladder < SpacePracticeNeeds.MinimumUrine ? "满 30 可排尿" : "V 排尿", detail);
            detail.normal.textColor = Theme.Accent;

            Theme.Frame(new Rect(left, statusOffset + 248, 390, 104));
            int jets = online ? shared.ThrustCount : round.ThrustCount;
            var grid = online ? shared.Power : round.Power;
            float weight = online ? shared.PollutionWeight : round.Pollution;
            float raw = weight * SpacePracticeRound.WasteAirPerSecond;
            float rate = SpacePracticeRound.AirRate(grid.Filter(weight),
                online ? (leaking ? 1 : 0) : round.LeakCount, jets);
            int count = online ? shared.SpacePollution : round.WastePieceCount;
            GUI.Label(new Rect(left + 18, statusOffset + 300, 362, 36), $"污染物 {count}  ·  耗气 {rate:0.00} / 秒", label);
            if (jets > 0) GUI.Label(new Rect(left + 251, statusOffset + 261, 122, 36), $"喷气 ×{jets}", detail);
            float stored = online ? shared.SpaceUrine : round.CollectedUrine;
            GUI.Label(new Rect(left + 22, statusOffset + 261, 226, 36), $"公共储尿量  {stored:0.0}", label);
            bool purifying = grid.On(SpaceDevice.Purifier);
            if (purifying)
                Box(new Rect(left, statusOffset + 428, 390, 52), $"净化中 · 每秒节省 {raw * .5f:0.000}");
            if (input.Focus is SpacePowerSwitch or SpacePowerConsole)
                Box(new Rect(width * .5f - 215, height * .5f + 82, 430, 56), input.FocusPrompt);
            else if (input.Focus is SpaceOxygenStation unpowered && !unpowered.Powered)
                Box(new Rect(width * .5f - 325, height * .5f + 82, 650, 56), "制氧机断电 · 前往 B 舱驾驶台");
            var maneuver = online && !shared.HasSpacePower ? default : SpaceManeuver.At(online ? LobbyRoom.Current.RoundRemaining : round.Remaining);
            if (maneuver.Seconds > 0 && health > 0)
                Box(new Rect(width * .5f - 455, 304, 910, 56), maneuver.Message(needs && needs.Secured));
            if (online)
            {
                if (needs != null && needs.Incapacitated)
                    Box(new Rect(width * .5f - 330, height * .5f - 135, 660, 65), "呼吸心跳停止，等待队友救援");
                else if (needs != null && needs.NoticeVisible)
                    Box(new Rect(width * .5f - 340, 170, 680, 54), needs.Notice);
                if (shared.SpaceProcessing > 0)
                    Box(new Rect(width * .5f - 260, 112, 520, 54), $"过滤并制氧中… {Mathf.CeilToInt(shared.SpaceProcessing)} 秒");
                else if (input.Focus is SpaceOxygenStation device && device.Confirming)
                    Box(new Rect(width * .5f - 300, 112, 600, 54), $"可制取空气  {shared.SpaceUrine * SpacePracticeRound.AirPerUrine:0.0}");
                var warning = shared.EventText(player);
                if (!string.IsNullOrEmpty(warning)) Box(new Rect(width * .5f - 470, 236, 940, 60), warning);
                if (shared.LeakingWall is SpaceWallRepair breach)
                {
                    var task = breach.PlateAligned ? $"钢板已安装　维修 {breach.Progress:P0}" : "需要钢板";
                    Box(new Rect(left, statusOffset + 360, 390, 56), $"{breach.name[0]} 舱漏气 · {task}");
                }
                if (health > 0) DrawTools(input, width, height);
                GUI.matrix = previousMatrix;
                return;
            }


            if (needs != null && needs.Incapacitated)
            {
                Box(new Rect(width * .5f - 330, height * .5f - 135, 660, 65), "呼吸心跳停止，等待队友救援");
            }

            if (wall != null && !string.IsNullOrEmpty(wall.Notice)) Box(new Rect(width * .5f - 340, 108, 680, 54), wall.Notice);
            if (needs != null && needs.NoticeVisible) Box(new Rect(width * .5f - 340, 170, 680, 54), needs.Notice);
            if (round.Meteor == SpacePracticeRound.MeteorStage.Warning)
                Box(new Rect(width * .5f - 450, 230, 900, 64), $"陨石即将撞击！前往 B 舱屏蔽舱并关门  {Mathf.CeilToInt(round.MeteorRemaining)} 秒");
            else if (round.Meteor == SpacePracticeRound.MeteorStage.Impact)
                Box(new Rect(width * .5f - 390, 230, 780, 64), $"陨石撞击中  {Mathf.CeilToInt(round.MeteorRemaining)} 秒  ·  {(round.IsSheltered(player) ? "屏蔽舱内安全" : "请进入屏蔽舱并关门")}");
            else if (round.MeteorResultUntil > Time.unscaledTime && !string.IsNullOrEmpty(round.MeteorResult))
                Box(new Rect(width * .5f - 390, 230, 780, 64), round.MeteorResult);
            else if (round.Radiation == SpacePracticeRound.RadiationStage.Warning)
                Box(new Rect(width * .5f - 450, 230, 900, 64), $"辐射风暴即将来袭！前往 B 舱屏蔽舱并关门  {Mathf.CeilToInt(round.RadiationRemaining)} 秒");
            else if (round.Radiation == SpacePracticeRound.RadiationStage.Storm)
                Box(new Rect(width * .5f - 390, 230, 780, 64), $"辐射风暴中  {Mathf.CeilToInt(round.RadiationRemaining)} 秒  ·  {(round.IsSheltered(player) ? "屏蔽舱内安全" : "请进入屏蔽舱并关门")}");
            else if (round.RadiationClearedUntil > Time.unscaledTime)
                Box(new Rect(width * .5f - 260, 230, 520, 64), "辐射风暴已结束");

            if (needs != null && needs.Incapacitated) { GUI.matrix = previousMatrix; return; }
            if (input.Focus is SpaceOxygenStation station && station.Confirming)
                Box(new Rect(width * .5f - 350, height * .5f + 130, 700, 65), $"尿量 {round.CollectedUrine:0.0}  ·  可制取空气 {round.AvailableOxygen:0.0}");
            if (round.OxygenProcessing)
                Box(new Rect(width * .5f - 260, height - HandBarTop - 155, 520, 55), $"过滤并制氧中… {Mathf.CeilToInt(round.OxygenProcessRemaining)} 秒");
            if (health > 0) DrawTools(input, width, height);
            GUI.matrix = previousMatrix;
        }

        // IMGUI fits the shorter axis, while the hand canvas matches both axes.
        private static float HandBarTop => HandBar.Top * HandBar.ScreenScale / GUI.matrix.m11;

        private void DrawTools(PlayerInput input, float width, float height)
        {
            // One contextual status above the shared hand icons, never a second item prompt.
            var rail = input.GetComponent<SpaceHandrailFlight>();
            string status = null;
            if (input.SpaceThrowCharging)
                Bar(new Rect(width * .5f - 200, height - HandBarTop - 34, 400, 20), input.SpaceThrowCharge);
            else if (rail && rail.Holding)
            {
                status = "Space 蓄力   ·   E 松手";
                Bar(new Rect(width * .5f - 200, height - HandBarTop - 34, 400, 20), rail.Charge);
            }
            else if (input.RescueTarget) status = input.RescueHint;
            else if (input.Focus is CabinDoorTransit) status = input.FocusPrompt.Replace("E  ", "");
            else if (input.Focus is SpaceOxygenStation device && device.Confirming) status = "再次按 E 确认制氧";
            else if (input.Focus is SpaceWallRepair wall && !input.AimUsable)
                status = wall.PlateAligned ? "需要锤子" : "需要钢板";
            else if (input.HeldItem is SpaceBrush brush)
                status = brush.CleaningPrompt(input.GetComponent<NatureCalls.Player.Movement>()).Replace(" · F 清理", "");
            else if (input.GetComponent<SpacePracticeNeeds>() is { } needs && needs.InsideCapsule())
                status = "C 排便   ·   V 排尿";
            if (!string.IsNullOrEmpty(status))
                GUI.Label(new Rect(width * .5f - 330, height - HandBarTop - 90, 660, 42), status, centered);
        }

        private bool returning;
        private void DrawResult(SpaceResult result, float width, float height, double seconds)
        {
            bool survived = result.Outcome == SpaceOutcome.Survived;
            var room = Match.Mode == MatchMode.Networked ? LobbyRoom.Current : null;
            string titleText = !room ? "单人练习" : "等待排名";
            if (room && room.Results.Count > 0)
            {
                titleText = "本局结束";
                for (int i = 0; i < room.Results.Count && room.Results[i].Tiles == room.Results[0].Tiles; i++)
                    if (room.Results[i].Author.Id == room.LocalClientId)
                        titleText = room.Results.Count > 1 && room.Results[1].Tiles == room.Results[0].Tiles ? "你并列第一" : "你获胜了";
            }
            float x = (width - 900) * .5f, y = (height - 690) * .5f;
            void Line(float top, float h, string text, GUIStyle style) =>
                GUI.Label(new Rect(x + 32, y + top, 836, h), text, style);
            GUI.DrawTexture(new Rect(0, 0, width, height), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, true, 0, new Color(.015f, .025f, .04f, .91f), 0, 0);
            Theme.Frame(new Rect(x, y, 900, 690));
            var list = Archive.ArchiveTracker.Current?.Discoveries;
            if (!string.IsNullOrEmpty(list)) Line(-84, 80, "本局新发现   /   " + list, detail);
            Line(24, 42, "空间站   ·   " + titleText, detail);
            Line(68, 78, "个人剩余面积排名", heading);
            GUI.DrawTexture(new Rect(x + 62, y + 161, 776, 238), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, true, 0, new Color(0, 0, 0, .22f), 0, 9);
            string rows = room ? Standings.Summary(showColors: true) : $"1  你   {round.FinalArea:0.0000} m²";
            Line(168, 224, rows, standings);
            detail.normal.textColor = survived ? Theme.Accent : new Color(1f, .67f, .32f);
            Line(410, 48, survived ? result.Reason : "任务失败 · " + result.Reason, detail);
            detail.normal.textColor = Theme.Accent;
            void Stat(int index, string title, string value)
            {
                float left = x + 45 + index * 270;
                GUI.Label(new Rect(left, y + 470, 270, 40), title, detail);
                GUI.Label(new Rect(left, y + 510, 270, 62), value, clock);
            }
            Stat(0, "坚持时间", Core.RoundClock.Format(Mathf.FloorToInt(result.Elapsed)));
            Stat(1, "剩余空气", $"{result.Air:0.0}%");
            Stat(2, "可行动人数", $"{result.Active} / {result.Total}");
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            var back = new Rect(x + 70, y + 594, 760, 66);
            bool clicked = GUI.Button(back, "");
            GUI.Label(back, $"Enter 返回准备房 · {System.Math.Max(0, System.Math.Ceiling(seconds))} 秒后自动返回", centered);
            if (!returning && (clicked || UnityEngine.InputSystem.Keyboard.current?.enterKey.wasPressedThisFrame == true))
            {
                returning = true;
                if (Match.Mode == MatchMode.Networked) LobbyRoom.Current.ReturnFromSpaceRpc();
                else Match.ReturnToDressingRoom();
            }
        }

        private void Box(Rect rect, string text)
        {
            var content = new GUIContent(text);
            rect.height = Mathf.Max(rect.height, centered.CalcHeight(content, rect.width - 40) + 16);
            Theme.Frame(rect);
            rect.xMin += 20;
            rect.xMax -= 20;
            GUI.Label(rect, content, centered);
        }

        private static void Bar(Rect rect, float amount, Color? color = null)
        {
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(1, 1, 1, .15f), 0, 6);
            rect.width *= Mathf.Clamp01(amount);
            if (rect.width > 0)
                GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color ?? Theme.Accent, 0, 6);
        }
    }
}
