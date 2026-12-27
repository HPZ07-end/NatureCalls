#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Collections.Generic;
using NatureCalls.Map;
using NatureCalls.Player;
using NatureCalls.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace NatureCalls.Tests
{
    public abstract class SpaceSceneTests
    {
        // Single-scene tests must leave no prototype player or HUD for additive fixtures.
        [UnityTearDown]
        public IEnumerator UnloadSpace()
        {
            Match.End();
            var scene = SceneManager.GetSceneByPath("Assets/Scenes/SpaceMapV2Prototype.unity");
            if (!scene.IsValid() || !scene.isLoaded) yield break;
            if (SceneManager.sceneCount == 1)
                SceneManager.SetActiveScene(SceneManager.CreateScene("Space test teardown"));
            yield return SceneManager.UnloadSceneAsync(scene);
        }
    }

    public sealed class SpaceCollisionTrace : MonoBehaviour
    {
        public readonly List<string> Hits = new();
        private void OnControllerColliderHit(ControllerColliderHit hit) => Hits.Add(hit.collider.name + ":" + hit.normal.ToString("F2"));
    }
    public sealed class SpaceMapV2FlightTests : SpaceSceneTests
    {
        [UnityTest]
        public IEnumerator SpaceOfflineSettlementReturnsToWalkableLobby() => ReturnToLobby(false);

        [UnityTest]
        public IEnumerator SpaceOfflineQuitReturnsToWalkableLobby() => ReturnToLobby(true);

        private static IEnumerator ReturnToLobby(bool quit)
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            if (quit)
            {
                Object.FindFirstObjectByType<MatchExit>().Hold(true, MatchExit.HoldSeconds);
            }
            else
            {
                var pilot = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
                pilot.GetComponent<SpacePracticeNeeds>().ApplyDamage(SpacePracticeNeeds.MaximumHealth);
                yield return null;
                Assert.IsTrue(Object.FindFirstObjectByType<SpacePracticeRound>().Result.Ended);
            }
            float deadline = Time.realtimeSinceStartup + 20;
            while (SceneManager.GetActiveScene().path != Match.DressingRoomScenePath && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.AreEqual(Match.DressingRoomScenePath, SceneManager.GetActiveScene().path);
            yield return null;
            yield return null;
            Assert.IsFalse(Object.FindFirstObjectByType<LobbyController>().IsLobbyOpen);
            Assert.IsTrue(Object.FindFirstObjectByType<Playground>().OfflinePlayer.Controlled);
        }

        [Test]
        public void ThrustUsesSharedAirPerPilotAndStopsWithInput()
        {
            var supply = new SpaceAirSupply();
            supply.Advance(10, 0, 0, 4);
            Assert.That(supply.Air, Is.EqualTo(98.2f).Within(.001f));
            supply.Advance(10, 0);
            Assert.That(supply.Air, Is.EqualTo(97.2f).Within(.001f));
            supply.Advance(10, 1, 1, 1);
            Assert.That(supply.Air, Is.EqualTo(90f).Within(.001f));
        }

        [UnityTest]
        public IEnumerator SpaceAndCtrlFlyWhileShiftKeepsAltitudeAndTabSwitchesHands()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var input = player.GetComponent<NatureCalls.Input.PlayerInput>();
            Assert.That(MapRules.Current.Round, Is.EqualTo(RoundMode.None));
            Assert.That(Resources.Load<MapCatalog>("MapCatalog").Default.Gait, Is.True);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var settings = InputSystem.settings;
            var mode = settings.updateMode;
            var background = settings.backgroundBehavior;
            var editor = settings.editorInputBehaviorInPlayMode;
            try
            {
                settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
                input.CaptureMouse = false;
                void Keys(params Key[] keys)
                {
                    InputSystem.Update();
                    InputState.Change(keyboard, new KeyboardState(keys));
                    keyboard.MakeCurrent();
                }
                var world = Object.FindFirstObjectByType<Playground>();
                var jet = world.transform.Find("Space audio thruster").GetComponent<AudioSource>();
                Assert.AreEqual("Thruster", jet.clip.name);
                Assert.AreEqual(0, jet.volume);
                var start = player.transform.position.y;
                Keys(Key.Space);
                yield return new WaitForSeconds(.15f);
                Assert.Greater(jet.volume, .01f);
                Assert.AreEqual(1, world.GetComponent<SpacePracticeRound>().ThrustCount);
                float angle = 0;
                // Sample across a zero crossing even when batchmode renders many frames per second.
                var until = Time.time + .6f;
                while (Time.time < until)
                {
                    angle = Mathf.Max(angle, Quaternion.Angle(world.Camera.Eye.rotation, player.ViewRotation));
                    yield return null;
                }
                Assert.That(angle, Is.InRange(.02f, .55f));
                var raised = player.transform.position.y;
                Assert.That(raised, Is.GreaterThan(start + .05f));
                Keys();
                yield return new WaitForSeconds(.1f);
                Assert.That(player.transform.position.y, Is.EqualTo(raised).Within(.01f));
                yield return new WaitForSeconds(.25f);
                Assert.AreEqual(0, jet.volume);
                Assert.AreEqual(0, world.GetComponent<SpacePracticeRound>().ThrustCount);
                Assert.Less(Quaternion.Angle(world.Camera.Eye.rotation, player.ViewRotation), .01f);
                Keys(Key.LeftShift);
                yield return null;
                yield return null;
                Assert.That(input.HoldingBowel, Is.True);
                Assert.That(player.transform.position.y, Is.EqualTo(raised).Within(.01f));
                Keys(Key.LeftCtrl);
                yield return new WaitForSeconds(.1f);
                Assert.That(player.transform.position.y, Is.LessThan(raised - .05f));
                Assert.Greater(jet.volume, 0);
                Assert.That(input.HoldingBowel, Is.False);
                var space = player.GetComponent<SpacePracticeNeeds>();
                space.Advance(20f);
                Assert.That(space.Bladder, Is.GreaterThan(20f));
                Keys(Key.V);
                yield return null;
                Keys();
                Assert.That(space.Bladder, Is.LessThan(1f), "V only drains the space bladder.");
                Assert.That(input.IsToileting, Is.False);
                yield return null;
                var tool = Object.FindObjectsByType<NatureCalls.Facility.SpaceRepairItem>(FindObjectsSortMode.None)
                    .First(item => item.name == "Hammer");
                tool.Take(player, HandSide.Right);
                Keys(Key.Tab); yield return null;
                Assert.AreEqual(HandSide.Left, input.ActiveHand);
                Assert.IsNull(input.HeldItem);
                Keys(); yield return null;
                Keys(Key.Tab); yield return null;
                Assert.AreSame(tool, input.HeldItem);
                Keys(Key.E); yield return new WaitForSeconds(.45f);
                Assert.IsTrue(input.SpaceThrowCharging, $"Focus={input.Focus}, held={input.HeldItem}");
                Keys(Key.E, Key.Escape); yield return null;
                Keys(); yield return null;
                Assert.IsFalse(input.SpaceThrowCharging);
                Assert.AreSame(tool, input.HeldItem);
            }
            finally
            {
                input.CaptureMouse = true;
                InputSystem.RemoveDevice(keyboard);
                settings.updateMode = mode;
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = editor;
                Match.End();
            }
        }

        [UnityTest]
        public IEnumerator VerticalDriftMovesArmsInOppositeDirectionsAndSettles()
        {
            foreach (var direction in new[] { 1f, -1f })
            {
                Match.End();
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
                yield return null;
                var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
                var appearance = player.GetComponent<PlayerAppearance>();
                Assert.That(PlayerAppearance.FindBone(appearance.ActiveAnimator, HumanBodyBones.LeftUpperArm), Is.Not.Null);
                Assert.That(PlayerAppearance.FindBone(appearance.ActiveAnimator, HumanBodyBones.RightUpperArm), Is.Not.Null);
                var controller = player.GetComponent<CharacterController>();
                controller.enabled = false; player.transform.SetPositionAndRotation(new Vector3(0, 2, 0), Quaternion.identity); controller.enabled = true;
                yield return null;
                var pose = player.GetComponent<SpaceDriftPose>();
                var view = player.ViewRotation;
                for (int i = 0; i < 12; i++) { player.MoveZeroGravity(Vector2.zero, direction, .025f); yield return null; }
                Assert.That(pose.DebugStroke * direction, Is.GreaterThan(.1f), "The initial arm stroke should reverse for downward movement.");
                Assert.That(Quaternion.Angle(view, player.ViewRotation), Is.LessThan(.01f));
                yield return new WaitForSeconds(1f);
                Assert.That(Mathf.Abs(pose.DebugStroke), Is.LessThan(.5f), "Arms should settle after movement stops.");
            }
            Match.End();
        }

        [UnityTest]
        public IEnumerator DriftLeansVisibleBodyAndSettlesWithoutTiltingTheView()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var appearance = player.GetComponent<PlayerAppearance>();
            Assert.That(player.GetComponent<SpaceDriftPose>(), Is.Not.Null);
            Assert.That(PlayerAppearance.FindBone(appearance.ActiveAnimator, HumanBodyBones.Chest), Is.Not.Null);
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false; player.transform.SetPositionAndRotation(new Vector3(0, 2, 0), Quaternion.identity); controller.enabled = true;
            yield return null;
            var view = player.ViewRotation;
            var head = PlayerAppearance.FindBone(appearance.ActiveAnimator, HumanBodyBones.Head);
            var foot = PlayerAppearance.FindBone(appearance.ActiveAnimator, HumanBodyBones.LeftFoot);
            var pose = player.GetComponent<SpaceDriftPose>();
            Assert.That(head, Is.Not.Null);
            Assert.That(foot, Is.Not.Null);
            var originalHead = head.position - player.transform.position;
            var originalFoot = foot.position - player.transform.position;
            for (int i = 0; i < 12; i++) { player.MoveZeroGravity(Vector2.right, 0, .025f); yield return null; }
            Assert.That(Vector3.Dot(pose.DebugBodyUp, player.transform.right), Is.GreaterThan(.01f), "Moving right should lean the visible body right.");
            Assert.That(Mathf.Abs(pose.DebugHeadOffset.x - originalHead.x), Is.LessThan(.04f), "The head should follow the moving player rather than swing sideways.");
            Assert.That(pose.DebugFootOffset.x, Is.LessThan(originalFoot.x - .02f), "The feet should trail behind the head when moving right.");
            Assert.That(Quaternion.Angle(view, player.ViewRotation), Is.LessThan(.01f), "The first-person view must stay level.");
            yield return new WaitForSeconds(1f);
            Assert.That(Vector3.Angle(player.transform.up, pose.DebugBodyUp), Is.LessThan(1f), "The body should settle after stopping.");
            Match.End();
        }

        [UnityTest]
        public IEnumerator LocalPracticeUsesTransitWithoutLegacyRound()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            Assert.That(player, Is.Not.Null);
            var needs = player.GetComponent<PlayerNeeds>();
            var spaceNeeds = player.GetComponent<SpacePracticeNeeds>();
            Assert.That(spaceNeeds, Is.Not.Null);
            Assert.That(needs.Ticking, Is.True);
            Assert.That(Match.Mode, Is.EqualTo(MatchMode.None));
            yield return new WaitForSeconds(2f);
            Assert.That(Match.Mode, Is.EqualTo(MatchMode.None));
            Assert.That(needs.Transit.Cells, Is.Not.Zero);
            Assert.That(needs.Urgency, Is.Zero);
            Assert.That(needs.Vomiting || needs.InEndurance || needs.IsOutOfControl, Is.False);
            var hud = Object.FindFirstObjectByType<VersusHud>();
            Assert.That(hud, Is.Not.Null);
            Assert.That(hud.GetComponent<Canvas>().enabled, Is.True);
            Match.End();
        }

        [UnityTest]
        public IEnumerator DiagnoseCabinWallEdges()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var controller = player.GetComponent<CharacterController>();
            var trace = player.gameObject.AddComponent<SpaceCollisionTrace>();
            var root = GameObject.Find("Cabin collisions").transform;
            var failures = new List<string>();
            foreach (var name in new[] { "A_Rectangular_Bottom", "C_Rectangular_Bottom", "D_Rectangular_Bottom" })
            {
                var floor = root.GetComponentsInChildren<MeshCollider>().Single(c => c.name == name);
                var bounds = floor.bounds;
                foreach (var direction in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                {
                    var reach = Mathf.Abs(direction.x) > 0 ? bounds.extents.x : bounds.extents.z;
                    var start = bounds.center + direction * (reach - .75f);
                    start.y = bounds.max.y + .04f;
                    controller.enabled = false;
                    player.transform.SetPositionAndRotation(start, Quaternion.identity);
                    controller.enabled = true;
                    Physics.SyncTransforms();
                    trace.Hits.Clear();
                    var input = new Vector2(direction.x, direction.z);
                    for (int i = 0; i < 12; i++) player.MoveZeroGravity(input, 0, .04f);
                    var edge = player.transform.position;
                    for (int i = 0; i < 12; i++) player.MoveZeroGravity(-input, 0, .04f);
                    float distance = Vector3.Dot(edge - player.transform.position, direction);
                    Debug.Log($"SPACE_EDGE_DIAG|floor={name}|direction={direction}|back={distance:F3}|hits={string.Join(",", trace.Hits.Distinct())}");
                    if (distance < .2f) failures.Add(name + " " + direction + " hits=" + string.Join(",", trace.Hits.Distinct()));
                }
            }
            Match.End();
            Assert.That(failures, Is.Empty, string.Join("; ", failures));
        }
        [UnityTest]
        public IEnumerator FlightStopsAndCannotPassThroughCeiling()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            Assert.That(player, Is.Not.Null);
            var start = player.transform.position;
            player.MoveZeroGravity(Vector2.zero, 1f, .2f);
            var raised = player.transform.position;
            Assert.That(raised.y, Is.GreaterThan(start.y + .1f));
            player.MoveZeroGravity(Vector2.zero, 0f, .2f);
            Assert.That(player.transform.position.y, Is.EqualTo(raised.y).Within(.01f));
            player.MoveZeroGravity(Vector2.zero, -1f, .1f);
            Assert.That(player.transform.position.y, Is.LessThan(raised.y - .1f));
            for (var i = 0; i < 40; i++) player.MoveZeroGravity(Vector2.zero, 1f, .1f);
            Assert.That(player.transform.position.y, Is.LessThan(6f));
            Match.End();
        }

    }
}
#endif
