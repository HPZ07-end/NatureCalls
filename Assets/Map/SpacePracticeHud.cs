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
        private GUIStyle label, centered, clock;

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
            if (world == null) return;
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
            bool polluted = online ? shared.SpacePollution > 0 : round.WastePieceCount > 0;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { fontSize = 27, alignment = TextAnchor.MiddleLeft, wordWrap = true };
                centered = new GUIStyle(GUI.skin.label) { fontSize = 27, alignment = TextAnchor.MiddleCenter, wordWrap = true };
                clock = new GUIStyle(GUI.skin.label) { fontSize = 42, alignment = TextAnchor.MiddleCenter };
                if (HandwritingFont.Shared != null) { label.font = HandwritingFont.Shared; centered.font = HandwritingFont.Shared; clock.font = HandwritingFont.Shared; }
                label.normal.textColor = centered.normal.textColor = clock.normal.textColor = Color.white;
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
            float right = 24;
            GUI.BeginGroup(new Rect(0, 228, 420, 202));
            GUI.Box(new Rect(right, 24, 390, 170), "");
            GUI.Label(new Rect(right + 18, 32, 350, 36), $"空气  {air:0.0} / 100", label);
            GUI.Box(new Rect(right + 18, 75, 238, 20), "");
            var previousColor = GUI.color;
            GUI.color = leaking || polluted ? new Color(1f, .45f, .22f) : new Color(.38f, .8f, .95f);
            GUI.Box(new Rect(right + 18, 75, 238 * Mathf.Clamp01(air / SpacePracticeRound.MaximumAir), 20), "");
            GUI.color = previousColor;
            string airStatus = leaking && polluted ? "漏气/污染" : leaking ? "漏气中" : polluted ? "受污染" : "正常";
            GUI.Label(new Rect(right + 265, 65, 110, 40), airStatus, label);
            GUI.Label(new Rect(right + 18, 101, 350, 36), online || needs != null ? $"生命值  {health:0} / {SpacePracticeNeeds.MaximumHealth:0}" : "生命值  --", label);
            GUI.Box(new Rect(right + 18, 144, 238, 20), "");
            if (online || needs != null)
            {
                GUI.color = new Color(.94f, .36f, .38f);
                GUI.Box(new Rect(right + 18, 144, 238 * Mathf.Clamp01(health / SpacePracticeNeeds.MaximumHealth), 20), "");
                GUI.color = previousColor;
            }
            GUI.EndGroup();
            right = width - 415;
            if (online)
            {
                if (needs != null && needs.Incapacitated)
                    Box(new Rect(width * .5f - 330, height * .5f - 135, 660, 65), "呼吸心跳停止，等待队友救援");
                else if (needs != null && needs.NoticeVisible)
                    Box(new Rect(width * .5f - 340, 170, 680, 54), needs.Notice);
                GUI.Box(new Rect(right, 202, 390, 92), "");
                GUI.Label(new Rect(right + 18, 207, 362, 36), $"V 尿量 {needs?.Bladder ?? 0:0}  ·  已收集 {shared.SpaceUrine:0.0}", label);
                float rate = SpacePracticeRound.BaseAirPerSecond + (leaking ? SpacePracticeRound.LeakAirPerSecond : 0) + shared.SpacePollution * SpacePracticeRound.WasteAirPerSecond;
                GUI.Label(new Rect(right + 18, 248, 362, 36), $"污染物 {shared.SpacePollution}  ·  耗气 {rate:0.0} / 秒", label);
                if (shared.SpaceProcessing > 0)
                    Box(new Rect(width * .5f - 260, 112, 520, 54), $"过滤并制氧中… {Mathf.CeilToInt(shared.SpaceProcessing)} 秒");
                else if (input.Focus is SpaceOxygenStation device && device.Confirming)
                    Box(new Rect(width * .5f - 300, 112, 600, 54), $"可制取空气  {shared.SpaceUrine * SpacePracticeRound.AirPerUrine:0.0}");
                var warning = shared.EventText(player);
                if (!string.IsNullOrEmpty(warning)) Box(new Rect(width * .5f - 470, 236, 940, 60), warning);
                if (shared.LeakingWall is SpaceWallRepair breach)
                {
                    var task = breach.PlateAligned ? $"钢板已安装　维修 {breach.Progress:P0}" : "需要钢板";
                    Box(new Rect(24, 490, 390, 56), $"{breach.name[0]} 舱漏气 · {task}");
                }
                if (input.RescueTarget && !needs.Incapacitated)
                    Box(new Rect(width * .5f - 340, height * .5f + 54, 680, 56), input.RescueHint);
                if (input.HeldItem is SpaceAED)
                    Box(new Rect(width * .5f - 350, height - 155, 700, 54), "携带 AED   ·   按 E 放下");
                else if (input.HeldItem is SpaceRepairItem tool)
                {
                    string hint = tool is SpaceVacuum ? "长按 F 吸取   ·   " : "";
                    Box(new Rect(width * .5f - 350, height - 155, 700, 54),
                        input.SpaceThrowCharging ? "松开 E 投掷" : hint + "按 E 放下   ·   长按 E 蓄力投掷");
                    if (input.SpaceThrowCharging) Bar(new Rect(width * .5f - 200, height - 92, 400, 20), input.SpaceThrowCharge);
                }
                GUI.matrix = previousMatrix;
                return;
            }
            GUI.Box(new Rect(right, 202, 390, 48), "");
            GUI.Label(new Rect(right + 18, 207, 355, 36), $"V 尿量 {needs?.Bladder ?? 0:0}  ·  已收集 {round.CollectedUrine:0.0}", label);
            int seconds = Mathf.CeilToInt(round.Remaining);
            var clockRect = new Rect(width * .5f - 220, 22, 440, 72);
            GUI.Box(clockRect, "");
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
            if (!holding && !string.IsNullOrEmpty(input.FocusPrompt))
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
            else if (input.HeldItem is SpaceVacuum)
            {
                Box(new Rect(width * .5f - 390, height - 160, 780, 56), input.SpaceThrowCharging ? "松开 E 投出" : "长按 F 吸取   ·   按 E 放下   ·   长按 E 投掷");
                if (input.SpaceThrowCharging) Bar(new Rect(width * .5f - 200, height - 92, 400, 20), input.SpaceThrowCharge);
            }
            else if (input.HeldItem is SpaceRepairItem)
            {
                Box(new Rect(width * .5f - 310, height - 160, 620, 56), input.SpaceThrowCharging ? "松开 E 投出" : "按 E 放下   ·   长按 E 蓄力投掷");
                if (input.SpaceThrowCharging) Bar(new Rect(width * .5f - 200, height - 92, 400, 20), input.SpaceThrowCharge);
            }
            else if (input.HeldItem != null)
                Box(new Rect(width * .5f - 260, height - 100, 520, 55), "手持：" + input.HeldItem.name);
            GUI.matrix = previousMatrix;
        }

        private bool returning;
        private void DrawResult(SpaceResult result, float width, float height, double seconds)
        {
            bool won = result.Outcome == SpaceOutcome.Survived;
            var accent = won ? new Color(.28f, .92f, .8f) : new Color(1f, .48f, .34f);
            float x = width / 2 - 460, y = height / 2 - 245;
            void Fill(Rect rect, Color color) =>
                GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, 16);
            Fill(new Rect(-20, -20, width + 40, height + 40), new Color(.01f, .03f, .06f, .78f));
            Fill(new Rect(x, y, 920, 490), new Color(.045f, .095f, .14f));
            GUI.Label(new Rect(x, y + 25, 920, 40), "SPACE   /   任务报告", centered);
            var color = clock.normal.textColor;
            clock.normal.textColor = accent;
            GUI.Label(new Rect(x, y + 80, 920, 65), won ? "团队胜利" : "团队失败", clock);
            clock.normal.textColor = color;
            GUI.Label(new Rect(x, y + 150, 920, 56), result.Reason, centered);
            void Stat(int index, string title, string value)
            {
                float left = x + 40 + index * 285;
                Fill(new Rect(left, y + 238, 270, 130), new Color(.09f, .17f, .23f));
                GUI.Label(new Rect(left, y + 250, 270, 42), title, centered);
                GUI.Label(new Rect(left, y + 290, 270, 65), value, clock);
            }
            Stat(0, "坚持时间", Core.RoundClock.Format(Mathf.FloorToInt(result.Elapsed)));
            Stat(1, "剩余空气", $"{result.Air:0.0}%");
            Stat(2, "可行动人数", $"{result.Active} / {result.Total}");
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            var back = new Rect(x + 180, y + 395, 560, 56);
            bool clicked = GUI.Button(back, "");
            GUI.Label(back, $"Enter 返回准备房 · {System.Math.Max(0, System.Math.Ceiling(seconds))} 秒后自动返回", centered);
            if (!returning && (clicked || UnityEngine.InputSystem.Keyboard.current?.enterKey.wasPressedThisFrame == true))
            {
                returning = true;
                if (Match.Mode == MatchMode.Networked) LobbyRoom.Current.ReturnFromSpaceRpc();
                else Match.ReturnToDressingRoom(result.Message);
            }
        }

        private void Box(Rect rect, string text) { GUI.Box(rect, ""); GUI.Label(rect, text, centered); }
        private static void Bar(Rect rect, float amount)
        {
            GUI.Box(rect, "");
            var color = GUI.color; GUI.color = new Color(.4f, .8f, .95f);
            GUI.Box(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(amount), rect.height), ""); GUI.color = color;
        }
    }
}
