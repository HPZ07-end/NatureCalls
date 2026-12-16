using NatureCalls.Facility;
using NatureCalls.UI;
using UnityEngine;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.Map
{
    /// <summary>Shared layout for local space-prototype status and interaction prompts.</summary>
    public sealed class SpacePracticeHud : MonoBehaviour
    {
        private Playground world;
        private SpacePracticeRound round;
        private SpaceWallDamagePreview wall;
        private GUIStyle label, centered, clock;

        private void Awake()
        {
            world = GetComponent<Playground>();
            round = GetComponent<SpacePracticeRound>();
            var marker = GameObject.Find("C high wall preview");
            wall = marker != null ? marker.GetComponent<SpaceWallDamagePreview>() : null;
        }

        private void OnGUI()
        {
            if (world == null || round == null || world.OfflinePlayer == null) return;
            var player = world.OfflinePlayer;
            var input = player.GetComponent<PlayerInput>();
            var needs = player.GetComponent<SpacePracticeNeeds>();
            if (input == null) return;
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
            float right = width - 415;
            GUI.Box(new Rect(right, 24, 390, 170), "");
            GUI.Label(new Rect(right + 18, 32, 350, 36), $"空气  {round.Air:0.0} / 100", label);
            GUI.Box(new Rect(right + 18, 75, 238, 20), "");
            var previousColor = GUI.color;
            GUI.color = round.LeakCount > 0 || round.WastePieceCount > 0 ? new Color(1f, .45f, .22f) : new Color(.38f, .8f, .95f);
            GUI.Box(new Rect(right + 18, 75, 238 * Mathf.Clamp01(round.Air / SpacePracticeRound.MaximumAir), 20), "");
            GUI.color = previousColor;
            string airStatus = round.LeakCount > 0 && round.WastePieceCount > 0 ? "漏气/污染" : round.LeakCount > 0 ? "漏气中" : round.WastePieceCount > 0 ? "受污染" : "正常";
            GUI.Label(new Rect(right + 265, 65, 110, 40), airStatus, label);
            GUI.Label(new Rect(right + 18, 101, 350, 36), needs != null ? $"生命值  {needs.Health:0} / {SpacePracticeNeeds.MaximumHealth:0}" : "生命值  --", label);
            GUI.Box(new Rect(right + 18, 144, 238, 20), "");
            if (needs != null)
            {
                GUI.color = new Color(.94f, .36f, .38f);
                GUI.Box(new Rect(right + 18, 144, 238 * Mathf.Clamp01(needs.Health / SpacePracticeNeeds.MaximumHealth), 20), "");
                GUI.color = previousColor;
            }
            GUI.Box(new Rect(right, 202, 390, 48), "");
            GUI.Label(new Rect(right + 18, 207, 355, 36), $"已收集尿量  {round.CollectedUrine:0.0}", label);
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
                Box(new Rect(width * .5f - 390, height - 160, 780, 56), input.SpaceThrowCharging ? "松开 R 投出" : "长按 F 吸取   ·   按 R 放下   ·   长按 R 投掷");
                if (input.SpaceThrowCharging) Bar(new Rect(width * .5f - 200, height - 92, 400, 20), input.SpaceThrowCharge);
            }
            else if (input.HeldItem is SpaceRepairItem)
            {
                Box(new Rect(width * .5f - 310, height - 160, 620, 56), input.SpaceThrowCharging ? "松开 R 投出" : "按 R 放下   ·   长按 R 蓄力投掷");
                if (input.SpaceThrowCharging) Bar(new Rect(width * .5f - 200, height - 92, 400, 20), input.SpaceThrowCharge);
            }
            else if (input.HeldItem != null)
                Box(new Rect(width * .5f - 260, height - 100, 520, 55), "手持：" + input.HeldItem.name);
            GUI.matrix = previousMatrix;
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
