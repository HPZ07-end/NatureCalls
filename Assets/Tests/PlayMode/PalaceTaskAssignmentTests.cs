#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NatureCalls.Audio;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Player;
using NatureCalls.Tasks;
using NatureCalls.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.Tests
{
    /// <summary>
    /// Random five-task assignment, simultaneous automatic validation, five-row HUD animation
    /// and removal of Palace observer/legacy task-board content.
    /// </summary>
    public sealed class PalaceTaskAssignmentTests
    {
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
            player = world.OfflinePlayer;
            input = player.GetComponent<PlayerInput>();
            input.enabled = false;
            manager = UnityEngine.Object.FindFirstObjectByType<PalaceTaskManager>();
            Assert.That(manager, Is.Not.Null);
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Match.End();
            var scene = SceneManager.GetSceneByPath("Assets/Scenes/Palace.unity");
            if (!scene.isLoaded) yield break;
            if (SceneManager.sceneCount == 1) SceneManager.CreateScene("Assignment test cleanup");
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        private static string[] Ids(PalaceTaskAssignment assignment) => assignment.Tasks.Select(task => task.Definition.TaskId).ToArray();

        [UnityTest]
        public IEnumerator ClientStartsTasksOnceWhenSharedRoundBegins()
        {
            var round = PalaceRound.Current;
            round.SetAuthority(false);
            round.ApplyShared(0, new SharedFacilityValue((ushort)PalaceRoundPhase.Waiting));
            var previous = manager.LocalAssignment;
            var playing = new SharedFacilityValue((ushort)PalaceRoundPhase.Playing);
            round.ApplyShared(0, playing);
            yield return null;
            var current = manager.LocalAssignment;
            Assert.That(current, Is.Not.Null.And.Not.SameAs(previous));
            Assert.That(current.Owner, Is.SameAs(player));
            Assert.That(Ids(current).Distinct().Count(), Is.EqualTo(5));
            round.ApplyShared(0, playing);
            round.ApplyShared(1, new SharedFacilityValue(100));
            yield return null;
            Assert.That(manager.LocalAssignment, Is.SameAs(current));
            var view = UnityEngine.Object.FindFirstObjectByType<PalaceTaskView>();
            CollectionAssert.AreEqual(Ids(current), view.Rows.Select(row => row.TaskId));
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

        private void Equip(string taskId, string toolId)
        {
            if (string.IsNullOrEmpty(toolId)) { ReleaseHeld(); return; }
            var held = Item.FindCarriedBy(player) as PalaceTaskTool;
            if (held != null && held.ToolId == toolId && !held.Installed && held.OwnedBy(taskId)) return;
            ReleaseHeld();
            var tool = UnityEngine.Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None)
                .Where(value => value != null && value.ToolId == toolId && value.OwnedBy(taskId) && !value.Installed && value.gameObject.activeInHierarchy)
                .OrderBy(value => value.transform.GetSiblingIndex())
                .FirstOrDefault();
            Assert.That(tool, Is.Not.Null, taskId + " missing tool " + toolId);
            PlaceNear(tool);
            Assert.That(tool.Pickup(player), Is.True, taskId + " pickup " + toolId);
        }

        private void ExecuteAction(string taskId, TaskStep step)
        {
            var target = manager.GetObject(step.ObjectId) as PalaceTaskObject;
            Assert.That(target, Is.Not.Null, taskId + " target " + step.ObjectId);
            Equip(taskId, step.ToolId);
            PlaceNear(target);
            Assert.That(target.TryRule(step.RuleId, Context), Is.True, taskId + " " + step.RuleId + " failed");
        }

        private void ExecuteMove(string taskId, TaskStep step)
        {
            var movable = UnityEngine.Object.FindObjectsByType<PalaceTaskMovable>(FindObjectsSortMode.None).First(value => value.ObjectId == step.ObjectId);
            ReleaseHeld();
            PlaceNear(movable);
            Assert.That(movable.Pickup(player), Is.True, taskId + " pickup movable " + step.ObjectId);
            movable.ApplySharedRest(movable.TargetPosition, movable.TargetRotation);
            Physics.SyncTransforms();
            manager.Refresh();
        }

        private void SolveTask(PalaceTaskRuntime runtime)
        {
            var taskId = runtime.Definition.TaskId;
            foreach (var step in runtime.Definition.Steps)
            {
                if (step.Kind == TaskStepKind.Action) ExecuteAction(taskId, step);
                else if (step.Kind == TaskStepKind.Move) ExecuteMove(taskId, step);
                else if (step.Kind == TaskStepKind.Wait) manager.Advance(step.WaitSeconds);
            }
            manager.Refresh();
            Assert.That(runtime.Completed, Is.True, taskId + " should complete automatically.");
        }

        private static readonly string[] FiveForFlow = { "HA-05", "KI-05", "BA-01", "BE-01", "DI-03" };

        [UnityTest]
        public IEnumerator RandomAssignmentIsFiveUniqueValidTasksAndSeededDeterministic()
        {
            Assert.That(manager.ValidateDefinitions(out var validation), Is.True, validation);
            var catalogIds = manager.Catalog.Definitions.Select(definition => definition.TaskId).ToHashSet();
            var first = manager.BeginNewRound(12345);
            Assert.That(first, Is.Not.Null);
            Assert.That(first.PlayerId, Is.EqualTo(PalaceTaskManager.LocalPlayerId));
            Assert.That(first.Owner, Is.SameAs(player));
            Assert.That(first.Tasks.Length, Is.EqualTo(5));
            var firstIds = Ids(first);
            Assert.That(firstIds.Distinct().Count(), Is.EqualTo(5), "five tasks must be distinct");
            Assert.That(firstIds.All(catalogIds.Contains), Is.True, "all selected tasks must exist in the catalog");
            Assert.That(firstIds.All(id => manager.ValidateDefinition(manager.GetDefinition(id), out _)), Is.True, "selected tasks must have valid scene bindings");
            Assert.That(firstIds.SequenceEqual(manager.Catalog.Definitions.Take(5).Select(definition => definition.TaskId)), Is.False, "assignment must not just take the first five entries");

            var sameSeed = manager.BeginNewRound(12345);
            Assert.That(Ids(sameSeed), Is.EqualTo(firstIds), "same seed must reproduce the same five-task assignment.");
            var otherSeed = manager.BeginNewRound(54321);
            Assert.That(Ids(otherSeed), Is.Not.EqualTo(firstIds), "a different seed should draw a different set.");

            var seen = new HashSet<string>();
            for (int seed = 1; seed <= 120; seed++)
            {
                var assignment = manager.BeginNewRound(seed);
                var ids = Ids(assignment);
                Assert.That(ids.Length, Is.EqualTo(5));
                Assert.That(ids.Distinct().Count(), Is.EqualTo(5));
                Assert.That(ids.All(catalogIds.Contains), Is.True);
                foreach (var id in ids) seen.Add(id);
            }
            Assert.That(seen.Count, Is.EqualTo(35), "uniform sampling across seeds should reach all 35 catalog tasks.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator NewRoundReassignsButUiRefreshRespawnAndRepeatedEnsureDoNotReroll()
        {
            var assignment = manager.AssignPlayerTasks(PalaceTaskManager.LocalPlayerId, player, 777);
            var ids = Ids(assignment);
            var firstRuntime = assignment.Tasks[0];
            int serial = manager.RoundSerial;
            var view = UnityEngine.Object.FindFirstObjectByType<PalaceTaskView>();
            Assert.That(view, Is.Not.Null);
            view.Refresh();
            yield return null;
            view.Rebuild();
            view.Refresh();
            Assert.That(view.Rows.Select(row => row.TaskId), Is.EqualTo(ids));
            Assert.That(manager.LocalAssignment, Is.SameAs(assignment), "UI refresh must not create a new assignment.");
            Assert.That(manager.RoundSerial, Is.EqualTo(serial));

            // A lost/recreated player reference (respawn) keeps the same assignment and only refreshes Owner.
            assignment.Owner = null;
            var afterRespawn = manager.EnsureLocalAssignment();
            Assert.That(afterRespawn, Is.SameAs(assignment), "player respawn must not reroll assigned tasks.");
            Assert.That(assignment.Owner, Is.SameAs(player));
            Assert.That(Ids(assignment), Is.EqualTo(ids));

            // Repeated ensure / repeated assign for the same player in the same round must keep the same set and runtime.
            Assert.That(manager.EnsureLocalAssignment(), Is.SameAs(assignment));
            Assert.That(manager.AssignPlayerTasks(PalaceTaskManager.LocalPlayerId, player, 999), Is.SameAs(assignment));
            Assert.That(Ids(manager.LocalAssignment), Is.EqualTo(ids));
            Assert.That(manager.LocalAssignment.Tasks[0], Is.SameAs(firstRuntime), "UI refresh/respawn must preserve runtime state.");

            var next = manager.BeginNewRound(778);
            Assert.That(manager.RoundSerial, Is.GreaterThan(serial), "a new round must allocate again.");
            Assert.That(manager.LocalAssignment, Is.SameAs(next));
            Assert.That(next.Tasks[0], Is.Not.SameAs(firstRuntime));
            Assert.That(next.Tasks.Length, Is.EqualTo(5));
            Assert.That(next.Tasks.All(task => !task.Completed));
            yield return null;
        }

        [UnityTest]
        public IEnumerator FiveTasksAreTrackedSimultaneouslyAndCanCompleteInAnyOrder()
        {
            var assignment = manager.BeginRoundWithTasks(PalaceTaskManager.LocalPlayerId, player, FiveForFlow, 2468);
            int completedEvents = 0;
            Action<PalaceTaskAssignment, PalaceTaskRuntime> handler = (who, runtime) =>
            {
                if (who == assignment) completedEvents++;
            };
            manager.TaskCompleted += handler;
            try
            {
                Assert.That(assignment.Tasks.Length, Is.EqualTo(5));
                Assert.That(assignment.Tasks.All(task => !task.Completed));
                var order = new[] { "BA-01", "HA-05", "DI-03", "KI-05", "BE-01" };
                var completedSet = new HashSet<string>();
                foreach (var taskId in order)
                {
                    var runtime = assignment.GetTask(taskId);
                    Assert.That(runtime, Is.Not.Null);
                    Assert.That(runtime.Completed, Is.False);
                    SolveTask(runtime);
                    Assert.That(runtime.Completed, Is.True, taskId + " auto validation");
                    Assert.That(runtime.CompletionEvents, Is.EqualTo(1), taskId + " completion event once");
                    completedSet.Add(taskId);
                    var actualCompleted = assignment.Tasks.Where(task => task.Completed).Select(task => task.Definition.TaskId).ToHashSet();
                    Assert.That(actualCompleted.SetEquals(completedSet), Is.True, taskId + " should complete only itself among assigned tasks; actual=" + string.Join(",", actualCompleted));
                }
                Assert.That(assignment.AllCompleted, Is.True);
                Assert.That(completedEvents, Is.EqualTo(5), "each of the five assigned tasks fires one completion event.");
                Assert.That(Array.FindAll(assignment.Tasks, task => task.Completed).Length, Is.EqualTo(5));

                // Re-evaluating after completion never duplicates events.
                manager.Refresh();
                manager.Refresh();
                Assert.That(completedEvents, Is.EqualTo(5));
            }
            finally
            {
                manager.TaskCompleted -= handler;
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator TaskHudShowsFiveRowsAndPlaysCheckAndStrikethroughOnce()
        {
            var assignment = manager.BeginRoundWithTasks(PalaceTaskManager.LocalPlayerId, player, FiveForFlow, 1357);
            yield return null;
            var view = UnityEngine.Object.FindFirstObjectByType<PalaceTaskView>();
            Assert.That(view, Is.Not.Null);
            view.Refresh();
            Assert.That(view.HeaderText, Is.EqualTo("PALACE DUTIES"));
            Assert.That(view.RowCount, Is.EqualTo(5));
            Assert.That(view.Rows.Select(row => row.TaskId), Is.EqualTo(Ids(assignment)));
            foreach (var row in view.Rows)
            {
                var definition = assignment.GetTask(row.TaskId).Definition;
                Assert.That(row.TaskName, Is.EqualTo(definition.TaskName));
                Assert.That(row.TaskArea, Is.EqualTo(definition.Area));
                Assert.That(row.Completed, Is.False);
                Assert.That(row.Checked, Is.False);
                Assert.That(row.StrikethroughProgress, Is.EqualTo(0f));
            }
            Assert.That(view.PanelRect.anchorMin, Is.EqualTo(new Vector2(0, 1)), "task panel stays at top-left");
            Assert.That(view.PanelRect.anchorMax, Is.EqualTo(new Vector2(0, 1)));
            Assert.That(view.PanelRect.anchoredPosition.x, Is.GreaterThanOrEqualTo(0f));
            Assert.That(view.PanelRect.anchoredPosition.y, Is.LessThanOrEqualTo(0f));
            Assert.That(view.PanelRect.sizeDelta.x, Is.LessThanOrEqualTo(400f));
            Assert.That(view.PanelRect.sizeDelta.y, Is.LessThanOrEqualTo(300f));
            var texts = view.GetComponentsInChildren<Text>(true);
            Assert.That(texts.Length, Is.GreaterThanOrEqualTo(11), "header + name/area for five tasks");
            Assert.That(texts.All(text => text.font == HandwritingFont.Shared), Is.True, "all task HUD text uses the Palace handwritten font");

            // Complete one task without selecting/switching anything.
            var ba01 = assignment.GetTask("BA-01");
            SolveTask(ba01);
            view.Refresh();
            var baRow = view.Rows.First(row => row.TaskId == "BA-01");
            Assert.That(baRow.Completed, Is.True);
            Assert.That(baRow.Checked, Is.True);
            Assert.That(baRow.Animating, Is.True, "completion animation starts when the task becomes complete");
            Assert.That(baRow.AnimationPlays, Is.EqualTo(1));
            Assert.That(ba01.CompletionAnimationPlayed, Is.True);
            view.AdvanceAnimations(.15f);
            float mid = baRow.StrikethroughProgress;
            Assert.That(mid, Is.GreaterThan(0f).And.LessThan(1f), "strikethrough grows from left to right");
            Assert.That(baRow.StrikethroughWidth, Is.GreaterThan(0f).And.LessThan(baRow.StrikeTargetWidth));
            foreach (var other in view.Rows.Where(row => row.TaskId != "BA-01"))
            {
                Assert.That(other.Completed, Is.False);
                Assert.That(other.Checked, Is.False);
                Assert.That(other.StrikethroughProgress, Is.EqualTo(0f));
                Assert.That(other.Animating, Is.False);
            }
            view.AdvanceAnimations(.5f);
            Assert.That(baRow.Animating, Is.False);
            Assert.That(baRow.StrikethroughProgress, Is.EqualTo(1f));
            Assert.That(baRow.StrikethroughWidth, Is.EqualTo(baRow.StrikeTargetWidth).Within(.01f));
            Assert.That(baRow.AnimationPlays, Is.EqualTo(1));

            // UI refresh/rebuild and extra frames must keep the checked/struck state and never replay the animation.
            view.Refresh();
            view.Rebuild();
            yield return null;
            view.Refresh();
            var rebuiltRow = view.Rows.First(row => row.TaskId == "BA-01");
            Assert.That(rebuiltRow.Completed, Is.True);
            Assert.That(rebuiltRow.Checked, Is.True);
            Assert.That(rebuiltRow.StrikethroughProgress, Is.EqualTo(1f));
            Assert.That(rebuiltRow.AnimationPlays, Is.EqualTo(1), "completion animation cannot repeat after UI rebuild");
            Assert.That(ba01.CompletionAnimationPlays, Is.EqualTo(1));
            view.AdvanceAnimations(.5f);
            Assert.That(baRow.AnimationPlays, Is.EqualTo(1));

            // Complete the remaining four rows automatically; each row animates independently once.
            foreach (var taskId in new[] { "HA-05", "DI-03", "KI-05", "BE-01" })
            {
                SolveTask(assignment.GetTask(taskId));
                yield return null;
                view.Refresh();
                view.AdvanceAnimations(.6f);
                Assert.That(view.Rows.First(row => row.TaskId == taskId).Checked, Is.True);
                Assert.That(view.Rows.First(row => row.TaskId == taskId).StrikethroughProgress, Is.EqualTo(1f));
            }
            Assert.That(view.Rows.All(row => row.Checked && row.Completed && Mathf.Approximately(row.StrikethroughProgress, 1f)), Is.True);
            Assert.That(view.Rows.All(row => row.AnimationPlays == 1), Is.True, "every row animates once, not repeatedly");
            Assert.That(assignment.AllCompleted, Is.True);
            manager.Refresh();
            view.Refresh();
            Assert.That(view.Rows.All(row => row.Checked && Mathf.Approximately(row.StrikethroughProgress, 1f)), Is.True, "state survives HUD refresh");
        }

        [UnityTest]
        public IEnumerator TaskStationsUseModelVisualsWithNoPrimitiveBlocksOrTaskMaterials()
        {
            var root = GameObject.Find("Palace task stations");
            Assert.That(root, Is.Not.Null);
            var taskObjects = UnityEngine.Object.FindObjectsByType<PalaceTaskObject>(FindObjectsSortMode.None);
            var tools = UnityEngine.Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None);
            var movables = UnityEngine.Object.FindObjectsByType<PalaceTaskMovable>(FindObjectsSortMode.None);
            Assert.That(taskObjects.Length, Is.EqualTo(41));
            Assert.That(tools.Length, Is.EqualTo(69));
            Assert.That(movables.Length, Is.EqualTo(6));
            Assert.That(AssetDatabase.IsValidFolder("Assets/Materials/Palace/Tasks"), Is.False, "primitive task material folder must be gone");
            Assert.That(System.IO.File.ReadAllText("Assets/Editor/PalaceTaskSetup.cs").Contains("CreatePrimitive"), Is.False, "task setup must not generate primitive blocks");
            // The random assignment stores unused props. Check both stored and restored renderers.
            foreach (var item in tools.Cast<Item>().Concat(movables))
            {
                if (!item.Stored) continue;
                Assert.That(item.GetComponentsInChildren<Renderer>(true).All(r => !r.enabled), Is.True, item.name);
                ((IPalaceTaskObject)item).ResetTaskState();
            }
            Assert.That(tools.All(tool => tool.GetComponentsInChildren<MeshFilter>(true).Length > 0 && tool.GetComponentsInChildren<Renderer>(true).Any(r => r.enabled)), Is.True, "every task tool uses a visible real model mesh");
            Assert.That(taskObjects.All(value =>
            {
                var root = !value.Source ? value.transform : value.ObjectId == "ha03_chandelier" ? value.Source.parent : value.Source;
                return root.GetComponentsInChildren<MeshFilter>(true).Length > 0 && root.GetComponentsInChildren<Renderer>(true).Any(r => r.enabled);
            }), Is.True, "every task object uses a visible real model mesh");
            Assert.That(movables.All(value => value.PhysicalItem.GetComponentsInChildren<MeshFilter>(true).Length > 0 && value.PhysicalItem.GetComponentsInChildren<Renderer>(true).Any(r => r.enabled)), Is.True, "every movable task prop uses a visible real model mesh");
            var roots = taskObjects.Cast<Component>().Concat(tools).Concat(movables).ToArray();
            foreach (var filter in roots.SelectMany(component => component.GetComponentsInChildren<MeshFilter>(true)))
            {
                if (filter.sharedMesh == null) continue;
                Assert.That(filter.sharedMesh.name == "Cube", Is.False,
                    "primitive cube placeholder found: " + filter.name + " on " + filter.transform.root.name);
            }
            foreach (var renderer in roots.SelectMany(component => component.GetComponentsInChildren<Renderer>(true)))
                foreach (var material in renderer.sharedMaterials)
                {
                    Assert.That(material, Is.Not.Null, "task model material missing on " + renderer.name);
                    Assert.That(material.shader, Is.Not.Null, "task model shader missing on " + renderer.name);
                    Assert.That(material.shader.name.Contains("Universal Render Pipeline") || material.shader.name.StartsWith("NatureCalls/"), Is.True,
                        "task model material must use the project URP pipeline: " + material.shader.name + " on " + renderer.name);
                }
            yield return null;
        }

        [UnityTest]
        public IEnumerator ObserverContentAndLegacyTaskBoardsAreRemovedFromPalace()
        {
            var transforms = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.That(transforms.Any(t => t.name.IndexOf("observer", StringComparison.OrdinalIgnoreCase) >= 0 && t.name.IndexOf("eye", StringComparison.OrdinalIgnoreCase) >= 0), Is.False, "no runtime observer eye objects");
            Assert.That(transforms.Any(t => t.name == "Task cycle board" || t.name == "Task reset board"), Is.False, "legacy task boards are removed from the scene");
            var components = transforms.SelectMany(t => t.GetComponents<Component>()).ToArray();
            Assert.That(components.All(component => component != null), Is.True, "Palace scene contains no missing scripts/components");
            Assert.That(AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Palace/ObserverEye.mat"), Is.Null);
            Assert.That(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Materials/Palace/ObserverEye.shader"), Is.Null);
            Assert.That(Enum.GetNames(typeof(Sound)).Any(name => name.IndexOf("observer", StringComparison.OrdinalIgnoreCase) >= 0), Is.False, "no observer sound remains");
            var round = PalaceRound.Current;
            Assert.That(round, Is.Not.Null);
            round.Advance(100);
            yield return null;
            round.Advance(100);
            Assert.That(UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Any(t => t.name.IndexOf("observer", StringComparison.OrdinalIgnoreCase) >= 0 && t.name.IndexOf("eye", StringComparison.OrdinalIgnoreCase) >= 0), Is.False, "advancing the round never spawns observer eyes");
            var roundView = UnityEngine.Object.FindFirstObjectByType<PalaceRoundView>();
            Assert.That(roundView, Is.Not.Null);
            Assert.That(roundView.ResultVisible, Is.False);
            var taskView = UnityEngine.Object.FindFirstObjectByType<PalaceTaskView>();
            Assert.That(taskView, Is.Not.Null);
            Assert.That(taskView.RowCount, Is.EqualTo(5));
        }
    }
}
#endif
