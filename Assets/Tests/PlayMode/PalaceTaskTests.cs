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
        public void PalaceToolsRestOnFloor()
        {
            var tools = UnityEngine.Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None);
            Assert.That(tools.Length, Is.EqualTo(74));
            foreach (var tool in tools)
            {
                float Bottom() => tool.GetComponentsInChildren<MeshRenderer>(true).Min(mesh => mesh.bounds.min.y);
                Assert.That(tool.GetComponentsInChildren<MeshRenderer>(true).Length, Is.GreaterThan(0), tool.name);
                Assert.That(Bottom(), Is.EqualTo(tool.FloorY).Within(.002f), tool.name);
                tool.ApplySharedPickup(player);
                tool.ReleaseTo(tool.HomePosition + Vector3.right);
                Assert.That(Bottom(), Is.EqualTo(tool.FloorY).Within(.002f), tool.name);
                tool.ResetToHome();
                Assert.That(Bottom(), Is.EqualTo(tool.FloorY).Within(.002f), tool.name);
            }
        }

        [UnityTest]
        public IEnumerator PalaceDroppedToolStopsOnFloor()
        {
            var tool = UnityEngine.Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None)
                .First(t => t.ToolId == "napkin");
            tool.ApplySharedPickup(player);
            Assert.That(tool.Drop(player, tool.HomePosition + Vector3.up * .6f), Is.True);
            yield return new WaitForSeconds(1);
            Assert.That(tool.GetComponentsInChildren<MeshRenderer>(true).Min(mesh => mesh.bounds.min.y), Is.EqualTo(tool.FloorY).Within(.025f));
            tool.ResetToHome();
            Assert.That(tool.GetComponent<Collider>().isTrigger, Is.True);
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

        private PalaceTaskTool Equip(string taskId, string toolId)
        {
            if (string.IsNullOrEmpty(toolId))
            {
                ReleaseHeld();
                return null;
            }
            var held = Item.FindCarriedBy(player) as PalaceTaskTool;
            if (held != null && held.ToolId == toolId && !held.Installed && held.OwnedBy(taskId)) return held;
            ReleaseHeld();
            var tool = UnityEngine.Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None)
                .Where(value => value != null && value.ToolId == toolId && value.OwnedBy(taskId) && !value.Installed && value.gameObject.activeInHierarchy)
                .OrderBy(value => value.transform.GetSiblingIndex())
                .FirstOrDefault();
            Assert.That(tool, Is.Not.Null, taskId + " has no available tool " + toolId);
            PlaceNear(tool);
            Assert.That(tool.Pickup(player), Is.True, taskId + " could not pick up " + toolId);
            return tool;
        }

        private void ExecuteAction(string taskId, TaskStep step)
        {
            Assert.That(step.Kind, Is.EqualTo(TaskStepKind.Action));
            var target = manager.GetObject(step.ObjectId) as PalaceTaskObject;
            Assert.That(target, Is.Not.Null, taskId + " missing action target " + step.ObjectId);
            var tool = Equip(taskId, step.ToolId);
            PlaceNear(target);
            bool performed = target.TryRule(step.RuleId, Context);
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
            movable.ApplySharedRest(movable.TargetPosition, movable.TargetRotation);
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
                        .First(tool => tool != null && tool.ToolId != toolStep.ToolId && !tool.Installed && !tool.OwnedBy(taskId) && tool.gameObject.activeInHierarchy);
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

        private void StandAtStationAndLook(string taskId, Component target)
        {
            var station = UnityEngine.Object.FindObjectsByType<PalaceTaskStation>(FindObjectsSortMode.None).First(value => value.TaskId == taskId);
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = station.transform.position + Vector3.left * .85f;
            player.LookAt(target is PalaceTaskObject taskObject ? taskObject.AimPoint : target.transform.position);
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator PalaceTaskBA01UsesHandHeldToolsAndRejectsOptionInteract()
        {
            const string taskId = "BA-01";
            AssignFiveIncluding(taskId);
            Assert.That(manager.ResetTask(taskId), Is.True);
            var toilet = (PalaceTaskObject)manager.GetObject("ba01_toilet");
            PalaceTaskTool Find(string toolId) => UnityEngine.Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None)
                .First(value => value.ToolId == toolId && value.OwnedBy(taskId) && !value.Installed);

            // Task objects and task tools are not E options; they are targeted and used by the hands.
            StandAtStationAndLook(taskId, toilet);
            input.RefreshFocus();
            Assert.That(input.Focus is PalaceTaskObject || input.Focus is PalaceTaskTool || input.Focus is PalaceTaskMovable, Is.False,
                "Task objects must not appear as E interaction options.");

            var detergent = Find("detergent");
            PlaceNear(detergent);
            input.RefreshFocus();
            Assert.That(input.Focus is PalaceTaskTool, Is.False, "Task tools must not appear as E pickup options.");
            Assert.That(detergent.Pickup(player), Is.True);
            Assert.That(Item.FindCarriedBy(player), Is.SameAs(detergent));
            PlaceNear(toilet);
            Assert.That(toilet.Perform(Context), Is.True);
            Assert.That(toilet.Value("AgentApplied"), Is.EqualTo(1));
            ReleaseHeld();

            var brush = Find("toilet_brush");
            PlaceNear(brush);
            Assert.That(brush.Pickup(player), Is.True);
            PlaceNear(toilet);
            for (int i = 0; i < 3; i++) Assert.That(toilet.Perform(Context), Is.True);
            Assert.That(toilet.Value("DirtLevel"), Is.EqualTo(0));
            ReleaseHeld();
            PlaceNear(toilet);
            Assert.That(toilet.Perform(Context), Is.True);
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
