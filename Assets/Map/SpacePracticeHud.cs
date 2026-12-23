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
            string brushPrompt = input.HeldItem is SpaceBrush brush && health > 0 ? brush.CleaningPrompt(player) : "";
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
            if (online && input.Rescue != null)
            {
                input.Rescue.Draw(width, height, centered);
                GUI.matrix = previousMatrix;
                return;
            }
            var outfit = player.GetComponent<NatureCalls.Player.PlayerAppearance>();
            if (health > 0 && outfit && needs && (outfit.PantsLowered || outfit.PantsAmount > 0 || needs.InsideCapsule()))
            {
                string hint = outfit.PantsLowered
                    ? outfit.PantsAmount < .95f ? "正在脱裤…" : "C 排便 · V 排尿 · 双键上滑提裤"
                    : outfit.PantsAmount > 0 ? "正在提裤…" : "按住鼠标左右键向下拖动脱裤";
                Box(new Rect(width * .5f - 300, height - 310, 600, 54), hint);
            }
            // Keep the shared objective map clear. The task list ends at y=224.
            const float left = 24, statusOffset = 216;
            Theme.Frame(new Rect(left, statusOffset + 24, 390, 216));
            GUI.Label(new Rect(left + 22, statusOffset + 35, 344, 36), $"空气  {air:0.0} / 100", label);
            string airStatus = leaking && polluted ? "漏气 / 污染" : leaking ? "漏气中" : polluted ? "受污染" : "正常";
            var airColor = leaking || polluted ? new Color(1f, .67f, .32f) : Theme.Accent;
            detail.normal.textColor = airColor;
            GUI.Label(new Rect(left + 230, statusOffset + 35, 142, 36), airStatus, detail);
            detail.normal.textColor = Theme.Accent;
            Bar(new Rect(left + 22, statusOffset + 77, 346, 13), air / SpacePracticeRound.MaximumAir, airColor);
            GUI.Label(new Rect(left + 22, statusOffset + 100, 346, 36), online || needs != null ? $"生命值  {health:0} / {SpacePracticeNeeds.MaximumHealth:0}" : "生命值  --", label);
            Bar(new Rect(left + 22, statusOffset + 145, 346, 13), health / SpacePracticeNeeds.MaximumHealth, new Color(1f, .48f, .42f));
            float bladder = Mathf.Clamp01((needs ? needs.Bladder : 0f) / Core.NeedsRules.UrgencyMax);
            var bladderColor = Color.Lerp(new Color(1f, .84f, .34f), new Color(1f, .46f, .16f),
                Mathf.InverseLerp(.8f, 1f, bladder));
            GUI.Label(new Rect(left + 22, statusOffset + 166, 208, 36),
                needs ? $"尿意  {Mathf.FloorToInt(bladder * 100)}%" : "尿意  --", label);
            detail.normal.textColor = bladderColor;
            int remaining = needs ? needs.UrineCountdown : 0;
            GUI.Label(new Rect(left + 216, statusOffset + 166, 160, 36),
                remaining > 0 ? $"失禁倒计时 {remaining}s" : "V 排尿", detail);
            detail.normal.textColor = Theme.Accent;
            Bar(new Rect(left + 22, statusOffset + 210, 346, 13), bladder, bladderColor);

            Theme.Frame(new Rect(left, statusOffset + 248, 390, 104));
            int jets = online ? shared.ThrustCount : round.ThrustCount;
            float rate = SpacePracticeRound.AirRate(online ? shared.PollutionWeight : round.Pollution,
                online ? (leaking ? 1 : 0) : round.LeakCount, jets);
            int count = online ? shared.SpacePollution : round.WastePieceCount;
            GUI.Label(new Rect(left + 18, statusOffset + 300, 362, 36), $"污染物 {count}  ·  耗气 {rate:0.00} / 秒", label);
            if (jets > 0) GUI.Label(new Rect(left + 251, statusOffset + 261, 122, 36), $"喷气 ×{jets}", detail);
            float stored = online ? shared.SpaceUrine : round.CollectedUrine;
            GUI.Label(new Rect(left + 22, statusOffset + 261, 226, 36), $"公共储尿量  {stored:0.0}", label);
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
                if (input.RescueTarget && !needs.Incapacitated)
                    Box(new Rect(width * .5f - 340, height * .5f + 54, 680, 56), input.RescueHint);
                else if (!string.IsNullOrEmpty(brushPrompt))
                    Box(new Rect(width * .5f - 340, height * .5f + 54, 680, 56), brushPrompt);
                if (health > 0 && !input.RescueTarget) DrawTools(input, width, height);
                GUI.matrix = previousMatrix;
                return;
            }
            int seconds = Mathf.CeilToInt(round.Remaining);
            var clockRect = new Rect(width * .5f - 220, 22, 440, 72);
            Theme.Frame(clockRect);
            GUI.Label(clockRect, round.Remaining > 0 ? $"{seconds / 60:00}:{seconds % 60:00}" : "时间到", clock);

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

            var rail = player.GetComponent<SpaceHandrailFlight>();
            bool holding = rail != null && rail.Holding;
            if (needs != null && needs.Incapacitated) { GUI.matrix = previousMatrix; return; }
            if (input.Focus is SpaceOxygenStation station && station.Confirming)
                Box(new Rect(width * .5f - 350, height * .5f + 130, 700, 65), $"尿量 {round.CollectedUrine:0.0}  ·  可制取空气 {round.AvailableOxygen:0.0}");
            if (round.OxygenProcessing)
                Box(new Rect(width * .5f - 260, height - 240, 520, 55), $"过滤并制氧中… {Mathf.CeilToInt(round.OxygenProcessRemaining)} 秒");
            if (!holding && !string.IsNullOrEmpty(brushPrompt))
                Box(new Rect(width * .5f - 330, height * .5f + 65, 660, 56), brushPrompt);
            else if (!holding && !string.IsNullOrEmpty(input.FocusPrompt))
            {
                string prompt = input.FocusPrompt;
                if (input.Focus is SpaceWallRepair && input.SpaceRepairProgress > 0) prompt += $"  {Mathf.RoundToInt(input.SpaceRepairProgress * 100)}%";
                Box(new Rect(width * .5f - 330, height * .5f + 65, 660, 56), prompt);
            }
            else if (!holding && !string.IsNullOrEmpty(input.FPrompt))
                Box(new Rect(width * .5f - 330, height * .5f + 65, 660, 56), input.FPrompt);
            if (holding)
            {
                Box(new Rect(width * .5f - 310, height - 160, 620, 56), "E 松手   ·   按住空格蓄力，松开发射");
                Bar(new Rect(width * .5f - 200, height - 92, 400, 20), rail.Charge);
            }
            else if (health > 0) DrawTools(input, width, height);
            GUI.matrix = previousMatrix;
        }

        private void DrawTools(PlayerInput input, float width, float height)
        {
            var left = input.ItemInHand(true);
            var right = input.ItemInHand(false);
            if (!left && !right) return;
            bool useLeft = input.ActiveHand == NatureCalls.Player.HandSide.Left;
            var active = useLeft ? left : right;
            string hand = useLeft ? "左手" : "右手";
            string hint = active is SpaceVacuum ? "长按 F 吸取 · " : active is SpaceBrush ? "长按 F 清理 · " : "";
            string action = input.Focus != null ? "E 交互" : !active ? "空手" :
                active is SpaceAED ? "E 放下 AED" : "E 放下 · 长按 E 投掷";
            Box(new Rect(width * .5f - 450, height - 157, 900, 54), input.SpaceThrowCharging
                ? "松开 E 投掷 · Esc 取消" : $"{hand} · Tab 换手 · {hint}{action}");
            if (input.SpaceThrowCharging) Bar(new Rect(width * .5f - 200, height - 92, 400, 20), input.SpaceThrowCharge);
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
                else Match.ReturnToDressingRoom(result.Message);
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
