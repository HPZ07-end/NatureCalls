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
        private readonly Dictionary<string, float> usedAt = new();
        internal float LastUse(string rule) => usedAt.TryGetValue(rule, out var time) ? time : float.NegativeInfinity;
        /// <summary>When and where a step last succeeded for the local player. The crosshair answers with a tick.</summary>
        internal static float StepDoneAt { get; private set; } = float.NegativeInfinity;
        private void MarkUsed(TaskRule rule)
        {
            uses[rule] = Uses(rule) + 1;
            usedAt[rule.RuleId] = Time.time;
            StepDoneAt = Time.unscaledTime;
        }
        internal bool Presented => presented;
        private PalaceTaskProps props;

        public string ObjectIdValue => ObjectId;
        string IPalaceTaskObject.ObjectId => ObjectId;
        public float HoldSeconds => HoldDuration;
        public override float Distance => InteractionDistance;
        public override Vector3 AimPoint => TryGetComponent<Collider>(out var shape) && shape.enabled ? shape.bounds.center : transform.position;
        internal bool ReadyFor(Item held) => presented && AvailableRule(held) != null;
        /// <summary>The rule a long press would run now, for the HUD.</summary>
        internal TaskRule ReadyRule(Item held) => presented ? AvailableRule(held) : null;
        /// <summary>In reach, and the next action here only lacks an empty hand.</summary>
        internal bool WantsEmptyHand(InteractionContext context)
        {
            if (!presented || context.Busy || !InReach(context)) return false;
            if (Source && Source.TryGetComponent<Item>(out var item) && (item.Stored || item.IsPickedUp)) return false;
            if (OwnerTaskIds.Length == 1 && PalaceTaskManager.Current?.GetTask(OwnerTaskIds[0])?.Completed == true) return false;
            return AvailableRule(null) != null && AvailableRule(Item.FindInSlot(context.Player, context.Hand)) == null;
        }
        // The bright stain, leak or bedding may extend outside the fixture's original box.
        // Give each visible mesh its own trigger; toggling the visual also toggles its hit area.
        internal void BindVisuals()
        {
            foreach (var visual in Visuals)
            {
                if (!visual.Target) continue;
                foreach (var mesh in visual.Target.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mesh.sharedMesh || mesh.TryGetComponent<Collider>(out _)) continue;
                    var box = mesh.gameObject.AddComponent<BoxCollider>();
                    box.isTrigger = true;
                    box.center = mesh.sharedMesh.bounds.center;
                    box.size = Vector3.Max(mesh.sharedMesh.bounds.size, Vector3.one * .01f);
                }
            }
        }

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
            if (control && field == switchField)
            {
                value = control.IsOn ? 1 : 0;
                return true;
            }
            if (cabinet && field == doorField)
            {
                value = cabinet.IsOpen ? 1 : 0;
                return true;
            }
            return values.TryGetValue(field, out value);
        }

        public float Value(string field)
        {
            return TryReadTaskField(field, out var value) ? value : 0f;
        }

        public void ResetTaskState()
        {
            if (dishHome is Pose home && Source && Source.TryGetComponent<PlaceableItem>(out var dishes) &&
                NatureCalls.Network.Facilities.Current == null)
            {
                dishes.ApplySharedRest(home.position, home.rotation);
                Source.SetParent(dishParent, true);
                transform.position = Source.TransformPoint(offset);
                dishHome = null;
            }
            if (cabinet && presented && cabinet.IsOpen && NatureCalls.Network.Facilities.Current == null)
                cabinet.SetOpen(false);
            if (control && presented && NatureCalls.Network.Facilities.Current == null)
                control.SetOn(control.InitiallyOn);
            uses.Clear();
            usedAt.Clear();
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
        private readonly List<(BoxCollider box, bool toolOnly)> areas = new();
        /// <summary>
        /// The piece of furniture that visibly is the target, in Palace coordinates. The authored box marks one spot only.
        /// With toolOnly the furniture keeps its own empty-handed use.
        /// </summary>
        internal void Cover(Vector3 min, Vector3 max, bool toolOnly = false)
        {
            var box = gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = transform.InverseTransformPoint((min + max) * .5f);
            box.size = max - min;
            areas.Add((box, toolOnly));
        }

        internal void Dress(PalaceTaskManager manager) => props ??= new PalaceTaskProps(this, manager);
        public Transform Source;
        private Vector3 offset;
        private HingedContainer cabinet;
        internal BoxCollider DrawerFace { get; set; }
        private string doorField;
        private FixtureSwitch control;
        private string switchField;
        /// <summary>The breakage that keeps the real switch or tap from answering, if any.</summary>
        internal RepairPoint Fault
        {
            get
            {
                if (!control) return null;
                if (control.Locked) return control.Repair;
                if (control.Sink && control.Sink.IsBroken)
                    foreach (var point in FindObjectsByType<RepairPoint>(FindObjectsSortMode.None))
                        if (point.AffectedSink == control.Sink && point.State != RepairState.Normal) return point;
                return null;
            }
        }
        /// <summary>True when the switch was used but has since been put back, so the step has to be done again.</summary>
        internal bool Undone(TaskRule rule, TaskRequirement needed)
        {
            if (!control || needed.Field != switchField || rule.Changes == null) return false;
            foreach (var change in rule.Changes)
                if (change.Set && change.Field == switchField)
                    return TaskCompareOps.Test(change.Value, needed.Compare, needed.Value) &&
                           !TaskCompareOps.Test(Value(switchField), needed.Compare, needed.Value);
            return false;
        }
        private Pose? dishHome;
        private Transform dishParent;
        private void SwitchChanged(bool on)
        {
            if (!presented) return;
            foreach (var rule in Rules)
                if (rule.RuleId == (switchField == "TapOpen" ? "open_tap" : on ? "turn_on" : "turn_off")
                    && (switchField != "TapOpen" || on))
                    MarkUsed(rule);
        }

        private Renderer[] blooms = Array.Empty<Renderer>();
        internal void SelectFlower(PlaceableItem flower)
        {
            ShowBloom(true);
            Source = flower.transform;
            // The original Blender asset groups petals, leaves and vase by surface.
            var parts = new List<Renderer>();
            foreach (var part in Source.GetComponentsInChildren<MeshRenderer>(true))
                if (part.bounds.max.y > Source.position.y + .54f) parts.Add(part);
            blooms = parts.ToArray();
            offset = Source.InverseTransformPoint(Source.position + Vector3.up * .46f);
            transform.position = Source.TransformPoint(offset);
            var box = GetComponent<BoxCollider>();
            box.center = Vector3.up * .08f;
            box.size = new Vector3(.73f,.56f,.73f);
        }

        private void ShowBloom(bool visible)
        {
            foreach (var part in blooms) if (part) part.forceRenderingOff = !visible;
        }

        private void DoorChanged(bool open)
        {
            if (!presented) return;
            foreach (var rule in Rules)
                if (IsDoorRule(rule) && rule.RuleId.StartsWith("open_") == open)
                    MarkUsed(rule);
        }

        private bool IsDoorRule(TaskRule rule) => cabinet != null &&
            rule.RuleId is "open_cabinet" or "close_cabinet" or "open_closet" or "close_closet";

        private void OnDestroy()
        {
            if (cabinet != null) cabinet.OpenChanged -= DoorChanged;
            if (control) control.Changed -= SwitchChanged;
        }

        internal void SelectFurniture(Transform source)
        {
            if (source == Source) return;
            if (cabinet) cabinet.OpenChanged -= DoorChanged;
            var rotation = source.rotation * Quaternion.Inverse(Source.rotation) * transform.rotation;
            transform.SetPositionAndRotation(source.TransformPoint(offset), rotation);
            Source = source;
            Reuse(source);
            props?.BindFurniture();
        }

        internal void Reuse(Transform source)
        {
            if (source == null) return;
            offset = source.InverseTransformPoint(transform.position);
            toilet = source.GetComponent<Toilet>();
            if (toilet) flushes = toilet.FlushCount;
            if (ObjectId == "ki01_sink") control = source.GetComponent<Sink>().SupplySwitch;
            if (ObjectId == "ha03_switch") control = source.GetComponent<FixtureSwitch>();
            if (control)
            {
                switchField = ObjectId == "ki01_sink" ? "TapOpen" : "PowerOn";
                control.Changed += SwitchChanged;
            }
            if (source.TryGetComponent(out cabinet))
            {
                doorField = ObjectId == "be02_wardrobe" ? "ClosetOpen" :
                    ObjectId == "ki03_cabinet" ? "CabinetOpen" : "IsOpen";
                cabinet.OpenChanged += DoorChanged;
            }
        }

        internal void Present(bool visible)
        {
            presented = visible;
            ShowBloom(!visible);
            bool hide = !visible || Source != null;
            foreach (var part in GetComponentsInChildren<Renderer>(true)) part.forceRenderingOff = hide || ObjectId.EndsWith("_floor");
            foreach (var visual in Visuals)
                if (visual.Target != null)
                    foreach (var part in visual.Target.GetComponentsInChildren<Renderer>(true))
                        part.forceRenderingOff = !visible;
            foreach (var shape in GetComponentsInChildren<Collider>(true)) shape.enabled = visible;
            props?.Present(visible);
        }

        public override bool CanInteract(InteractionContext context)
        {
            if (!presented || context.Player == null || context.Busy || !InReach(context)) return false;
            // Keep the original seat, cabinet and plumbing controls usable outside a task action.
            if (Source == null) return true;
            // Task hotspots must respect the tap or switch's physical reach and repair state.
            if (control && !control.CanInteract(context)) return false;
            if (Source.TryGetComponent<Item>(out var item) && (item.Stored || item.IsPickedUp)) return false;
            if (OwnerTaskIds.Length == 1 && PalaceTaskManager.Current?.GetTask(OwnerTaskIds[0])?.Completed == true) return false;
            return AvailableRule(Item.FindInSlot(context.Player, context.Player.ActiveHand)) != null;
        }

        private bool InReach(InteractionContext context)
        {
            if (context.Player == null) return false;
            // The real switch has a shorter reach. Do not offer a press that it would ignore.
            if (control && !control.CanInteract(context)) return false;
            var origin = context.Player.ViewOrigin;
            var shape = GetComponent<Collider>();
            var point = shape != null ? shape.ClosestPoint(origin) : transform.position;
            if (ObjectId != null && ObjectId.StartsWith("wg01_"))
                return Vector3.Distance(origin,point) <= InteractionDistance &&
                    !Physics.Linecast(origin,point,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if (Vector3.Distance(origin, point) <= InteractionDistance) return true;
            foreach (var (box, _) in areas)
                if (box.enabled && Vector3.Distance(origin, box.ClosestPoint(origin)) <= InteractionDistance) return true;
            foreach (var visual in Visuals)
                if (visual.Target && visual.Target.activeInHierarchy)
                    foreach (var part in visual.Target.GetComponentsInChildren<BoxCollider>())
                        if (part.enabled && (part.ClosestPoint(origin) - origin).sqrMagnitude <= InteractionDistance * InteractionDistance)
                            return true;
            return false;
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
                if (rule == null || IsDoorRule(rule) || !ToolMatches(rule, held) || !Ready(rule)) continue;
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
            if (control) return control.Perform(context);
            Apply(rule, held, context);
            return true;
        }

        /// <summary>Explicit rule execution used by scripted validation and tests. The rule still validates reach, tool and prerequisites.</summary>
        public bool TryRule(string ruleId, InteractionContext context)
        {
            if (!presented || !InReach(context) || context.Busy) return false;
            var held = Item.FindInSlot(context.Player, context.Player.ActiveHand);
            foreach (var rule in Rules)
            {
                if (rule == null || rule.RuleId != ruleId) continue;
                if (!ToolMatches(rule, held)) return false;
                if (!Ready(rule)) return false;
                if (IsDoorRule(rule)) return cabinet.Perform(context);
                if (!CanInteract(context)) return false;
                if (control) return control.Perform(context);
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
            if (held && context.Player && !string.IsNullOrEmpty(rule.RequiredToolId))
                Archive.ArchiveTracker.Local(context.Player, Archive.ArchiveCatalog.Tool(rule.RequiredToolId));
            MarkUsed(rule);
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
            if (ObjectId == "ki01_dishes" && rule.RuleId == "load_sink" && !context.Online &&
                Source && Source.TryGetComponent<PlaceableItem>(out var dishes) &&
                PalaceTaskManager.Current.GetObject("ki01_sink") is PalaceTaskObject sink && sink.Source)
            {
                dishHome = new Pose(Source.position, Source.rotation);
                dishParent = Source.parent;
                var basin = sink.Source.GetComponent<Collider>().bounds;
                var tray = dishes.GetComponent<Collider>().bounds;
                var point = basin.center;
                point.y = basin.max.y + tray.extents.y + .002f;
                dishes.ApplySharedRest(Source.position + point - tray.center, Source.rotation);
                transform.position = Source.TransformPoint(offset);
                Physics.SyncTransforms();
            }
            if (ObjectId == "ba08_bin" && rule.RuleId == "open_bin" &&
                PalaceTaskManager.Current?.Supply("BA-08", "bag_full") is PalaceTaskTool bag)
                bag.RevealBag();
            // These end where the step puts them, not at the player's feet.
            if (rule.RuleId is "place_kettle" or "return_bottle" && held is PalaceTaskTool placed) placed.InstallInto(transform);
            else if (rule.RuleId == "return_pot" && held is PalaceTaskTool pot) pot.ResetToHome();
            else if (rule.RuleId == "return_cloth" && held is PalaceTaskTool cloth) cloth.PutAt(transform.position + new Vector3(-.42f, -.06f, .35f));
            else if (rule.ConsumeTool && held is PalaceTaskTool consumed) consumed.InstallInto(transform);
            else if (rule.ReleaseHeld && held != null)
            {
                var player = context.Player;
                var point = player != null
                    ? player.transform.position + Vector3.ProjectOnPlane(player.transform.right, Vector3.up).normalized * .55f
                    : transform.position;
                var drop = point + Vector3.up * .75f;
                // The stove backs onto the north wall. A sideways drop from an oblique
                // approach can bury the shared pot in the firebox and prevent re-pickup.
                if (ObjectId == "ki02_stove" && held.name == "Cookware" && Source &&
                    Source.TryGetComponent<BoxCollider>(out var stove))
                {
                    if (rule.RuleId == "return_pot" &&
                        HandPlacement.FitCookware(held, stove, stove.bounds.center, out var top, out var aligned))
                    {
                        held.transform.rotation = aligned;
                        drop = top;
                    }
                    else
                    {
                        var bounds = HandPlacement.LocalBounds(held);
                        var reach = Vector3.Scale(bounds.extents, held.transform.lossyScale).magnitude;
                        drop.z = Mathf.Min(drop.z, stove.bounds.min.z - reach - held.transform.TransformVector(bounds.center).z - .02f);
                    }
                }
                if (held is PalaceTaskTool released) released.ReleaseTo(point);
                else if (!context.Online) held.Drop(player, drop);
                else player.GetComponent<NatureCalls.Network.ItemSync>()?.RequestDrop(held, drop);
            }
            if (toilet && rule.RuleId == "flush" && !flushing) toilet.PlayFlush();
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
            if (presented) foreach (var (box, toolOnly) in areas) if (toolOnly) box.enabled = PalaceTaskManager.Current?.LocalAssignment?.Owner is { } local && local && (Item.FindInSlot(local, local.ActiveHand) || toilet && Value("DirtLevel") <= 0 && LastUse("flush") < 0);
            if (toilet && presented)
            {
                // A real flush counts too, once the bowl is clean. The player cannot know that only one of the levers would.
                if (toilet.FlushCount != flushes && LastUse("flush") < 0 && Value("DirtLevel") <= 0)
                    foreach (var rule in Rules) if (rule.RuleId == "flush") { flushing = true; Apply(rule, null, default); flushing = false; }
                flushes = toilet.FlushCount;
            }
            if (Source != null && presented) transform.position = Source.TransformPoint(offset);
            RefreshVisuals();
        }

        private float modelState = float.NaN;
        private Toilet toilet;
        private int flushes;
        private bool flushing;

        // A stain wiped once out of three is a third smaller, so every wipe shows.
        private static readonly HashSet<string> Shrinks = new() { "DirtLevel", "PaintingDirtLevel", "FrameDirtLevel", "EdgeDirtLevel",
            "DebrisCount", "PuddleCount", "DirtyCount" };
        private readonly Dictionary<Transform, (Vector3 position, Vector3 scale, Vector3 centre)> full = new();
        private void Shrink(TaskVisual visual, float value)
        {
            if (!Shrinks.Contains(visual.Field) || !bounds.TryGetValue(visual.Field, out var field) || field.Initial <= 0) return;
            var body = visual.Target.transform;
            if (!full.TryGetValue(body, out var whole))
            {
                var parts = body.GetComponentsInChildren<MeshRenderer>(true);
                if (parts.Length == 0) return;
                var box = parts[0].bounds;
                foreach (var part in parts) box.Encapsulate(part.bounds);
                var centre = body.parent ? body.parent.InverseTransformPoint(box.center) : box.center;
                full[body] = whole = (body.localPosition, body.localScale, centre);
            }
            float k = Mathf.Lerp(.38f, 1, value / field.Initial);
            body.localScale = whole.scale * k;
            body.localPosition = whole.centre + (whole.position - whole.centre) * k;
        }

        private readonly Dictionary<string, (Func<bool> when, float yaw)> tilts = new();
        internal void Tilt(string field, Func<bool> when, float yaw) => tilts[field] = (when, yaw);

        private void RefreshVisuals()
        {
            props?.Refresh();
            if (Visuals == null) return;
            if (ObjectId == "ba05_valve" || ObjectId == "ba06_bottle")
            {
                float state = Value(ObjectId == "ba05_valve" ? "ValveOpen" : "SoapAmount");
                if (modelState == state) return;
                modelState = state;
                var model = transform.Find("Model");
                if (model)
                {
                    if (ObjectId == "ba05_valve")
                        model.localRotation = Quaternion.Euler(0, 0, Value("ValveOpen") > 0 ? 0 : 90);
                    else
                    {
                        var tint = new MaterialPropertyBlock();
                        tint.SetColor("_BaseColor", Value("SoapAmount") > 0 ? new Color(.19f,.76f,.77f) : Color.white);
                        foreach (var part in model.GetComponentsInChildren<Renderer>()) if (!part.name.StartsWith("Task part")) part.SetPropertyBlock(tint);
                    }
                }
            }
            if (ObjectId == "ha07_vase" && Source)
            {
                bool carried = Source.TryGetComponent<Item>(out var flower) && (flower.IsPickedUp || flower.Stored);
                if (Visuals.Length == 2)
                {
                    var installed = Visuals[1].Target.transform;
                    installed.localRotation = Quaternion.Euler(0, 0, Value("Aligned") > 0 ? 0 : 18f);
                }
                if (carried)
                {
                    foreach (var part in Visuals) if (part.Target) part.Target.SetActive(false);
                    return;
                }
            }
            foreach (var visual in Visuals)
            {
                if (visual == null || visual.Target == null) continue;
                if (!TryReadTaskField(visual.Field, out var value)) continue;
                bool visible = visual.VisibleWhenAbove ? value > visual.Threshold : value <= visual.Threshold;
                if (visual.Target.activeSelf != visible) visual.Target.SetActive(visible);
                if (visible) Shrink(visual, value);
                if (tilts.TryGetValue(visual.Field, out var tilt))
                    visual.Target.transform.localRotation = Quaternion.Euler(0, tilt.when() ? tilt.yaw : 0, 0);
            }
        }
    }
}
