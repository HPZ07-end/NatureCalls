using System;
using System.Collections.Generic;
using NatureCalls.Facility;
using UnityEngine;

namespace NatureCalls.Tasks
{
    [Serializable]
    public sealed class TaskVisual
    {
        public GameObject Target;
        public string Field;
        public bool VisibleWhenAbove = true;
        public float Threshold;
    }

    /// <summary>
    /// Reusable stateful task station object. Every change happens through a configured player rule;
    /// task completion is only read from the resulting field values.
    /// </summary>
    public sealed class PalaceTaskObject : InteractableComponent, IPalaceTaskObject, IHoldInteractable
    {
        public string ObjectId;
        public string DisplayName;
        public string[] OwnerTaskIds = Array.Empty<string>();
        [Min(0)] public float InteractionDistance = 2.1f;
        [Min(.05f)] public float HoldDuration = .45f;
        public TaskField[] Fields = Array.Empty<TaskField>();
        public TaskRule[] Rules = Array.Empty<TaskRule>();
        public TaskAutoChange[] AutoChanges = Array.Empty<TaskAutoChange>();
        public TaskVisual[] Visuals = Array.Empty<TaskVisual>();

        private Dictionary<string, float> values = new Dictionary<string, float>();
        private Dictionary<string, TaskField> bounds = new Dictionary<string, TaskField>();
        private bool initialized;

        public string ObjectIdValue => ObjectId;
        string IPalaceTaskObject.ObjectId => ObjectId;
        public float HoldSeconds => HoldDuration;

        protected override void OnEnable()
        {
            base.OnEnable();
            EnsureInitialized();
            RefreshVisuals();
        }

        private void Awake() => EnsureInitialized();

        private void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;
            values.Clear();
            bounds.Clear();
            if (Fields != null)
            {
                foreach (var field in Fields)
                {
                    if (field == null || string.IsNullOrEmpty(field.Name)) continue;
                    values[field.Name] = field.Initial;
                    bounds[field.Name] = field;
                }
            }
        }

        public bool TryReadTaskField(string field, out float value)
        {
            EnsureInitialized();
            return values.TryGetValue(field, out value);
        }

        public float Value(string field)
        {
            return TryReadTaskField(field, out var value) ? value : 0f;
        }

        public void ResetTaskState()
        {
            EnsureInitialized();
            values.Clear();
            if (Fields != null)
                foreach (var field in Fields)
                    if (field != null && !string.IsNullOrEmpty(field.Name)) values[field.Name] = field.Initial;
            RefreshVisuals();
        }

        public bool OwnedBy(string taskId)
        {
            if (OwnerTaskIds == null) return false;
            for (int i = 0; i < OwnerTaskIds.Length; i++)
                if (OwnerTaskIds[i] == taskId) return true;
            return false;
        }

        public override bool CanInteract(InteractionContext context)
        {
            return context.Player != null && !context.Busy && InReach(context);
        }

        private bool InReach(InteractionContext context)
        {
            if (context.Player == null) return false;
            var origin = context.Player.ViewOrigin;
            var shape = GetComponent<Collider>();
            var point = shape != null ? shape.ClosestPoint(origin) : transform.position;
            return Vector3.Distance(origin, point) <= InteractionDistance;
        }

        private static string ToolLabel(string tool)
        {
            if (string.IsNullOrEmpty(tool) || tool == "hand") return "空手";
            if (tool == "*") return "手持物品";
            return tool;
        }

        private static bool ToolMatches(TaskRule rule, Item held)
        {
            var required = string.IsNullOrEmpty(rule.RequiredToolId) ? "hand" : rule.RequiredToolId;
            if (required == "hand") return held == null;
            if (required == "*") return held != null;
            return held is PalaceTaskTool tool && !tool.Installed && tool.ToolId == required;
        }

        public override string Prompt(InteractionContext context)
        {
            var held = Item.FindCarriedBy(context.Player);
            foreach (var rule in Rules)
            {
                if (rule == null || !ToolMatches(rule, held)) continue;
                return "E  " + rule.Prompt;
            }
            if (Rules != null && Rules.Length > 0 && Rules[0] != null)
                return "E  " + DisplayName + "（需要 " + ToolLabel(Rules[0].RequiredToolId) + "）";
            return "E  " + DisplayName;
        }

        public override bool Perform(InteractionContext context)
        {
            if (!CanInteract(context)) return false;
            var held = Item.FindCarriedBy(context.Player);
            foreach (var rule in Rules)
            {
                if (rule == null || !ToolMatches(rule, held)) continue;
                if (!RequirementsMet(rule.Requirements)) continue;
                Apply(rule, held, context);
                return true;
            }
            return false;
        }

        /// <summary>Explicit rule execution used by scripted validation and tests. The rule still validates reach, tool and prerequisites.</summary>
        public bool TryRule(string ruleId, InteractionContext context)
        {
            if (!CanInteract(context)) return false;
            var held = Item.FindCarriedBy(context.Player);
            foreach (var rule in Rules)
            {
                if (rule == null || rule.RuleId != ruleId) continue;
                if (!ToolMatches(rule, held)) return false;
                if (!RequirementsMet(rule.Requirements)) return false;
                Apply(rule, held, context);
                return true;
            }
            return false;
        }

        private bool RequirementsMet(TaskRequirement[] requirements)
        {
            if (requirements == null) return true;
            foreach (var requirement in requirements)
            {
                if (requirement == null) continue;
                if (!TryReadReferenced(requirement.ObjectId, requirement.Field, out var actual)) return false;
                if (!TaskCompareOps.Test(actual, requirement.Compare, requirement.Value)) return false;
            }
            return true;
        }

        private bool TryReadReferenced(string objectId, string field, out float actual)
        {
            if (string.IsNullOrEmpty(objectId) || objectId == ObjectId)
                return TryReadTaskField(field, out actual);
            var manager = PalaceTaskManager.Current;
            if (manager != null && manager.TryRead(objectId, field, out actual)) return true;
            actual = 0;
            return false;
        }

        private void Apply(TaskRule rule, Item held, InteractionContext context)
        {
            if (rule.Changes != null)
            {
                foreach (var change in rule.Changes)
                {
                    if (change == null || string.IsNullOrEmpty(change.Field)) continue;
                    var current = Value(change.Field);
                    float next = change.Set ? change.Value : current + change.Value;
                    if (bounds.TryGetValue(change.Field, out var field))
                        next = Mathf.Clamp(next, field.Min, field.Max);
                    values[change.Field] = next;
                }
            }
            if (rule.ConsumeTool && held is PalaceTaskTool consumed) consumed.InstallInto(transform);
            else if (rule.ReleaseHeld && held is PalaceTaskTool released)
            {
                var player = context.Player;
                var point = player != null
                    ? player.transform.position + Vector3.ProjectOnPlane(player.transform.right, Vector3.up).normalized * .55f + Vector3.up * .05f
                    : transform.position + Vector3.up * .05f;
                released.ReleaseTo(point);
            }
            RefreshVisuals();
            PalaceTaskManager.Current?.OnWorldChanged();
        }

        private void Update()
        {
            if (AutoChanges == null || AutoChanges.Length == 0) return;
            if (Time.deltaTime <= 0) return;
            if (AdvanceAuto(Time.deltaTime)) RefreshVisuals();
        }

        /// <summary>Advances all automatic state (heating, filling). Returns true if any value changed.</summary>
        public bool AdvanceAuto(float seconds)
        {
            EnsureInitialized();
            if (seconds <= 0 || AutoChanges == null) return false;
            bool changed = false;
            foreach (var auto in AutoChanges)
            {
                if (auto == null || string.IsNullOrEmpty(auto.Field)) continue;
                if (!RequirementsMet(auto.While)) continue;
                float current = Value(auto.Field);
                float next = Mathf.Clamp(current + auto.RatePerSecond * seconds, auto.Min, auto.Max);
                if (Mathf.Abs(next - current) > .00001f)
                {
                    values[auto.Field] = next;
                    changed = true;
                }
            }
            return changed;
        }

        private void LateUpdate() => RefreshVisuals();

        private void RefreshVisuals()
        {
            if (Visuals == null) return;
            foreach (var visual in Visuals)
            {
                if (visual == null || visual.Target == null) continue;
                if (!TryReadTaskField(visual.Field, out var value)) continue;
                bool visible = visual.VisibleWhenAbove ? value > visual.Threshold : value <= visual.Threshold;
                if (visual.Target.activeSelf != visible) visual.Target.SetActive(visible);
            }
        }
    }
}
