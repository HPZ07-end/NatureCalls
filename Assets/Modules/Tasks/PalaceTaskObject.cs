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
        // Hints only. Completion still depends exclusively on the world state.
        private readonly Dictionary<TaskRule, int> uses = new();
        public int Uses(TaskRule rule) => uses.TryGetValue(rule, out var count) ? count : 0;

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
            uses.Clear();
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

        private bool presented = true;
        private Transform original;
        private Vector3 offset;

        internal void Reuse(Transform source, Vector3 point, Vector3 size)
        {
            if (source == null) return;
            original = source;
            offset = point - source.position;
            transform.position = point;
            if (TryGetComponent<BoxCollider>(out var box))
            {
                box.center = Vector3.zero;
                box.size = size;
            }
        }

        internal void Present(bool visible)
        {
            presented = visible;
            bool hide = !visible || original != null;
            foreach (var part in GetComponentsInChildren<Renderer>(true)) part.forceRenderingOff = hide || ObjectId.EndsWith("_floor");
            foreach (var visual in Visuals)
                if (visual.Target != null)
                    foreach (var part in visual.Target.GetComponentsInChildren<Renderer>(true))
                        part.forceRenderingOff = !visible;
            GetComponent<Collider>().enabled = visible;
        }

        public override bool CanInteract(InteractionContext context)
        {
            if (!presented || context.Player == null || context.Busy || !InReach(context)) return false;
            // Keep the original seat, cabinet and plumbing controls usable outside a task action.
            if (original == null) return true;
            if (original.TryGetComponent<Item>(out var item) && (item.Stored || item.IsPickedUp)) return false;
            if (OwnerTaskIds.Length == 1 && PalaceTaskManager.Current?.GetTask(OwnerTaskIds[0])?.Completed == true) return false;
            return AvailableRule(Item.FindInSlot(context.Player, context.Player.ActiveHand)) != null;
        }

        private bool InReach(InteractionContext context)
        {
            if (context.Player == null) return false;
            var origin = context.Player.ViewOrigin;
            var shape = GetComponent<Collider>();
            var point = shape != null ? shape.ClosestPoint(origin) : transform.position;
            return Vector3.Distance(origin, point) <= InteractionDistance;
        }

        internal static bool Matches(string required, Item held)
        {
            if (string.IsNullOrEmpty(required) || required == "hand") return held == null;
            if (required == "*") return held != null;
            if (held is PalaceTaskTool tool) return !tool.Installed && !tool.Stored && tool.ToolId == required;
            return required switch
            {
                "mop" => held is Mop,
                "wrench" => held is Wrench,
                "plunger" or "drain_auger" => held is Plunger,
                "pot" => held is PlaceableItem && held.name == "Cookware",
                "crockery" or "tableware_set" => held is PlaceableItem && held.name == "Service",
                _ => false
            };
        }

        private static bool ToolMatches(TaskRule rule, Item held) =>
            (!rule.ConsumeTool || held is PalaceTaskTool) && Matches(rule.RequiredToolId, held);

        private bool Ready(TaskRule rule)
        {
            // The only full bag must still be available for removal at the bin.
            if (ObjectId == "ba08_disposal" && rule.RuleId == "deposit_bag" &&
                (!TryReadReferenced("ba08_bin", "BagRemoved", out var removed) || removed < 1)) return false;
            return RequirementsMet(rule.Requirements);
        }

        private TaskRule AvailableRule(Item held)
        {
            TaskRule best = null;
            foreach (var rule in Rules)
            {
                if (rule == null || !ToolMatches(rule, held) || !Ready(rule)) continue;
                // Prefer a gated finishing action over a generic reopen/remove action.
                // Equal specificity keeps the authored order.
                if (best == null || (rule.Requirements?.Length ?? 0) > (best.Requirements?.Length ?? 0))
                    best = rule;
            }
            return best;
        }

        public override string Prompt(InteractionContext context)
        {
            if (context.Player == null) return DisplayName;
            var held = Item.FindInSlot(context.Player, context.Player.ActiveHand);
            if (AvailableRule(held) != null) return DisplayName + (held == null ? " · 按住 E" : " · 按住 F");
            return DisplayName + " · " + (held == null ? "还缺些准备" : "手中物件似乎不合适");
        }

        public override bool Perform(InteractionContext context)
        {
            if (!CanInteract(context)) return false;
            var held = Item.FindInSlot(context.Player, context.Player.ActiveHand);
            var rule = AvailableRule(held);
            if (rule == null) return false;
            Apply(rule, held, context);
            return true;
        }

        /// <summary>Explicit rule execution used by scripted validation and tests. The rule still validates reach, tool and prerequisites.</summary>
        public bool TryRule(string ruleId, InteractionContext context)
        {
            if (!CanInteract(context)) return false;
            var held = Item.FindInSlot(context.Player, context.Player.ActiveHand);
            foreach (var rule in Rules)
            {
                if (rule == null || rule.RuleId != ruleId) continue;
                if (!ToolMatches(rule, held)) return false;
                if (!Ready(rule)) return false;
                Apply(rule, held, context);
                return true;
            }
            return false;
        }

        internal bool RequirementsMet(TaskRequirement[] requirements)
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
            uses[rule] = Uses(rule) + 1;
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
            if (ObjectId == "ba08_bin" && rule.RuleId == "open_bin" &&
                PalaceTaskManager.Current?.Supply("BA-08", "bag_full") is PalaceTaskTool bag)
                bag.RevealBag();
            if (rule.ConsumeTool && held is PalaceTaskTool consumed) consumed.InstallInto(transform);
            else if (rule.ReleaseHeld && held != null)
            {
                var player = context.Player;
                var point = player != null
                    ? player.transform.position + Vector3.ProjectOnPlane(player.transform.right, Vector3.up).normalized * .55f
                    : transform.position;
                if (held is PalaceTaskTool released) released.ReleaseTo(point);
                else if (!context.Online) held.Drop(player, point + Vector3.up * .75f);
                else player.GetComponent<NatureCalls.Network.ItemSync>()?.RequestDrop(held, point + Vector3.up * .75f);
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
                // Filling has no reverse action. Stop at the authored upper limit,
                // but still require the player to close the tap.
                float limit = auto.Max;
                if (auto.RatePerSecond > 0 && OwnerTaskIds.Length == 1 &&
                    PalaceTaskManager.Current?.GetDefinition(OwnerTaskIds[0]) is { } task)
                    foreach (var condition in task.Conditions)
                        if (condition.ObjectId == ObjectId && condition.Field == auto.Field &&
                            condition.Compare == TaskCompare.LessOrEqual)
                            limit = Mathf.Min(limit, condition.Value);
                float next = Mathf.Clamp(current + auto.RatePerSecond * seconds, auto.Min, limit);
                if (Mathf.Abs(next - current) > .00001f)
                {
                    values[auto.Field] = next;
                    changed = true;
                }
            }
            return changed;
        }

        private void LateUpdate()
        {
            if (original != null && presented) transform.position = original.position + offset;
            RefreshVisuals();
        }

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
