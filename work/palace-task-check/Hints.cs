using NatureCalls.Facility;
using System.Collections.Generic;
using UnityEngine;

namespace NatureCalls.Tasks
{
    internal static class PalaceTaskHint
    {
        internal static bool Resolve(PalaceTaskManager manager, TaskDefinitionData task,
            PalaceTaskTool[] tools, Item active, Item other, out Vector3 point, out string action)
        {
            point = default;
            action = null;
            var steps = task.Steps;
            for (int i = 0; i < steps.Length; i++)
            {
                var step = steps[i];
                if (step.Kind == TaskStepKind.Wait) continue;
                var target = manager.GetObject(step.ObjectId);
                if (target is PalaceTaskMovable prop)
                {
                    if (prop.TryReadTaskField("InPlace", out var placed) && placed > 0) continue;
                    if (active != prop)
                        return Pickup(prop, prop.DisplayName, active, other, out point, out action);
                    point = prop.TargetPosition;
                    var forward = prop.TargetRotation * Vector3.forward;
                    var player = active.PickedUpBy.transform;
                    var stand = point - forward * prop.PlacementDistance;
                    stand.y = prop.FloorY;
                    if (Vector3.Distance(player.position, stand) > prop.PositionTolerance * .65f)
                    {
                        point = stand;
                        action = $"拿好{prop.DisplayName} · WASD 走到标记处";
                        return true;
                    }
                    var delta = Vector3.SignedAngle(player.forward, forward, Vector3.up);
                    action = Mathf.Abs(delta) > Mathf.Min(prop.RotationTolerance, 5f)
                        ? $"{prop.DisplayName} · {(delta > 0 ? "右" : "左")}转 {Mathf.Abs(delta):0}° 对齐"
                        : $"对准落点 · 按 F 放下{prop.DisplayName}";
                    return true;
                }
                if (target is not PalaceTaskObject fixture) continue;
                var rule = System.Array.Find(fixture.Rules, r => r.RuleId == step.RuleId);
                if (rule == null) continue;
                int prior = 0;
                for (int j = 0; j < i; j++)
                    if (steps[j].ObjectId == step.ObjectId && steps[j].RuleId == step.RuleId) prior++;
                if (fixture.Uses(rule) > prior) continue;
                point = fixture.transform.position;
                if (!fixture.RequirementsMet(rule.Requirements))
                {
                    if (i == 0 || steps[i - 1].Kind != TaskStepKind.Wait) continue;
                    action = "等待" + fixture.DisplayName + "就绪 · 随后按住 E";
                    return true;
                }
                if (string.IsNullOrEmpty(step.ToolId))
                {
                    if (active != null)
                    {
                        action = other == null ? "按 Tab 切到空手" : "移开准星 · 短按 E 放下手中物品";
                        return true;
                    }
                }
                else if (active is not PalaceTaskTool held || held.ToolId != step.ToolId)
                {
                    if (other is PalaceTaskTool spare && spare.ToolId == step.ToolId)
                    {
                        action = "按 Tab 切换到" + spare.DisplayName;
                        return true;
                    }
                    foreach (var tool in tools)
                        if (tool != null && tool.ToolId == step.ToolId && !tool.Installed && tool.OwnedBy(task.TaskId))
                            return Pickup(tool, tool.DisplayName, active, other, out point, out action);
                    continue;
                }
                action = fixture.DisplayName + " · 按住 E " + rule.Prompt;
                return true;
            }
            return false;
        }

        private static bool Pickup(Item item, string label, Item active, Item other,
            out Vector3 point, out string action)
        {
            point = item.transform.position;
            action = other == item ? "按 Tab 切换到" + label :
                active != null && other != null ? "移开准星 · 短按 E 腾出一只手" :
                "短按 E 拾取" + label;
            return true;
        }
    }
}
