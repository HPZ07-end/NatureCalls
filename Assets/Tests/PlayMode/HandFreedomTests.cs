#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Player;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.Tests
{
    /// <summary>
    /// Regression for the free two-hand control pass: both buttons stay the hand controls, but
    /// simultaneous presses, jitter-tolerant holds and the paper hand no longer fight each other.
    /// </summary>
    public sealed class HandFreedomTests
    {
        private Playground world;
        private Movement player;

        [UnitySetUp]
        public IEnumerator Load()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Palace.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            world = Object.FindFirstObjectByType<Playground>();
            player = world.OfflinePlayer;
            player.GetComponent<PlayerInput>().enabled = false;
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Match.End();
            var scene = SceneManager.GetSceneByPath("Assets/Scenes/Palace.unity");
            if (!scene.isLoaded) yield break;
            if (SceneManager.sceneCount == 1) SceneManager.CreateScene("HandFreedom cleanup");
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        private void Place(Vector3 feet, Vector3 look)
        {
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = feet;
            player.LookAt(look);
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        private static GameObject DoorFixture(Vector3 position, out Door door)
        {
            var root = new GameObject("Hand freedom door");
            root.SetActive(false);
            root.transform.position = position;
            var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.transform.SetParent(root.transform, false);
            panel.transform.localScale = new Vector3(.16f, .16f, .08f);
            door = root.AddComponent<Door>();
            door.Leaf = panel.transform;
            door.Panel = panel.GetComponent<BoxCollider>();
            root.SetActive(true);
            Physics.SyncTransforms();
            return root;
        }

        [UnityTest]
        public IEnumerator BothButtonsTapTwoTargetsAndOnlyAVerticalPullTogglesPants()
        {
            var input = player.GetComponent<PlayerInput>();
            var appearance = player.GetComponent<PlayerAppearance>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var settings = InputSystem.settings;
            var mode = settings.updateMode;
            var background = settings.backgroundBehavior;
            var editor = settings.editorInputBehaviorInPlayMode;
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            void Mouse(Vector2 delta, bool left, bool right)
            {
                InputSystem.Update();
                var state = new MouseState { delta = delta };
                if (left) state = state.WithButton(MouseButton.Left);
                if (right) state = state.WithButton(MouseButton.Right);
                InputState.Change(mouse, state);
                mouse.MakeCurrent();
            }
            GameObject leftRoot = null, rightRoot = null;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0, 30, 0);
            floor.transform.localScale = new Vector3(20, .2f, 20);
            try
            {
                input.CaptureMouse = false;
                input.enabled = true;
                Place(new Vector3(0, 30.1f, 0), new Vector3(0, 31, 10));
                // Raise the right hand alone and park a door at its reach.
                Mouse(Vector2.zero, false, true); yield return null;
                Mouse(new Vector2(0, 125), false, true); yield return null;
                input.TryGetHand(false, out var rightContact, out _, out _);
                Mouse(Vector2.zero, false, false); yield return null;
                rightRoot = DoorFixture(rightContact + player.transform.forward * .055f, out var rightDoor);
                // Raise the left hand alone and park a second door at its reach.
                Mouse(Vector2.zero, true, false); yield return null;
                Mouse(new Vector2(0, 125), true, false); yield return null;
                input.TryGetHand(true, out var leftContact, out _, out _);
                Mouse(Vector2.zero, false, false); yield return null;
                leftRoot = DoorFixture(leftContact + player.transform.forward * .055f, out var leftDoor);
                // Give the selection one frame so both resting hands lock onto their own doors.
                Mouse(Vector2.zero, false, false); yield return null;
                Assert.That(input.HandTarget(true), Is.SameAs(leftDoor), "The left hand holds its own door.");
                Assert.That(input.HandTarget(false), Is.SameAs(rightDoor), "The right hand holds its own door.");

                // Press both buttons together without dragging: both hands press together and both taps fire.
                Mouse(Vector2.zero, true, true); yield return null;
                Assert.That(appearance.PantsLowered, Is.False, "Pressing both buttons alone never pulls pants.");
                Mouse(Vector2.zero, false, false); yield return null;
                Assert.That(leftDoor.IsOpen, Is.True, "Left click operates the left hand's door.");
                Assert.That(rightDoor.IsOpen, Is.True, "Right click operates the right hand's door.");
                Assert.That(appearance.PantsLowered, Is.False);

                // A horizontal two-hand drag moves the hands without triggering the vertical pants pull.
                Mouse(Vector2.zero, true, true); yield return null;
                Mouse(new Vector2(60, 0), true, true); yield return null;
                Assert.That(appearance.PantsLowered, Is.False, "A sideways two-hand drag keeps both buttons as hands.");
                Mouse(Vector2.zero, false, false); yield return null;

                // The deliberate vertical pull still lowers and raises pants as before.
                Mouse(Vector2.zero, true, true); yield return null;
                Mouse(new Vector2(0, -80), true, true); yield return null;
                Assert.That(appearance.PantsLowered, Is.True, "Both buttons dragged down still lower pants.");
                Mouse(Vector2.zero, false, false); yield return null;
                Mouse(Vector2.zero, true, true); yield return null;
                Mouse(new Vector2(0, 80), true, true); yield return null;
                Assert.That(appearance.PantsLowered, Is.False, "Both buttons dragged up still raise pants.");
                Mouse(Vector2.zero, false, false); yield return null;
            }
            finally
            {
                input.enabled = false;
                InputSystem.RemoveDevice(mouse);
                settings.updateMode = mode;
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = editor;
                Object.Destroy(floor);
                if (leftRoot != null) Object.Destroy(leftRoot);
                if (rightRoot != null) Object.Destroy(rightRoot);
            }
        }

        [UnityTest]
        public IEnumerator HoldChargesTolerateSmallJitterAndCancelOnRealDragging()
        {
            var input = player.GetComponent<PlayerInput>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var settings = InputSystem.settings;
            var mode = settings.updateMode;
            var background = settings.backgroundBehavior;
            var editor = settings.editorInputBehaviorInPlayMode;
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            void Mouse(Vector2 delta, bool down)
            {
                InputSystem.Update();
                var state = new MouseState { delta = delta };
                if (down) state = state.WithButton(MouseButton.Right);
                InputState.Change(mouse, state);
                mouse.MakeCurrent();
            }
            GameObject flushRoot = null;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0, 30, 0);
            floor.transform.localScale = new Vector3(20, .2f, 20);
            try
            {
                input.CaptureMouse = false;
                input.enabled = true;
                Place(new Vector3(0, 30.1f, 0), new Vector3(0, 31, 10));
                var toilet = Object.FindFirstObjectByType<Toilet>();
                // Reach the right hand, note where it rests, release, then place a flush control there.
                Mouse(Vector2.zero, true); yield return null;
                Mouse(new Vector2(0, 125), true); yield return null;
                input.TryGetHand(false, out var contact, out _, out _);
                Mouse(Vector2.zero, false); yield return null;
                flushRoot = GameObject.CreatePrimitive(PrimitiveType.Cube);
                flushRoot.name = "Jitter flush control";
                flushRoot.transform.position = contact + player.transform.forward * .055f;
                flushRoot.transform.localScale = Vector3.one * .14f;
                var flush = flushRoot.AddComponent<ToiletFlushButton>();
                flush.SnapOnStart = false;
                flush.SetToilet(toilet);
                Physics.SyncTransforms();
                // Press again without dragging: that is the charge gesture.
                toilet.Water.Tank = 6;
                toilet.Water.Pollution = 100;
                Mouse(Vector2.zero, true); yield return null;
                Assert.That(input.HandPrompt(false), Does.Contain("秒"), "The press starts the charge.");
                Mouse(new Vector2(0, 4), true); yield return null;
                Assert.That(input.HandTarget(false), Is.SameAs(flush), "jitter +4 keeps the target");
                Mouse(new Vector2(0, -4), true); yield return null;
                Assert.That(input.HandTarget(false), Is.SameAs(flush), "jitter -4 keeps the target");
                Mouse(new Vector2(0, 4), true); yield return null;
                Assert.That(input.HandTarget(false), Is.SameAs(flush), "jitter +4 again keeps the target");
                Mouse(new Vector2(0, -4), true); yield return null;
                Assert.That(input.HandTarget(false), Is.SameAs(flush), "jitter -4 again keeps the target");
                Mouse(Vector2.zero, true); yield return null;
                yield return new WaitForSeconds(.6f);
                Mouse(Vector2.zero, false); yield return null;
                Assert.That(toilet.Water.Pollution, Is.Zero, "A charged flush completes through small mouse jitter.");
                Assert.That(toilet.Water.Load, Is.EqualTo(50));
                Assert.That(toilet.Water.Tank, Is.InRange(2.9f, 3.2f));

                // A real drag away still cancels the charge.
                toilet.Water.Pollution = 100;
                Mouse(Vector2.zero, true); yield return null;
                Mouse(new Vector2(0, -60), true); yield return null;
                Mouse(Vector2.zero, false); yield return null;
                Assert.That(toilet.Water.Pollution, Is.EqualTo(100), "Dragging the hand away cancels the charge.");
            }
            finally
            {
                input.enabled = false;
                InputSystem.RemoveDevice(mouse);
                settings.updateMode = mode;
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = editor;
                Object.Destroy(floor);
                if (flushRoot != null) Object.Destroy(flushRoot);
            }
        }

        [UnityTest]
        public IEnumerator UnwipedPaperHandCanStillOpenADoorAndKeepsThePaper()
        {
            var input = player.GetComponent<PlayerInput>();
            var needs = player.GetComponent<PlayerNeeds>();
            var paper = Object.FindFirstObjectByType<PaperRoll>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var settings = InputSystem.settings;
            var mode = settings.updateMode;
            var background = settings.backgroundBehavior;
            var editor = settings.editorInputBehaviorInPlayMode;
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            void Mouse(Vector2 delta, bool down)
            {
                InputSystem.Update();
                var state = new MouseState { delta = delta };
                if (down) state = state.WithButton(MouseButton.Right);
                InputState.Change(mouse, state);
                mouse.MakeCurrent();
            }
            GameObject doorRoot = null;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0, 30, 0);
            floor.transform.localScale = new Vector3(20, .2f, 20);
            try
            {
                input.CaptureMouse = false;
                input.enabled = true;
                Place(new Vector3(0, 30.1f, 0), new Vector3(0, 31, 10));
                paper.Take(player);
                yield return null;
                needs.MarkUnwiped(null);
                needs.SetPaperRequired(2);
                // Reach the paper hand and park a door in front of it.
                Mouse(Vector2.zero, true); yield return null;
                Mouse(new Vector2(0, 125), true); yield return null;
                input.TryGetHand(false, out var contact, out _, out _);
                Mouse(Vector2.zero, false); yield return null;
                doorRoot = DoorFixture(contact + player.transform.forward * .055f, out var door);
                Mouse(Vector2.zero, false); yield return null;
                Assert.That(input.HandTarget(false), Is.SameAs(door), "The paper hand still selects other targets.");
                Assert.That(input.HandPrompt(false), Does.Not.Contain("自动擦拭"), "The target prompt wins over the wipe prompt.");
                // Tap the paper hand: it opens the door instead of being swallowed by wiping.
                Mouse(Vector2.zero, true); yield return null;
                Mouse(Vector2.zero, false); yield return null;
                Assert.That(door.IsOpen, Is.True, "The paper hand can open a door while still needing a wipe.");
                Assert.That(paper.PickedUpBy, Is.EqualTo(player), "Using another target never drops the paper.");
                Assert.That(needs.Unwiped, Is.True);
            }
            finally
            {
                input.enabled = false;
                InputSystem.RemoveDevice(mouse);
                settings.updateMode = mode;
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = editor;
                Object.Destroy(floor);
                if (doorRoot != null) Object.Destroy(doorRoot);
            }
        }
    }
}
#endif
