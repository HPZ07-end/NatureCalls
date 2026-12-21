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
        public IEnumerator MouseOnlyControlsViewAndPantsAndCannotPickOrDropItems()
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
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0, 30, 0);
            floor.transform.localScale = new Vector3(20, .2f, 20);
            var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
            target.transform.localScale = Vector3.one * .12f;
            var item = target.AddComponent<PlaceableItem>();
            try
            {
                input.CaptureMouse = false;
                input.enabled = true;
                Place(new Vector3(0, 30.1f, 0), new Vector3(0, 31.75f, 10));
                target.transform.position = player.ViewRay.GetPoint(1);
                item.PickupHeightOffset = 1.65f;
                Mouse(Vector2.zero, true, false); yield return null;
                Mouse(Vector2.zero, false, false); yield return null;
                Assert.That(item.IsPickedUp, Is.False);
                Assert.That(input.HandTarget(true), Is.Null);
                Assert.That(input.HandTarget(false), Is.Null);
                Assert.That(input.TryGetHandPose(true, out _), Is.False);
                item.ApplySharedPickup(player, HandSide.Right);
                Mouse(Vector2.zero, false, true); yield return null;
                float yaw = player.transform.eulerAngles.y;
                Mouse(new Vector2(20, 0), false, true); yield return null;
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(yaw, player.transform.eulerAngles.y)), Is.GreaterThan(.01f));
                Mouse(Vector2.zero, false, false); yield return null;
                Assert.That(item.PickedUpBy, Is.SameAs(player));
                Mouse(Vector2.zero, true, true); yield return null;
                Mouse(new Vector2(60, 0), true, true); yield return null;
                Assert.That(appearance.PantsLowered, Is.False);
                Mouse(Vector2.zero, false, false); yield return null;
                Mouse(Vector2.zero, true, true); yield return null;
                Mouse(new Vector2(0, -80), true, true); yield return null;
                Assert.That(appearance.PantsLowered, Is.True);
                Mouse(Vector2.zero, false, false); yield return null;
                Mouse(Vector2.zero, true, true); yield return null;
                Mouse(new Vector2(0, 80), true, true); yield return null;
                Assert.That(appearance.PantsLowered, Is.False);
                Assert.That(item.PickedUpBy, Is.SameAs(player));
            }
            finally
            {
                input.enabled = false;
                InputSystem.RemoveDevice(mouse);
                settings.updateMode = mode;
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = editor;
                Object.Destroy(floor);
                Object.Destroy(target);
            }
        }
    }
}
#endif
