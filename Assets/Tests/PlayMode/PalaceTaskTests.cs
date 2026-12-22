#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Player;
using NatureCalls.Tasks;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.Tests
{
    /// <summary>
    /// Executes every one of the 37 palace tasks through its real scene stations, tools and state objects.
    /// Each case covers: normal completion, incomplete state, wrong operation, reset and duplicate trigger.
    /// </summary>
    public sealed class PalaceTaskTests
    {
        public static IEnumerable<string> TaskIds()
        {
            yield return "BA-01"; yield return "BA-02"; yield return "BA-03"; yield return "BA-04"; yield return "BA-05";
            yield return "BA-06"; yield return "BA-07"; yield return "BA-08"; yield return "BA-09"; yield return "BA-10";
            yield return "KI-01"; yield return "KI-02"; yield return "KI-03"; yield return "KI-04"; yield return "KI-05";
            yield return "KI-06"; yield return "KI-07";
            yield return "DI-01"; yield return "DI-02"; yield return "DI-03"; yield return "DI-04"; yield return "DI-05";
            yield return "DI-06"; yield return "DI-07";
            yield return "BE-01"; yield return "BE-02"; yield return "BE-03"; yield return "BE-04"; yield return "BE-05";
            yield return "BE-06";
            yield return "HA-01"; yield return "HA-02"; yield return "HA-03"; yield return "HA-04"; yield return "HA-05";
            yield return "HA-06"; yield return "HA-07";
        }

        private Playground world;
        private Movement player;
        private PlayerInput input;
        private PalaceTaskManager manager;
        private InteractionContext Context => new InteractionContext(player, 0, false, null);

        [UnitySetUp]
        public IEnumerator Load()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Palace.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
            world = UnityEngine.Object.FindFirstObjectByType<Playground>();
            Assert.That(world, Is.Not.Null);
            player = world.OfflinePlayer;
            input = player.GetComponent<PlayerInput>();
            input.enabled = false;
            manager = UnityEngine.Object.FindFirstObjectByType<PalaceTaskManager>();
            Assert.That(manager, Is.Not.Null, "PalaceTaskManager must exist in the Palace scene.");
        }

        [Test]
        public void PalaceToolsRestOnTheirSupportAndReleaseToFloor()
        {
            var tools = UnityEngine.Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None);
            Assert.That(tools.Length, Is.EqualTo(74));
            foreach (var tool in tools)
            {
                float Bottom() => tool.GetComponentsInChildren<MeshRenderer>(true).Min(mesh => mesh.bounds.min.y);
                float homeBottom = tool.HomePosition.y;
                Assert.That(homeBottom, Is.GreaterThanOrEqualTo(tool.FloorY - .002f), tool.name);
                Assert.That(Bottom(), Is.EqualTo(homeBottom).Within(.002f), tool.name);
                tool.ApplySharedPickup(player);
                tool.ReleaseTo(tool.HomePosition + Vector3.right);
                Assert.That(Bottom(), Is.EqualTo(tool.FloorY).Within(.002f), tool.name);
                tool.ResetToHome();
                Assert.That(Bottom(), Is.EqualTo(homeBottom).Within(.002f), tool.name);
            }
        }

        [UnityTest]
        public IEnumerator PalaceDroppedToolStopsOnFloor()
        {
            AssignFiveIncluding("DI-01");
            var tool = UnityEngine.Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None)
                .First(t => t.ToolId == "napkin");
            // Napkins start on the sideboard. Drop into the aisle, clear of its colliders.
            var drop = new Vector3(tool.HomePosition.x, tool.FloorY + .6f, tool.HomePosition.z - 1.5f);
            Assert.That(Physics.Raycast(drop, Vector3.down, out var hit, 1f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore), Is.True);
            Assert.That(hit.point.y, Is.EqualTo(tool.FloorY).Within(.025f), hit.collider.name);
            tool.ApplySharedPickup(player);
            Assert.That(tool.Drop(player, drop), Is.True);
            var body = tool.GetComponent<Rigidbody>();
            Assert.That(Vector3.Distance(body.position, drop), Is.LessThan(.002f));
            yield return new WaitForSeconds(1);
            Assert.That(tool.GetComponentsInChildren<MeshRenderer>(true).Min(mesh => mesh.bounds.min.y),
                Is.EqualTo(tool.FloorY).Within(.025f), $"drop={drop} body={body.position} transform={tool.transform.position} home={tool.HomePosition}");
            tool.ResetToHome();
            Assert.That(tool.GetComponent<Collider>().isTrigger, Is.True);
        }

        [Test]
        public void TaskMeshesMatchTheInteractiveObjects()
        {
            void Check(Component part, string id)
            {
                var filters = part.GetComponentsInChildren<MeshFilter>(true);
                Assert.That(filters, Is.Not.Empty, id);
                foreach (var filter in filters)
                {
                    Assert.That(filter.sharedMesh, Is.Not.Null, id);
                    var materials = filter.GetComponent<MeshRenderer>().sharedMaterials;
                    Assert.That(materials.Length, Is.GreaterThanOrEqualTo(filter.sharedMesh.subMeshCount), id);
                    Assert.That(materials.All(m => m != null && m.shader.isSupported), Is.True, id);
                }
            }
            foreach (var fixture in UnityEngine.Object.FindObjectsByType<PalaceTaskObject>(FindObjectsSortMode.None))
            {
                Check(fixture, fixture.ObjectId);
                foreach (var visual in fixture.Visuals) Check(visual.Target.transform, fixture.ObjectId + "_state");
            }
            foreach (var tool in UnityEngine.Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None))
                Check(tool, tool.ToolId);
            foreach (var prop in UnityEngine.Object.FindObjectsByType<PalaceTaskMovable>(FindObjectsSortMode.None))
                Check(prop, prop.ObjectId);
        }

        [Test]
        public void PalaceStationFixturesUseModelVisualsInsteadOfBlocks()
        {
            var fixtures = UnityEngine.Object.FindObjectsByType<PalaceTaskObject>(FindObjectsSortMode.None);
            Assert.That(fixtures, Is.Not.Empty);
            foreach (var fixture in fixtures)
            {
                Assert.That(fixture.transform.Find("Station base"), Is.Null, fixture.ObjectId + " must not use a primitive support block");
                var meshes = fixture.GetComponentsInChildren<MeshFilter>(true);
                Assert.That(meshes.Length, Is.GreaterThan(0), fixture.ObjectId + " needs a real model mesh");
                Assert.That(meshes.All(mesh => mesh.sharedMesh == null || mesh.sharedMesh.name != "Cube"), Is.True, fixture.ObjectId + " uses a primitive cube");
                Assert.That(fixture.GetComponentsInChildren<Renderer>(true).Any(renderer => renderer.enabled), Is.True, fixture.ObjectId + " has no visible renderer");
            }
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Match.End();
            var scene = SceneManager.GetSceneByPath("Assets/Scenes/Palace.unity");
            if (!scene.isLoaded) yield break;
            if (SceneManager.sceneCount == 1) SceneManager.CreateScene("Task test cleanup");
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        private void PlaceNear(Component target)
        {
            var station = target.GetComponentInParent<PalaceTaskStation>();
            float floorY;
            if (station != null) floorY = station.FloorY;
            else if (target is PalaceTaskTool tool) floorY = tool.FloorY;
            else if (target is PalaceTaskMovable movable) floorY = movable.FloorY;
            else floorY = target.transform.position.y;
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            var at = target.transform.position;
            player.transform.SetPositionAndRotation(new Vector3(at.x, floorY, at.z), Quaternion.identity);
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        private void ReleaseHeld()
        {
            var held = Item.FindCarriedBy(player);
            if (held == null) return;
            var at = new Vector3(player.transform.position.x + .55f, player.transform.position.y + .05f, player.transform.position.z);
            held.ApplySharedRest(at, held.transform.rotation);
            Physics.SyncTransforms();
        }

        private Dictionary<string, float> Snapshot(TaskDefinitionData definition)
        {
            var result = new Dictionary<string, float>();
            foreach (var condition in definition.Conditions)
            {
                string key = condition.ObjectId + "." + condition.Field;
                Assert.That(manager.TryRead(condition.ObjectId, condition.Field, out var value), Is.True, "Missing condition field " + key);
                result[key] = value;
            }
            return result;
        }

        private void AssertSnapshot(Dictionary<string, float> expected, TaskDefinitionData definition, string context)
        {
            foreach (var pair in expected)
            {
                var condition = definition.Conditions.First(c => c.ObjectId + "." + c.Field == pair.Key);
                Assert.That(manager.TryRead(condition.ObjectId, condition.Field, out var actual), Is.True, context + " missing " + pair.Key);
                Assert.That(actual, Is.EqualTo(pair.Value).Within(.0001f), context + " field " + pair.Key);
            }
        }

        private void Equip(string taskId, string toolId)
        {
            if (string.IsNullOrEmpty(toolId)) { ReleaseHeld(); return; }
            var tool = manager.Supply(taskId, toolId);
            Assert.That(tool, Is.Not.Null, taskId + " missing " + toolId);
            Assert.That(tool.Stored, Is.False, taskId + " supply hidden " + toolId);
            if (tool.PickedUpBy == player) return;
            ReleaseHeld();
            if (tool.PickupContainer != null && tool.transform.IsChildOf(tool.PickupContainer.transform) && !tool.PickupContainer.IsOpen)
            {
                PlaceNear(tool.PickupContainer);
                Assert.That(tool.PickupContainer.Perform(Context), Is.True, taskId + " cabinet");
            }
            PlaceNear(tool);
            Assert.That(tool.Pickup(player), Is.True, taskId + " could not pick up " + toolId);
        }

        private void ExecuteAction(string taskId, TaskStep step)
        {
            Assert.That(step.Kind, Is.EqualTo(TaskStepKind.Action));
            var target = manager.GetObject(step.ObjectId) as PalaceTaskObject;
            Assert.That(target, Is.Not.Null, taskId + " missing action target " + step.ObjectId);
            Equip(taskId, step.ToolId);
            PlaceNear(target);
            var expected = target.Rules.First(rule => rule.RuleId == step.RuleId);
            int previous = target.Uses(expected);
            Assert.That(target.Prompt(Context), Does.Contain(string.IsNullOrEmpty(step.ToolId) ? "按住 E" : "按住 F"), taskId);
            bool performed = target.Perform(Context);
            Assert.That(target.Uses(expected), Is.EqualTo(previous + 1), taskId + " " + step.RuleId);
            Assert.That(performed, Is.True, $"{taskId}: rule {step.RuleId} on {step.ObjectId} with tool '{step.ToolId}' failed. State: " + StateDump(taskId));
        }

        private void ExecuteMove(string taskId, TaskStep step)
        {
            Assert.That(step.Kind, Is.EqualTo(TaskStepKind.Move));
            var movable = UnityEngine.Object.FindObjectsByType<PalaceTaskMovable>(FindObjectsSortMode.None).FirstOrDefault(value => value.ObjectId == step.ObjectId);
            Assert.That(movable, Is.Not.Null, taskId + " missing movable " + step.ObjectId);
            ReleaseHeld();
            PlaceNear(movable);
            Assert.That(movable.Pickup(player), Is.True, taskId + " could not pick up movable " + step.ObjectId);
            var shape = movable.GetComponent<BoxCollider>();
            var half = Vector3.Scale(shape.size, movable.transform.lossyScale) * .5f;
            var distance = Mathf.Max(.78f, Mathf.Max(half.x, half.z) + .51f);
            var stand = movable.TargetPosition - movable.TargetRotation * Vector3.forward * distance;
            stand.y = movable.FloorY;
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.SetPositionAndRotation(stand, movable.TargetRotation);
            controller.enabled = true;
            Physics.SyncTransforms();
            Assert.That(movable.Place(player), Is.True, taskId + " placement blocked: " + step.ObjectId);
            Physics.SyncTransforms();
            manager.Refresh();
        }

        private void ExecuteSteps(string taskId, TaskDefinitionData definition, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var step = definition.Steps[i];
                if (step.Kind == TaskStepKind.Action) ExecuteAction(taskId, step);
                else if (step.Kind == TaskStepKind.Move) ExecuteMove(taskId, step);
                else if (step.Kind == TaskStepKind.Wait) manager.Advance(step.WaitSeconds);
                else Assert.Fail("Unknown step kind");
            }
            manager.Refresh();
        }

        private string StateDump(string taskId)
        {
            var values = new List<string>();
            foreach (var taskObject in UnityEngine.Object.FindObjectsByType<PalaceTaskObject>(FindObjectsSortMode.None).Where(value => value.OwnedBy(taskId)))
                foreach (var field in taskObject.Fields)
                    values.Add(taskObject.ObjectId + "." + field.Name + "=" + taskObject.Value(field.Name));
            return string.Join(", ", values);
        }

        private void AssertSceneToolsAndPropsRestored(string taskId)
        {
            foreach (var tool in UnityEngine.Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None).Where(value => value.OwnedBy(taskId)))
            {
                Assert.That(tool.Installed, Is.False, taskId + " tool still installed: " + tool.name);
                Assert.That(tool.IsPickedUp, Is.False, taskId + " tool still held: " + tool.name);
                Assert.That(Vector3.Distance(tool.transform.position, tool.HomePosition), Is.LessThan(.03f), taskId + " tool not at home: " + tool.name);
                if (tool.Stored)
                {
                    Assert.That(manager.Supply(taskId, tool.ToolId).Stored, Is.False, taskId + " missing original");
                    continue;
                }
                Assert.That(tool.GetComponentsInChildren<Collider>(true).All(value => value.enabled), Is.True, taskId + " tool collider disabled: " + tool.name);
                Assert.That(tool.GetComponentsInChildren<Renderer>(true).All(value => value.enabled), Is.True, taskId + " tool hidden: " + tool.name);
            }
            foreach (var movable in UnityEngine.Object.FindObjectsByType<PalaceTaskMovable>(FindObjectsSortMode.None).Where(value => value.OwnedBy(taskId)))
            {
                Assert.That(movable.IsPickedUp, Is.False, taskId + " movable still held: " + movable.name);
                Assert.That(Vector3.Distance(movable.transform.position, movable.HomePosition), Is.LessThan(.03f), taskId + " movable not at home: " + movable.name);
                Assert.That(Quaternion.Angle(movable.transform.rotation, movable.HomeRotation), Is.LessThan(1f), taskId + " movable rotation not reset: " + movable.name);
            }
            foreach (var taskObject in UnityEngine.Object.FindObjectsByType<PalaceTaskObject>(FindObjectsSortMode.None).Where(value => value.OwnedBy(taskId)))
                foreach (var field in taskObject.Fields)
                    Assert.That(taskObject.Value(field.Name), Is.EqualTo(field.Initial).Within(.0001f), $"{taskId} field {taskObject.ObjectId}.{field.Name} was not reset");
        }

        [UnityTest]
        public IEnumerator AllThirtySevenTaskDefinitionsBindToSceneStationsAndFields()
        {
            Assert.That(manager.TotalCount, Is.EqualTo(37));
            Assert.That(manager.ValidateDefinitions(out var error), Is.True, error);
            var ids = manager.Catalog.Definitions.Select(definition => definition.TaskId).ToArray();
            Assert.That(ids.Distinct().Count(), Is.EqualTo(37));
            var local = manager.LocalAssignment;
            Assert.That(local, Is.Not.Null, "The local player must receive five tasks at round start.");
            Assert.That(local.Tasks.Length, Is.EqualTo(5));
            Assert.That(local.Tasks.Select(task => task.Definition.TaskId).Distinct().Count(), Is.EqualTo(5));
            foreach (var taskDefinition in manager.Catalog.Definitions)
            {
                var definition = taskDefinition;
                Assert.That(definition.Conditions.Length, Is.GreaterThan(0), definition.TaskId);
                Assert.That(definition.Steps.Length, Is.GreaterThan(0), definition.TaskId);
                Assert.That(definition.Description, Is.Not.Empty, definition.TaskId);
                var station = UnityEngine.Object.FindObjectsByType<PalaceTaskStation>(FindObjectsSortMode.None).FirstOrDefault(value => value.TaskId == definition.TaskId);
                Assert.That(station, Is.Not.Null, definition.TaskId + " station missing");
                var hasSceneProp = UnityEngine.Object.FindObjectsByType<PalaceTaskObject>(FindObjectsSortMode.None).Any(value => value.OwnedBy(definition.TaskId)) ||
                    UnityEngine.Object.FindObjectsByType<PalaceTaskMovable>(FindObjectsSortMode.None).Any(value => value.OwnedBy(definition.TaskId));
                Assert.That(hasSceneProp, Is.True, definition.TaskId + " has no scene prop");
                foreach (var step in definition.Steps)
                {
                    if (step.Kind == TaskStepKind.Action)
                    {
                        var target = manager.GetObject(step.ObjectId) as PalaceTaskObject;
                        Assert.That(target, Is.Not.Null, definition.TaskId + " step target missing " + step.ObjectId);
                        Assert.That(target.Rules.Any(rule => rule.RuleId == step.RuleId), Is.True, definition.TaskId + " rule missing " + step.RuleId);
                        if (!string.IsNullOrEmpty(step.ToolId))
                            Assert.That(UnityEngine.Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None).Any(tool => tool.ToolId == step.ToolId && tool.OwnedBy(definition.TaskId)), Is.True, definition.TaskId + " tool missing " + step.ToolId);
                    }
                    else if (step.Kind == TaskStepKind.Move)
                        Assert.That(UnityEngine.Object.FindObjectsByType<PalaceTaskMovable>(FindObjectsSortMode.None).Any(value => value.ObjectId == step.ObjectId && value.OwnedBy(definition.TaskId)), Is.True, definition.TaskId + " movable missing " + step.ObjectId);
                }
            }
            yield return null;
        }

        private PalaceTaskAssignment AssignFiveIncluding(string taskId, int seed = 4321)
        {
            var others = manager.Catalog.Definitions
                .Where(definition => definition != null && definition.TaskId != taskId)
                .Select(definition => definition.TaskId)
                .Take(4);
            var five = new[] { taskId }.Concat(others).ToArray();
            Assert.That(five.Length, Is.EqualTo(5));
            return manager.BeginRoundWithTasks(PalaceTaskManager.LocalPlayerId, player, five, seed);
        }

        [UnityTest]
        public IEnumerator EveryAssignmentProjectsItsFirstActionAndHidesTheOldSign()
        {
            var view = UnityEngine.Object.FindFirstObjectByType<PalaceTaskView>();
            var camera = view.Canvas.worldCamera;
            var stations = UnityEngine.Object.FindObjectsByType<PalaceTaskStation>(FindObjectsSortMode.None);
            var label = view.Canvas.transform.Find("Task instruction").GetComponent<UnityEngine.UI.Text>();
            var original = new Pose(camera.transform.position, camera.transform.rotation);
            try
            {
                foreach (var definition in manager.Catalog.Definitions)
                {
                    var id = definition.TaskId;
                    AssignFiveIncluding(id);
                    view.Refresh();
                    var station = stations.Single(s => s.TaskId == id);
                    Assert.That(station.transform.Find("Task id " + id), Is.Null, id);
                    if (id == "BE-01" || id == "BE-02")
                    {
                        var fixture = station.GetComponentInChildren<PalaceTaskObject>();
                        Assert.That(fixture.transform.Find("Model").GetComponentInChildren<Renderer>(true).enabled, Is.True, id);
                        Assert.That(fixture.GetComponent<Collider>().enabled, Is.True, id);
                        Assert.That(fixture.transform.Find("Station base"), Is.Null, id);
                        foreach (var visual in fixture.Visuals)
                            Assert.That(visual.Target.GetComponentInChildren<MeshFilter>(true).sharedMesh, Is.Not.Null, id);
                    }
                    var first = definition.Steps[0];
                    var target = (Component)manager.GetObject(first.ObjectId);
                    var point = target.transform.position;
                    camera.transform.position = point + new Vector3(0, .5f, -1.2f);
                    camera.transform.LookAt(point);
                    view.SendMessage("LateUpdate");
                    Assert.That(view.SelectedId, Is.Null);
                    Assert.That(label.enabled, Is.False);
                    view.SelectRow(0);
                    view.SendMessage("LateUpdate");
                    Assert.That(view.SelectedId, Is.EqualTo(id));
                    Assert.That(label.enabled, Is.False);
                    view.ToggleLocation();
                    view.SendMessage("LateUpdate");
                    Assert.That(label.isActiveAndEnabled, Is.True, $"{id} locating={view.Locating} point={camera.WorldToViewportPoint(point)}");
                    Assert.That(label.text, Does.Contain(definition.TaskName).And.Not.Contain("按住"), id);
                    view.TogglePanel();
                    view.SendMessage("LateUpdate");
                    Assert.That(view.Folded && !view.Locating && !label.enabled, Is.True, id);
                    view.TogglePanel();
                    view.ToggleLocation();
                    Assert.That(label.raycastTarget, Is.False, id);
                    view.ToggleLocation();
                    view.SendMessage("LateUpdate");
                    Assert.That(label.enabled, Is.False);
                    view.ToggleLocation();
                    view.SelectRow(0);
                    Assert.That(view.Locating, Is.False);
                    Assert.That(view.SelectedId, Is.Null);
                }
            }
            finally { camera.transform.SetPositionAndRotation(original.position, original.rotation); }
            yield return null;
        }

        [Test]
        public void BinRevealsItsBagAndRejectsEarlyDisposal()
        {
            AssignFiveIncluding("BA-08");
            var bag = (PalaceTaskTool)manager.Supply("BA-08", "bag_full");
            PlaceNear(bag);
            Assert.That(bag.CanPickupForHand(player), Is.False);
            var steps = manager.GetDefinition("BA-08").Steps;
            ExecuteAction("BA-08", steps[0]);
            Equip("BA-08", "bag_full");
            var disposal = (PalaceTaskObject)manager.GetObject("ba08_disposal");
            PlaceNear(disposal);
            Assert.That(disposal.Perform(Context), Is.False);
            Assert.That(bag.Installed, Is.False);
            foreach (var step in steps.Skip(1)) ExecuteAction("BA-08", step);
            Assert.That(manager.GetTask("BA-08").Completed, Is.True);
        }

        [UnityTest]
        public IEnumerator JournalTracksRepeatedStrokesAndResetsWithoutGivingAwayTheTool()
        {
            const string id = "BA-01";
            var runtime = AssignFiveIncluding(id).GetTask(id);
            var view = UnityEngine.Object.FindFirstObjectByType<PalaceTaskView>();
            view.Refresh();
            view.SelectRow(0);
            yield return null;
            var first = view.PanelRect.Find("Goal 0/Done").GetComponent<UnityEngine.UI.Image>();
            var second = view.PanelRect.Find("Goal 1/Done").GetComponent<UnityEngine.UI.Image>();
            var clue = view.PanelRect.Find("Clue").GetComponent<UnityEngine.UI.Text>();
            Assert.That(clue.text, Does.Contain("北角").And.Not.Contain("detergent"));
            Assert.That(first.enabled, Is.False);
            ExecuteSteps(id, runtime.Definition, 3);
            yield return null;
            Assert.That(first.enabled, Is.True);
            Assert.That(second.enabled, Is.False);
            ExecuteAction(id, runtime.Definition.Steps[3]);
            yield return null;
            Assert.That(second.enabled, Is.True);
            view.TogglePanel();
            yield return null;
            Assert.That(second.gameObject.activeInHierarchy, Is.False);
            view.TogglePanel();
            yield return null;
            Assert.That(second.isActiveAndEnabled, Is.True);
            manager.ResetTask(id);
            yield return null;
            Assert.That(first.enabled || second.enabled, Is.False);
        }

        private IEnumerator RunTaskChecks(string taskId)
        {
            Assert.That(manager.ValidateDefinitions(out var validationError), Is.True, validationError);
            var assignment = AssignFiveIncluding(taskId);
            var runtime = assignment.GetTask(taskId);
            Assert.That(runtime, Is.Not.Null, taskId + " is not in the player's assigned tasks.");
            var definition = runtime.Definition;
            Assert.That(manager.ResetTask(taskId), Is.True);
            manager.Refresh();
            Assert.That(manager.AllConditionsMet(definition.Conditions), Is.False, taskId + " initial state must not already be complete.");
            Assert.That(runtime.Completed, Is.False, taskId);
            var initialSnapshot = Snapshot(definition);
            int completedEvents = 0;
            Action<PalaceTaskAssignment, PalaceTaskRuntime> handler = (who, completed) =>
            {
                if (who == assignment && completed.Definition != null && completed.Definition.TaskId == taskId) completedEvents++;
            };
            manager.TaskCompleted += handler;
            try
            {
                // 1. Normal completion through actual station rules and physical props.
                ExecuteSteps(taskId, definition, definition.Steps.Length);
                Assert.That(manager.AllConditionsMet(definition.Conditions), Is.True, taskId + " conditions not met after solution: " + StateDump(taskId));
                Assert.That(runtime.Completed, Is.True, taskId);
                Assert.That(completedEvents, Is.EqualTo(1), taskId + " completion must fire once.");
                yield return null;

                // Task HUD shows the assigned five-task row and completion feedback.
                var view = UnityEngine.Object.FindFirstObjectByType<PalaceTaskView>();
                Assert.That(view, Is.Not.Null, "PalaceTaskView missing");
                view.Refresh();
                var row = view.Rows.FirstOrDefault(value => value.TaskId == taskId);
                Assert.That(row, Is.Not.Null, taskId + " row missing from the five-task HUD");
                Assert.That(row.TaskName, Is.EqualTo(definition.TaskName));
                Assert.That(row.TaskArea, Is.EqualTo(definition.Area));
                Assert.That(row.Completed, Is.True);
                Assert.That(row.Checked, Is.True);
                Assert.That(row.AnimationPlays, Is.EqualTo(1));

                // 5. Repeated evaluation / extra actions do not fire duplicate completion events.
                manager.Refresh();
                manager.Refresh();
                manager.Advance(.25f);
                yield return null;
                Assert.That(completedEvents, Is.EqualTo(1), taskId + " duplicate completion event.");
                Assert.That(runtime.CompletionEvents, Is.EqualTo(1), taskId);

                // 4. Reset restores every field, tool, movable and task state, then can complete again.
                Assert.That(manager.ResetTask(taskId), Is.True);
                Assert.That(runtime.Completed, Is.False, taskId + " reset must clear completion.");
                Assert.That(completedEvents, Is.EqualTo(1), taskId + " reset must not fire a completion event.");
                Assert.That(manager.AllConditionsMet(definition.Conditions), Is.False, taskId + " reset initial state must not be complete.");
                AssertSnapshot(initialSnapshot, definition, taskId + " reset condition");
                AssertSceneToolsAndPropsRestored(taskId);
                ExecuteSteps(taskId, definition, definition.Steps.Length);
                Assert.That(runtime.Completed, Is.True, taskId + " cannot be completed again after reset: " + StateDump(taskId));
                Assert.That(completedEvents, Is.EqualTo(2), taskId + " completion event after reset.");

                // 2. Incomplete state: omitting the final necessary step must be rejected.
                Assert.That(manager.ResetTask(taskId), Is.True);
                ExecuteSteps(taskId, definition, definition.Steps.Length - 1);
                Assert.That(manager.AllConditionsMet(definition.Conditions), Is.False, taskId + " incomplete solution should not satisfy all conditions.");
                Assert.That(runtime.Completed, Is.False, taskId + " incomplete solution must not complete.");
                Assert.That(completedEvents, Is.EqualTo(2), taskId + " incomplete solution fired completion.");
                yield return null;
                view.Refresh();
                var incompleteRow = view.Rows.FirstOrDefault(value => value.TaskId == taskId);
                Assert.That(incompleteRow, Is.Not.Null);
                Assert.That(incompleteRow.Completed, Is.False, taskId + " incomplete task marked done in UI");
                Assert.That(incompleteRow.Checked, Is.False, taskId + " incomplete checkbox checked");

                // 3. Wrong operation: wrong tool or out-of-order hand action must be rejected without changing state.
                Assert.That(manager.ResetTask(taskId), Is.True);
                var toolStep = definition.Steps.FirstOrDefault(step => step.Kind == TaskStepKind.Action && !string.IsNullOrEmpty(step.ToolId));
                if (toolStep != null)
                {
                    var target = (PalaceTaskObject)manager.GetObject(toolStep.ObjectId);
                    ReleaseHeld();
                    var wrongTool = UnityEngine.Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None)
                        .First(tool => tool != null && !tool.Stored && tool.ToolId != toolStep.ToolId && !tool.Installed && !tool.OwnedBy(taskId) && tool.gameObject.activeInHierarchy);
                    PlaceNear(wrongTool);
                    Assert.That(wrongTool.Pickup(player), Is.True, taskId + " could not pick wrong tool for negative test.");
                    PlaceNear(target);
                    var before = Snapshot(definition);
                    Assert.That(target.TryRule(toolStep.RuleId, Context), Is.False, taskId + " accepted wrong tool " + wrongTool.ToolId + " for " + toolStep.RuleId);
                    AssertSnapshot(before, definition, taskId + " after wrong tool");
                    wrongTool.ResetToHome();
                }
                else
                {
                    var lastAction = definition.Steps.LastOrDefault(step => step.Kind == TaskStepKind.Action);
                    if (lastAction != null)
                    {
                        var target = (PalaceTaskObject)manager.GetObject(lastAction.ObjectId);
                        ReleaseHeld();
                        PlaceNear(target);
                        var before = Snapshot(definition);
                        Assert.That(target.TryRule(lastAction.RuleId, Context), Is.False, taskId + " accepted out-of-order rule " + lastAction.RuleId);
                        AssertSnapshot(before, definition, taskId + " after out-of-order operation");
                    }
                    else
                    {
                        var moveStep = definition.Steps.First(step => step.Kind == TaskStepKind.Move);
                        var movable = UnityEngine.Object.FindObjectsByType<PalaceTaskMovable>(FindObjectsSortMode.None).First(value => value.ObjectId == moveStep.ObjectId);
                        ReleaseHeld();
                        PlaceNear(movable);
                        Assert.That(movable.Pickup(player), Is.True);
                        var wrongPosition = movable.TargetPosition + Vector3.right * (movable.PositionTolerance * 3f + .5f);
                        var wrongRotation = movable.TargetRotation * Quaternion.Euler(0, movable.RotationTolerance * 3f + 30f, 0);
                        movable.ApplySharedRest(wrongPosition, wrongRotation);
                        manager.Refresh();
                        Assert.That(manager.AllConditionsMet(definition.Conditions), Is.False, taskId + " wrong placement must not satisfy conditions.");
                    }
                }
                Assert.That(runtime.Completed, Is.False, taskId + " wrong operation completed the task.");
                Assert.That(completedEvents, Is.EqualTo(2), taskId + " wrong operation fired completion.");
                // Leave the scene clean for the next case.
                Assert.That(manager.ResetTask(taskId), Is.True);
                ReleaseHeld();
            }
            finally
            {
                manager.TaskCompleted -= handler;
            }
        }

        [Test]
        public void NewRoundRestoresConsumedToolsWithoutObjectIds()
        {
            const string id = "BA-03";
            AssignFiveIncluding(id);
            var definition = manager.GetDefinition(id);
            ExecuteSteps(id, definition, definition.Steps.Length);
            var roll = UnityEngine.Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None)
                .Single(tool => tool.OwnedBy(id) && tool.ToolId == "paper_roll");
            Assert.That(roll.Installed, Is.True);
            manager.BeginNewRound(123);
            Assert.That(roll.Installed, Is.False);
            Assert.That(roll.Stored, Is.EqualTo(manager.GetTask(id) == null));
            AssignFiveIncluding(id);
            Assert.That(roll.GetComponent<Collider>().enabled, Is.True);
            Assert.That(roll.transform.position, Is.EqualTo(roll.HomePosition));
        }

        [Test]
        public void PalaceItemsCabinetsKeyAndDoses()
        {
            var stock = UnityEngine.Object.FindObjectsByType<PalaceItem>(FindObjectsSortMode.None)
                .Where(item => !item.Reward).ToArray();
            Assert.That(stock.Select(i => i.Spec.model).Distinct().Count(), Is.EqualTo(6));
            foreach (var item in stock)
            {
                Assert.That(item.GetComponent<Rigidbody>().isKinematic);
                Assert.That(item.GetComponent<Collider>().enabled);
                Assert.That(item.PickupContainer.Locked, Is.EqualTo(item.Spec.move > 0 || item.Spec.release > 0));
                Assert.That(item.PickupContainer.Shape.bounds.Contains(item.GetComponent<Renderer>().bounds.center), item.name);
                PlaceNear(item);
                Assert.That(item.CanPickup(player), Is.False);
            }
            var key = stock.First(i => i.Spec.model == "Key");
            var coffee = stock.First(i => i.Spec.model == "Coffee");
            var cabinet = coffee.PickupContainer;
            PlaceNear(key.PickupContainer);
            Assert.That(key.PickupContainer.Perform(Context));
            Assert.That(key.Pickup(player));
            Assert.That(key.RemainingUses, Is.EqualTo(2));
            Assert.That(key.Use(player, cabinet, true), Is.False, "remote use");
            PlaceNear(cabinet);
            Assert.That(cabinet.Perform(Context), Is.False);
            Assert.That(key.Use(player, cabinet, true));
            Assert.That(key.RemainingUses, Is.EqualTo(1));
            Assert.That(cabinet.IsOpen);
            Assert.That(key.Use(player, cabinet, false), Is.False);
            Assert.That(key.Stored, Is.False);
            Assert.That(coffee.Pickup(player, HandSide.Left));
            Assert.That(coffee.Use(player, null, false));
            Assert.That(coffee.Use(player, null, false), Is.False);
            Assert.That(player.PalaceEffects.Move(Time.time), Is.EqualTo(1.2f).Within(.001));
            Assert.That(cabinet.Perform(Context));
            Assert.That(key.Use(player, cabinet, false));
            Assert.That(cabinet.Locked && key.Stored);
            Assert.That(key.CanPickup(player), Is.False);
        }

        [Test]
        public void PalaceItemsStallAndCabinetShareKeyCharges()
        {
            var stock = UnityEngine.Object.FindObjectsByType<PalaceItem>(FindObjectsSortMode.None)
                .Where(i => !i.Reward).ToArray();
            var key = stock.First(i => i.Spec.model == "Key");
            key.Take(player);
            var root = new GameObject("Test stall");
            root.SetActive(false);
            try
            {
                root.transform.position = player.transform.position;
                var stall = root.AddComponent<StallDoor>();
                stall.DoorLeaf = new GameObject("Leaf").transform;
                stall.DoorLeaf.SetParent(root.transform, false);
                stall.DoorColliderPivot = new GameObject("Pivot").transform;
                stall.DoorColliderPivot.SetParent(root.transform, false);
                var panel = stall.DoorColliderPivot.gameObject.AddComponent<BoxCollider>();
                root.SetActive(true);
                Assert.That(key.Use(player, stall, false));
                Assert.That(stall.State, Is.EqualTo(StallDoorState.Locked));
                Assert.That(panel.enabled);
                var cabinet = stock.First(i => i.Spec.model == "Laxative").PickupContainer;
                PlaceNear(cabinet);
                Assert.That(key.Use(player, cabinet, true));
                Assert.That(key.RemainingUses, Is.Zero);
                Assert.That(cabinet.IsOpen && key.Stored);
                var spare = PalaceItem.Grant(player, 0);
                spare.Take(player);
                PlaceNear(stall);
                Assert.That(spare.Use(player, stall, true));
                Assert.That(stall.State, Is.EqualTo(StallDoorState.Open));
                Assert.That(panel.enabled, Is.False);
                Assert.That(spare.Stored, Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static readonly string[] Doses = { "Laxative", "Relief" };

        [UnityTest]
        public IEnumerator PalaceItemsDoseChangesRealReleaseTimer([ValueSource(nameof(Doses))] string model)
        {
            var dose = UnityEngine.Object.FindObjectsByType<PalaceItem>(FindObjectsSortMode.None)
                .First(i => !i.Reward && i.Spec.model == model);
            dose.Take(player);
            Assert.That(dose.Use(player, null, false));
            Transit.Ready(player);
            float scale = model == "Laxative" ? 1.3f : .75f;
            var appearance = player.GetComponent<PlayerAppearance>();
            appearance.LowerPants();
            Assert.That(input.TryToilet(), Is.False, "Release must wait for the clothing animation.");
            yield return new WaitForSeconds(.75f);
            Assert.That(appearance.PantsReady, Is.True);
            Assert.That(input.TryToilet());
            Assert.That(input.IsToileting);
            Assert.That(input.ReleaseDuration, Is.EqualTo(PlayerInput.BowelSeconds / scale).Within(.001f));
        }

        [Test]
        public void PalaceItemsEffectsRenewCancelClampAndExpire()
        {
            var effects = new PalaceEffects();
            var config = PalaceItemConfig.Current;
            PalaceItemSpec Spec(string model) => config.items.Single(s => s.model == model);
            effects.Apply(Spec("Calm"), 0);
            Assert.That(effects.Move(1), Is.EqualTo(.85f).Within(.001));
            effects.Apply(Spec("Coffee"), 2);
            Assert.That(effects.Move(3), Is.EqualTo(1));
            effects.Apply(Spec("Laxative"), 3);
            effects.Apply(Spec("Laxative"), 6);
            Assert.That(effects.Release(15), Is.EqualTo(1.3f).Within(.001));
            Assert.That(effects.Release(16), Is.EqualTo(1));
            effects.Apply(Spec("Relief"), 17);
            Assert.That(effects.Release(18), Is.EqualTo(.75f));
            effects.Apply(new PalaceItemSpec { move = 5, release = -5, seconds = 1 }, 30);
            Assert.That(effects.Move(30), Is.EqualTo(config.maxScale));
            Assert.That(effects.Release(30), Is.EqualTo(config.minScale).Within(.001));
            Assert.That(effects.Move(31), Is.EqualTo(1));
        }

        [Test]
        public void PalaceItemsBathRefreshOnlyResetsItsOwnStateAndRewardsOnce()
        {
            manager.BeginRoundWithTasks(0, player, new[] { "BA-09", "BA-03", "BA-01", "BA-02", "BA-04" });
            var tub = (PalaceTaskObject)manager.GetObject("ba09_tub");
            var stain = tub.Visuals.Single().Target;
            int Rewards() => UnityEngine.Object.FindObjectsByType<PalaceItem>(FindObjectsSortMode.None)
                .Count(item => item.Reward && !item.Stored);
            foreach (string id in new[] { "BA-03", "BA-09" })
            {
                var definition = manager.GetDefinition(id);
                ExecuteSteps(id, definition, definition.Steps.Length);
            }
            Assert.That(stain.activeSelf, Is.False);
            Assert.That(Rewards(), Is.EqualTo(2));
            var unrelated = manager.GetDefinition("BA-03");
            var before = Snapshot(unrelated);
            for (int i = 0; i < 2; i++)
            {
                Assert.That(manager.ResetTask("BA-09"));
                manager.Refresh();
                Assert.That(tub.Value("DirtLevel"), Is.EqualTo(100));
                Assert.That(tub.Value("WaterLevel"), Is.Zero);
                Assert.That(stain.activeInHierarchy, Is.True);
                Assert.That(stain.GetComponentsInChildren<MeshRenderer>().Any(part => part.enabled && !part.forceRenderingOff), Is.True);
                var stainParts = stain.GetComponentsInChildren<MeshRenderer>();
                var stainBounds = stainParts[0].bounds;
                foreach (var part in stainParts) stainBounds.Encapsulate(part.bounds);
                Assert.That(Vector3.Distance(stainBounds.center, tub.transform.position), Is.LessThan(.4f));
                Assert.That(Snapshot(unrelated), Is.EquivalentTo(before));
                Assert.That(manager.GetTask("BA-03").Completed);
            }
            var bath = manager.GetDefinition("BA-09");
            ExecuteSteps("BA-09", bath, bath.Steps.Length);
            Assert.That(Rewards(), Is.EqualTo(2));
        }

        [Test]
        public void LateBathShutoffStillRequiresClosingTheTap()
        {
            const string id = "BA-09";
            AssignFiveIncluding(id);
            var definition = manager.GetDefinition(id);
            ExecuteSteps(id, definition, definition.Steps.Length - 1);
            manager.Advance(30f);
            Assert.That(manager.GetTask(id).Completed, Is.False);
            ExecuteAction(id, definition.Steps.Last());
            Assert.That(manager.GetTask(id).Completed, Is.True);
        }

        private void StandAtStationAndLook(string taskId, Component target)
        {
            var station = UnityEngine.Object.FindObjectsByType<PalaceTaskStation>(FindObjectsSortMode.None).First(value => value.TaskId == taskId);
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = new Vector3(target.transform.position.x - .75f,station.FloorY,target.transform.position.z);
            player.LookAt(target is PalaceTaskObject taskObject ? taskObject.AimPoint : target.transform.position);
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator PalaceTaskBA01CanBeDrivenThroughExistingPlayerInputAndInteractionRegistry()
        {
            const string taskId = "BA-01";
            AssignFiveIncluding(taskId);
            Assert.That(manager.ResetTask(taskId), Is.True);
            var toilet = (PalaceTaskObject)manager.GetObject("ba01_toilet");
            PalaceTaskTool Find(string toolId) => UnityEngine.Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None)
                .First(value => value.ToolId == toolId && value.OwnedBy(taskId) && !value.Installed);
            void Use(Component target)
            {
                StandAtStationAndLook(taskId, target);
                input.RefreshFocus();
                Assert.That(input.Focus, Is.SameAs(target), "Existing crosshair should target " + target.name);
                Assert.That(input.TryInteract(), Is.True, "Existing PlayerInput interaction failed for " + target.name);
            }

            var detergent = Find("detergent");
            Use(detergent);
            Assert.That(Item.FindCarriedBy(player), Is.SameAs(detergent));
            Use(toilet);
            Assert.That(toilet.Value("AgentApplied"), Is.EqualTo(1));
            ReleaseHeld();

            var brush = Find("toilet_brush");
            Use(brush);
            for (int i = 0; i < 3; i++) Use(toilet);
            Assert.That(toilet.Value("DirtLevel"), Is.EqualTo(0));
            ReleaseHeld();
            Use(toilet);
            Assert.That(toilet.Value("FlushSucceeded"), Is.EqualTo(1));
            manager.Refresh();
            Assert.That(manager.GetTask(taskId).Completed, Is.True);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PalaceTask_BA_01_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BA-01");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BA_02_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BA-02");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BA_03_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BA-03");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BA_04_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BA-04");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BA_05_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BA-05");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BA_06_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BA-06");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BA_07_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BA-07");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BA_08_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BA-08");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BA_09_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BA-09");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BA_10_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BA-10");
        }

        [UnityTest]
        public IEnumerator PalaceTask_KI_01_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("KI-01");
        }

        [UnityTest]
        public IEnumerator PalaceTask_KI_02_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("KI-02");
        }

        [UnityTest]
        public IEnumerator PalaceTask_KI_03_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("KI-03");
        }

        [UnityTest]
        public IEnumerator PalaceTask_KI_04_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("KI-04");
        }

        [UnityTest]
        public IEnumerator PalaceTask_KI_05_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("KI-05");
        }

        [UnityTest]
        public IEnumerator PalaceTask_KI_06_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("KI-06");
        }

        [UnityTest]
        public IEnumerator PalaceTask_KI_07_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("KI-07");
        }

        [UnityTest]
        public IEnumerator PalaceTask_DI_01_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("DI-01");
        }

        [UnityTest]
        public IEnumerator PalaceTask_DI_02_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("DI-02");
        }

        [UnityTest]
        public IEnumerator PalaceTask_DI_03_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("DI-03");
        }

        [UnityTest]
        public IEnumerator PalaceTask_DI_04_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("DI-04");
        }

        [UnityTest]
        public IEnumerator PalaceTask_DI_05_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("DI-05");
        }

        [UnityTest]
        public IEnumerator PalaceTask_DI_06_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("DI-06");
        }

        [UnityTest]
        public IEnumerator PalaceTask_DI_07_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("DI-07");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BE_01_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BE-01");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BE_02_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BE-02");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BE_03_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BE-03");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BE_04_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BE-04");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BE_05_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BE-05");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BE_06_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BE-06");
        }

        [UnityTest]
        public IEnumerator PalaceTask_HA_01_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("HA-01");
        }

        [UnityTest]
        public IEnumerator PalaceTask_HA_02_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("HA-02");
        }

        [UnityTest]
        public IEnumerator PalaceTask_HA_03_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("HA-03");
        }

        [UnityTest]
        public IEnumerator PalaceTask_HA_04_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("HA-04");
        }

        [UnityTest]
        public IEnumerator PalaceTask_HA_05_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("HA-05");
        }

        [UnityTest]
        public IEnumerator PalaceTask_HA_06_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("HA-06");
        }

        [UnityTest]
        public IEnumerator PalaceTask_HA_07_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("HA-07");
        }
    }
}
#endif
