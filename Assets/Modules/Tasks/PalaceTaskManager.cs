using System;
using System.Collections.Generic;
using System.Linq;
using NatureCalls.Map;
using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Tasks
{
    public sealed class PalaceTaskRuntime
    {
        public TaskDefinitionData Definition;
        public bool Completed;
        internal bool Rewarded;
        /// <summary>Which reward this task paid out, or -1.</summary>
        internal int RewardIndex = -1;
        public int CompletionEvents;
        /// <summary>Set once when the HUD starts this task's completion animation; survives UI refreshes/rebuilds.</summary>
        public bool CompletionAnimationPlayed;
        /// <summary>Count of completion animations triggered through the HUD; normally 0 or 1 per completion.</summary>
        public int CompletionAnimationPlays;
        public string TaskId => Definition != null ? Definition.TaskId : "";
    }

    /// <summary>One player's five-task set for a round. State is owned per player, not globally.</summary>
    public sealed class PalaceTaskAssignment
    {
        public ulong PlayerId;
        public Movement Owner;
        public int Seed;
        public int RoundSerial;
        public PalaceTaskRuntime[] Tasks = Array.Empty<PalaceTaskRuntime>();

        public int CompletedCount => Tasks.Count(task => task != null && task.Completed);
        public int TaskCount => Tasks.Length;
        public bool AllCompleted => Tasks.Length > 0 && Tasks.All(task => task != null && task.Completed);

        public PalaceTaskRuntime GetTask(string taskId)
        {
            for (int i = 0; i < Tasks.Length; i++)
                if (Tasks[i] != null && Tasks[i].Definition != null && Tasks[i].Definition.TaskId == taskId) return Tasks[i];
            return null;
        }
    }

    /// <summary>
    /// Owns the 35-task catalog, scene state registry and per-player five-task rounds.
    /// Only a player's assigned five tasks are tracked and automatically validated; no rewards, bonus or score.
    /// </summary>
    public sealed class PalaceTaskManager : MonoBehaviour
    {
        public const int TasksPerPlayer = 5;
        public const ulong LocalPlayerId = 0;

        public static PalaceTaskManager Current { get; private set; }
        public PalaceTaskCatalog Catalog;
        public event Action<PalaceTaskAssignment, PalaceTaskRuntime> TaskCompleted;
        public event Action<PalaceTaskAssignment, PalaceTaskRuntime> TaskReset;

        private readonly Dictionary<string, IPalaceTaskObject> objects = new Dictionary<string, IPalaceTaskObject>();
        private readonly Dictionary<string, TaskDefinitionData> definitions = new Dictionary<string, TaskDefinitionData>();
        private readonly List<PalaceTaskAssignment> assignments = new List<PalaceTaskAssignment>();
        private readonly Dictionary<ulong, PalaceTaskAssignment> byPlayer = new Dictionary<ulong, PalaceTaskAssignment>();
        private bool registryBuilt;
        private bool started;
        private bool roundStarted;
        private int roundSerial;
        private int roundSeed;
        private int seedSerial;

        public int TotalCount => definitions.Count;
        public int ValidTaskCount => ValidDefinitions().Count;
        public int CompletedCount => LocalAssignment != null ? LocalAssignment.CompletedCount : 0;
        public int CompletionEventCount { get; private set; }
        public int RoundSerial => roundSerial;
        public int RoundSeed => roundSeed;
        public bool RoundStarted => roundStarted;
        public IReadOnlyList<PalaceTaskAssignment> Assignments => assignments;
        public PalaceTaskAssignment LocalAssignment => GetAssignment(LocalPlayerId);
        public PalaceTaskAssignment GetAssignment(ulong playerId) => byPlayer.TryGetValue(playerId, out var assignment) ? assignment : null;
        public PalaceTaskAssignment GetAssignment(Movement owner)
        {
            if (owner == null) return null;
            foreach (var assignment in assignments)
                if (assignment.Owner == owner) return assignment;
            return !roundStarted || LocalAssignment == null ? null : LocalAssignment;
        }
        public TaskDefinitionData GetDefinition(string taskId) => taskId != null && definitions.TryGetValue(taskId, out var definition) ? definition : null;
        public PalaceTaskRuntime GetTask(string taskId) => LocalAssignment != null ? LocalAssignment.GetTask(taskId) : null;
        public IPalaceTaskObject GetObject(string objectId) => objectId != null && objects.TryGetValue(objectId, out var value) ? value : null;

        private PalaceTaskTool[] supplies;
        private Item[] mapItems;
        private MeshRenderer[] roomFloors;
        private PlaceableItem[] flowers;
        private PalaceItem[] keys;
        private Transform[] furniture;

        internal string RoomAt(Vector3 point, string fallback)
        {
            foreach (var floor in roomFloors)
            {
                var b = floor.bounds;
                if (point.x < b.min.x || point.x > b.max.x || point.z < b.min.z || point.z > b.max.z) continue;
                return RoomLabel(floor.transform.parent.name,fallback);
            }
            return fallback;
        }

        internal static string RoomLabel(string room,string fallback)=>room switch
        {
            "Winter garden" => "冬日花园", "Entrance hall" or "Entrance porch" => "门厅", "Central salon" => "会客厅",
            "Dining room" => "餐厅", "State dining" => "宴会厅", "Kitchen" => "厨房",
            "Pantry" => "食品储藏间", "WC" => "厕间", "Bathroom" => "浴室",
            "Wardrobe" => "更衣间", "Bedchamber" => "寝宫", "Royal suite" => "套房",
            "Store room" => "综合储藏间", "West gallery" => "西廊", "East gallery" => "东廊",
            _ => fallback
        };

        internal Item AvailableKey() => keys.Where(k => k && !k.Stored && k.CanUnlock &&
                (!k.IsPickedUp || k.PickedUpBy == LocalAssignment?.Owner) &&
                (!k.PickupContainer || !k.PickupContainer.Locked || !k.transform.IsChildOf(k.PickupContainer.transform)))
            .OrderByDescending(k => k.IsPickedUp).FirstOrDefault();

        internal string SupplyName(string task, string id) =>
            supplies.FirstOrDefault(t => t.ToolId == id && t.OwnedBy(task))?.DisplayName ?? id;


        private static bool SharedTool(string id) =>
            id is "detergent" or "cloth" or "spray_bottle" or "broom" or "mop";

        public Item Supply(string taskId, string toolId)
        {
            var source = supplies.FirstOrDefault(t => t != null && t.OwnedBy(taskId) && t.ToolId == toolId && !t.Installed);
            if (source == null) return null;
            if (SharedTool(toolId) && LocalAssignment != null)
                source = supplies.FirstOrDefault(t => t && t.ToolId == toolId && !t.Installed &&
                    LocalAssignment.Tasks.Any(task => t.OwnedBy(task.TaskId))) ?? source;
            var existing = mapItems.Where(item => item != null && !item.Stored && item.isActiveAndEnabled &&
                    PalaceTaskObject.Matches(toolId, item))
                .OrderBy(item => item.IsPickedUp && item.PickedUpBy != LocalAssignment?.Owner)
                .ThenBy(item => (item.transform.position - source.HomePosition).sqrMagnitude).FirstOrDefault();
            return existing != null ? existing : source;
        }

        private void PresentLocalTasks(string only = null)
        {
            var local = LocalAssignment;
            if (local == null) return;
            foreach (var value in objects.Values)
            {
                if (only != null && !value.OwnedBy(only)) continue;
                bool assigned = local.Tasks.Any(task => value.OwnedBy(task.TaskId));
                if (value is PalaceTaskObject fixture) fixture.Present(assigned);
                else if (value is PalaceTaskMovable prop) prop.Present(assigned);
            }
            foreach (var tool in supplies)
            {
                if (tool == null || (only != null && !tool.OwnedBy(only)) || tool.Installed || tool.IsPickedUp || tool.Stored) continue;
                var task = local.Tasks.FirstOrDefault(t => tool.OwnedBy(t.TaskId));
                // Consumable sets retain their authored counts. A reusable tool has one physical owner.
                if (task == null || (Supply(task.TaskId, tool.ToolId) is Item original &&
                        (original is not PalaceTaskTool || SharedTool(tool.ToolId) && original != tool)))
                    tool.Store(tool.HomePosition);
            }
        }

        private void Awake()
        {
            Current = this;
            supplies = GetComponentsInChildren<PalaceTaskTool>(true);
            mapItems = FindObjectsByType<Item>(FindObjectsSortMode.None)
                .Where(item => item.gameObject.scene == gameObject.scene && item is not IPalaceTaskObject).ToArray();
            // The maintenance opening divides the east gallery collider into smaller pieces.
            roomFloors = GetComponentsInChildren<MeshRenderer>(true).Where(c => c.name == "Floor").ToArray();
            flowers = mapItems.OfType<PlaceableItem>().Where(t => t.name == "Flowers")
                .OrderBy(t => t.transform.position.x).ThenBy(t => t.transform.position.z).ToArray();
            PalaceTaskStation.Arrange(this);
            PalaceItem.Install(this);
            keys = GetComponentsInChildren<PalaceItem>(true).Where(k => k.Spec.model == "Key").ToArray();
            furniture = GetComponentsInChildren<Transform>(true)
                .Where(t => t.name == "Bed" && t.GetComponent<FurnitureSeat>() ||
                            t.name == "Wardrobe" && t.GetComponent<HingedContainer>())
                .OrderBy(t => PathOf(t)).ToArray();
            BuildRegistry();
        }

        private void Start()
        {
            BuildRegistry();
            if (!roundStarted)
            {
                ResetAllTaskObjects();
            }
            started = true;
            EnsureLocalAssignment();
            EvaluateAll();
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        private void BuildRegistry()
        {
            if (registryBuilt && Catalog != null && definitions.Count > 0) return;
            registryBuilt = true;
            objects.Clear();
            var found = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .OfType<IPalaceTaskObject>()
                .Select(value => value as UnityEngine.Object)
                .Where(value => value is MonoBehaviour component && component != null && component.gameObject.scene == gameObject.scene)
                .Cast<MonoBehaviour>()
                .OrderBy(value => PathOf(value.transform))
                .ToList();
            foreach (var component in found)
            {
                if (!(component is IPalaceTaskObject value) || string.IsNullOrEmpty(value.ObjectId)) continue;
                if (objects.ContainsKey(value.ObjectId))
                {
                    Debug.LogWarning("Duplicate palace task object id: " + value.ObjectId, component);
                    continue;
                }
                objects[value.ObjectId] = value;
            }
            definitions.Clear();
            if (Catalog != null && Catalog.Definitions != null)
            {
                foreach (var definition in Catalog.Definitions)
                {
                    if (definition == null || string.IsNullOrEmpty(definition.TaskId)) continue;
                    if (definitions.ContainsKey(definition.TaskId))
                    {
                        Debug.LogWarning("Duplicate palace task definition id: " + definition.TaskId);
                        continue;
                    }
                    definitions[definition.TaskId] = definition;
                }
            }
        }

        private static string PathOf(Transform transform)
        {
            var parts = new List<string>();
            for (var node = transform; node != null; node = node.parent) parts.Add(node.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        public bool TryRead(string objectId, string field, out float value)
        {
            if (!objects.TryGetValue(objectId, out var target))
            {
                value = 0;
                return false;
            }
            return target.TryReadTaskField(field, out value);
        }

        public bool ValidateDefinition(TaskDefinitionData definition, out string error)
        {
            var errors = new List<string>();
            if (definition == null) { error = "null definition"; return false; }
            if (string.IsNullOrEmpty(definition.TaskId)) errors.Add("definition without id");
            if (definition.Conditions == null || definition.Conditions.Length == 0)
                errors.Add(definition.TaskId + " has no completion conditions");
            else
                foreach (var condition in definition.Conditions)
                {
                    if (condition == null) { errors.Add(definition.TaskId + " null condition"); continue; }
                    if (!objects.TryGetValue(condition.ObjectId, out var target))
                    {
                        errors.Add(definition.TaskId + " missing object " + condition.ObjectId);
                        continue;
                    }
                    if (!target.TryReadTaskField(condition.Field, out _))
                        errors.Add(definition.TaskId + " missing field " + condition.ObjectId + "." + condition.Field);
                }
            if (definition.TargetObjectIds != null)
                foreach (var objectId in definition.TargetObjectIds)
                    if (!string.IsNullOrEmpty(objectId) && !objects.ContainsKey(objectId))
                        errors.Add(definition.TaskId + " missing target object " + objectId);
            if (definition.Steps == null || definition.Steps.Length == 0)
                errors.Add(definition.TaskId + " has no solution steps");
            else
                foreach (var step in definition.Steps)
                {
                    if (step == null) { errors.Add(definition.TaskId + " null step"); continue; }
                    if (step.Kind == TaskStepKind.Action)
                    {
                        if (!objects.TryGetValue(step.ObjectId, out var target) || target is not PalaceTaskObject taskObject)
                        {
                            errors.Add(definition.TaskId + " missing step object " + step.ObjectId);
                            continue;
                        }
                        if (!taskObject.Rules.Any(rule => rule != null && rule.RuleId == step.RuleId))
                            errors.Add(definition.TaskId + " missing rule " + step.RuleId);
                    }
                    else if (step.Kind == TaskStepKind.Move)
                    {
                        if (!objects.TryGetValue(step.ObjectId, out var movable) || movable is not PalaceTaskMovable)
                            errors.Add(definition.TaskId + " missing movable " + step.ObjectId);
                    }
                }
            error = string.Join("; ", errors);
            return errors.Count == 0;
        }

        private List<TaskDefinitionData> ValidDefinitions()
        {
            BuildRegistry();
            var result = new List<TaskDefinitionData>();
            foreach (var definition in definitions.Values)
                if (ValidateDefinition(definition, out _)) result.Add(definition);
            return result;
        }

        public bool ValidateDefinitions(out string error)
        {
            BuildRegistry();
            var errors = new List<string>();
            if (Catalog == null || Catalog.Definitions == null || Catalog.Definitions.Length == 0)
                errors.Add("catalog is empty");
            else
            {
                foreach (var definition in Catalog.Definitions)
                {
                    if (definition == null) { errors.Add("null definition"); continue; }
                    if (!ValidateDefinition(definition, out var detail)) errors.Add(detail);
                }
                if (Catalog.Definitions.Length != 35)
                    errors.Add("expected 35 tasks, got " + Catalog.Definitions.Length);
                if (ValidDefinitions().Count < TasksPerPlayer)
                    errors.Add("fewer than " + TasksPerPlayer + " valid tasks for random assignment");
            }
            error = string.Join("; ", errors);
            return errors.Count == 0;
        }

        private Movement FindLocalPlayer()
        {
            var world = FindFirstObjectByType<Playground>();
            if (world != null && world.OfflinePlayer != null) return world.OfflinePlayer;
            foreach (var movement in FindObjectsByType<Movement>(FindObjectsSortMode.None))
                if (movement != null && movement.Controlled) return movement;
            return null;
        }

        private int NextSeed()
        {
            unchecked
            {
                seedSerial++;
                int seed = Environment.TickCount * 397 ^ (seedSerial * 7919) ^ roundSerial;
                if (seed == 0) seed = 1;
                return seed;
            }
        }

        private List<string> SampleTaskIds(int seed)
        {
            var valid = ValidDefinitions();
            if (valid.Count < TasksPerPlayer)
                throw new InvalidOperationException("PalaceTaskCatalog has fewer than " + TasksPerPlayer + " valid tasks.");
            var random = new System.Random(seed);
            var pool = valid.Select(definition => definition.TaskId).ToList();
            for (int i = 0; i < TasksPerPlayer; i++)
            {
                int swap = random.Next(i, pool.Count);
                string chosen = pool[i];
                pool[i] = pool[swap];
                pool[swap] = chosen;
            }
            return pool.Take(TasksPerPlayer).ToList();
        }

        private PalaceTaskAssignment AssignInternal(ulong playerId, Movement owner, IReadOnlyList<string> taskIds, int seed)
        {
            var runtimeTasks = new PalaceTaskRuntime[taskIds.Count];
            for (int i = 0; i < taskIds.Count; i++)
            {
                if (!definitions.TryGetValue(taskIds[i], out var definition) || !ValidateDefinition(definition, out _))
                    throw new InvalidOperationException("Palace task is not valid or missing scene objects: " + taskIds[i]);
                runtimeTasks[i] = new PalaceTaskRuntime { Definition = definition };
            }
            var assignment = new PalaceTaskAssignment
            {
                PlayerId = playerId,
                Owner = owner,
                Seed = seed,
                RoundSerial = roundSerial,
                Tasks = runtimeTasks
            };
            if (byPlayer.TryGetValue(playerId, out var old))
            {
                assignments.Remove(old);
                byPlayer.Remove(playerId);
            }
            assignments.Add(assignment);
            byPlayer[playerId] = assignment;
            if (playerId == LocalPlayerId)
            {
                if (assignment.GetTask("HA-07") != null && GetObject("ha07_vase") is PalaceTaskObject vase)
                {
                    var reserved = assignment.GetTask("HA-06") == null ? null :
                        (GetObject("ha06_vase") as PalaceTaskMovable)?.PhysicalItem;
                    var available = flowers.Where(f => f && f != reserved && !f.Stored && !f.IsPickedUp).ToArray();
                    if (available.Length > 0) vase.SelectFlower(available[new System.Random(seed).Next(available.Length)]);
                }
                void ChooseFurniture(string task, string id)
                {
                    if (assignment.GetTask(task) == null || GetObject(id) is not PalaceTaskObject target || !target.Source) return;
                    var choices = furniture.Where(t => t && t.name == target.Source.name &&
                        !t.GetComponentsInChildren<FurnitureSeat>().Any(seat => seat.IsUsed) &&
                        (!t.TryGetComponent<HingedContainer>(out var door) || !door.Locked && !door.IsOpen)).ToArray();
                    if (choices.Length > 0) target.SelectFurniture(choices[new System.Random(seed).Next(choices.Length)]);
                }
                ChooseFurniture("BE-01", "be01_bed");
                ChooseFurniture("BE-02", "be02_wardrobe");
                PresentLocalTasks();
            }
            return assignment;
        }

        private PalaceTaskAssignment AssignRandomInternal(ulong playerId, Movement owner, int seed)
        {
            var ids = SampleTaskIds(seed);
            return AssignInternal(playerId, owner, ids, seed);
        }

        /// <summary>Starts a new round's task state exactly once and assigns a random five-task set to the local player if present.</summary>
        public PalaceTaskAssignment BeginNewRound(int seed = 0)
        {
            BuildRegistry();
            roundStarted = true;
            roundSerial++;
            roundSeed = seed != 0 ? seed : NextSeed();
            ResetAllTaskObjects();
            assignments.Clear();
            byPlayer.Clear();
            CompletionEventCount = 0;
            var player = FindLocalPlayer();
            var assignment = player != null ? AssignRandomInternal(LocalPlayerId, player, roundSeed) : null;
            EvaluateAll();
            return assignment;
        }

        /// <summary>
        /// Assigns (or returns the existing) random five-task set for a player in the current round.
        /// Calling this again for the same player in the same round never re-rolls; UI refresh/respawn is stable.
        /// </summary>
        public PalaceTaskAssignment AssignPlayerTasks(ulong playerId, Movement owner = null, int seed = 0)
        {
            BuildRegistry();
            if (byPlayer.TryGetValue(playerId, out var existing))
            {
                if (owner != null) existing.Owner = owner;
                return existing;
            }
            if (!roundStarted)
            {
                roundStarted = true;
                roundSerial++;
                roundSeed = seed != 0 ? seed : NextSeed();
                ResetAllTaskObjects();
                assignments.Clear();
                byPlayer.Clear();
                CompletionEventCount = 0;
            }
            if (owner == null && playerId == LocalPlayerId) owner = FindLocalPlayer();
            int actualSeed = seed != 0 ? seed : (playerId == LocalPlayerId && roundStarted ? roundSeed : NextSeed());
            var assignment = AssignRandomInternal(playerId, owner, actualSeed);
            EvaluateAll();
            return assignment;
        }

        public PalaceTaskAssignment EnsureLocalAssignment()
        {
            if (!roundStarted) return null;
            if (byPlayer.TryGetValue(LocalPlayerId, out var existing))
            {
                var current = FindLocalPlayer();
                if (current != null && existing.Owner != current) existing.Owner = current;
                return existing;
            }
            var player = FindLocalPlayer();
            if (player == null) return null;
            var assignment = AssignRandomInternal(LocalPlayerId, player, roundSeed);
            EvaluateAll();
            return assignment;
        }

        /// <summary>
        /// Deterministic test/custom-assignment helper. It starts a clean round with an explicit five-task set.
        /// Production rounds use BeginNewRound/AssignPlayerTasks instead.
        /// </summary>
        public PalaceTaskAssignment BeginRoundWithTasks(ulong playerId, Movement owner, IReadOnlyList<string> taskIds, int seed = 0)
        {
            BuildRegistry();
            if (taskIds == null || taskIds.Count != TasksPerPlayer)
                throw new ArgumentException("A player must receive exactly " + TasksPerPlayer + " tasks.", nameof(taskIds));
            if (taskIds.Distinct().Count() != taskIds.Count)
                throw new ArgumentException("A player's five tasks must be unique.", nameof(taskIds));
            foreach (var taskId in taskIds)
                if (!definitions.TryGetValue(taskId, out var definition) || !ValidateDefinition(definition, out _))
                    throw new ArgumentException("Palace task is not valid or missing scene objects: " + taskId, nameof(taskIds));
            roundStarted = true;
            roundSerial++;
            roundSeed = seed != 0 ? seed : NextSeed();
            ResetAllTaskObjects();
            assignments.Clear();
            byPlayer.Clear();
            CompletionEventCount = 0;
            var assignment = AssignInternal(playerId, owner, taskIds, roundSeed);
            EvaluateAll();
            return assignment;
        }

        private void ResetAllTaskObjects()
        {
            var reset = new HashSet<IPalaceTaskObject>();
            foreach (var value in objects.Values)
                if (reset.Add(value)) value.ResetTaskState();
            // Consumables can share a ToolId and have no registry ObjectId.
            foreach (var tool in FindObjectsByType<PalaceTaskTool>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (tool.gameObject.scene == gameObject.scene && reset.Add(tool)) tool.ResetTaskState();
        }

        public void ResetAllState()
        {
            BuildRegistry();
            ResetAllTaskObjects();
            PresentLocalTasks();
            foreach (var assignment in assignments)
                foreach (var runtime in assignment.Tasks)
                {
                    runtime.Completed = false;
                    runtime.CompletionAnimationPlayed = false;
                    runtime.CompletionAnimationPlays = 0;
                }
        }

        public void ResetAll()
        {
            BuildRegistry();
            ResetAllTaskObjects();
            PresentLocalTasks();
            foreach (var assignment in assignments)
                foreach (var runtime in assignment.Tasks)
                {
                    runtime.Completed = false;
                    runtime.CompletionAnimationPlayed = false;
                    runtime.CompletionAnimationPlays = 0;
                    TaskReset?.Invoke(assignment, runtime);
                }
            EvaluateAll();
        }

        public bool ResetTask(string taskId)
        {
            BuildRegistry();
            var assignment = LocalAssignment;
            var runtime = assignment != null ? assignment.GetTask(taskId) : null;
            if (runtime == null) return false;
            var definition = runtime.Definition;
            var reset = new HashSet<IPalaceTaskObject>();
            foreach (var value in objects.Values)
                if (value.OwnedBy(taskId)) reset.Add(value);
            if (definition.TargetObjectIds != null)
                foreach (var objectId in definition.TargetObjectIds)
                    if (objects.TryGetValue(objectId, out var value)) reset.Add(value);
            foreach (var tool in supplies)
                if (tool != null && tool.OwnedBy(taskId)) reset.Add(tool);
            foreach (var value in reset) value.ResetTaskState();
            PresentLocalTasks(taskId);
            runtime.Completed = false;
            runtime.CompletionAnimationPlayed = false;
            runtime.CompletionAnimationPlays = 0;
            TaskReset?.Invoke(assignment, runtime);
            return true;
        }

        public void OnWorldChanged() => EvaluateAll();

        public void Refresh() => EvaluateAll();

        public void Advance(float seconds)
        {
            BuildRegistry();
            if (seconds > 0)
            {
                foreach (var value in objects.Values)
                    if (value is PalaceTaskObject taskObject) taskObject.AdvanceAuto(seconds);
            }
            EvaluateAll();
        }

        private void Update()
        {
            if (!started) return;
            // Auto-changing task objects integrate in their own Update; evaluating here keeps UI and events current.
            EvaluateAll();
        }

        public void EvaluateAll()
        {
            BuildRegistry();
            if (roundStarted) EnsureLocalAssignment();
            foreach (var assignment in assignments.ToArray())
                foreach (var runtime in assignment.Tasks)
                {
                    if (runtime == null || runtime.Completed) continue;
                    if (!AllConditionsMet(runtime.Definition.Conditions)) continue;
                    runtime.Completed = true;
                    runtime.CompletionEvents++;
                    CompletionEventCount++;
                    if (!runtime.Rewarded && assignment == LocalAssignment && assignment.Owner != null)
                    {
                        int index = assignment.Tasks.Count(task => task.Rewarded);
                        var sync = assignment.Owner.GetComponent<NatureCalls.Network.ItemSync>();
                        if (sync != null && sync.IsSpawned)
                        {
                            sync.ArchiveTask(index, runtime.TaskId);
                            sync.RequestPalaceReward(index);
                        }
                        else if (PalaceItem.Grant(assignment.Owner, index) is PalaceItem reward)
                            assignment.Owner.GetComponent<Input.PlayerInput>()?.ShowReward(reward);
                        if (sync == null || !sync.IsSpawned) Archive.ArchiveTracker.Local(assignment.Owner, "task:" + runtime.TaskId);
                        Audio.GameAudio.Play(Audio.Sound.Task);
                        runtime.Rewarded = true;
                        runtime.RewardIndex = index;
                    }
                    TaskCompleted?.Invoke(assignment, runtime);
                }
        }

        public bool AllConditionsMet(TaskCondition[] conditions)
        {
            if (conditions == null || conditions.Length == 0) return false;
            foreach (var condition in conditions)
            {
                if (condition == null) return false;
                if (condition.Field == "Distance" && GetObject(condition.ObjectId) is PalaceTaskMovable movable && !movable.Resting)
                    return false;
                if (!TryRead(condition.ObjectId, condition.Field, out var actual)) return false;
                if (!TaskCompareOps.Test(actual, condition.Compare, condition.Value)) return false;
            }
            return true;
        }

        public string ConditionText(TaskCondition condition)
        {
            if (condition == null) return "";
            string actualText = TryRead(condition.ObjectId, condition.Field, out var actual) ? actual.ToString("0.##") : "?";
            string label = string.IsNullOrEmpty(condition.Label) ? condition.ObjectId + "." + condition.Field : condition.Label;
            return label + " " + actualText + " / " + TaskCompareOps.Symbol(condition.Compare) + " " + condition.Value.ToString("0.##");
        }
    }
}
