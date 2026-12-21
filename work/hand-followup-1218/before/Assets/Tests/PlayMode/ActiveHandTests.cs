#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Input;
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
    public sealed class ActiveHandTests
    {
        private Playground world;
        private Movement player;
        private PlayerInput input;
        private InputSettings settings;
        private InputSettings.UpdateMode updateMode;
        private InputSettings.BackgroundBehavior background;
        private InputSettings.EditorInputBehaviorInPlayMode editorInput;

        [UnitySetUp]
        public IEnumerator Load()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Palace.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            world = Object.FindFirstObjectByType<Playground>();
            player = world.OfflinePlayer;
            input = player.GetComponent<PlayerInput>();
            input.enabled = false;
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Match.End();
            var scene = SceneManager.GetSceneByPath("Assets/Scenes/Palace.unity");
            if (!scene.isLoaded) yield break;
            if (SceneManager.sceneCount == 1) SceneManager.CreateScene("Active hand cleanup");
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        private void ManualInput()
        {
            settings = InputSystem.settings;
            updateMode = settings.updateMode;
            background = settings.backgroundBehavior;
            editorInput = settings.editorInputBehaviorInPlayMode;
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            input.CaptureMouse = false;
            input.enabled = true;
        }

        private void RestoreInput()
        {
            input.enabled = false;
            settings.updateMode = updateMode;
            settings.backgroundBehavior = background;
            settings.editorInputBehaviorInPlayMode = editorInput;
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

        private static IEnumerator WaitUntil(System.Func<bool> condition, float timeout = 1.5f)
        {
            float until = Time.realtimeSinceStartup + timeout;
            while (!condition() && Time.realtimeSinceStartup < until) yield return null;
        }

        [UnityTest]
        public IEnumerator SlotsAreIndependentAndTabAndWheelSwitchTheActiveHand()
        {
            var paper = Object.FindObjectsByType<PaperRoll>(FindObjectsSortMode.None).First();
            var other = Object.FindObjectsByType<PlaceableItem>(FindObjectsSortMode.None)
                .First(item => item.name != paper.name && item.GetComponent<PalaceShelf>() == null);
            paper.ApplySharedPickup(player, HandSide.Left);
            other.ApplySharedPickup(player, HandSide.Right);
            Assert.That(input.ActiveHand, Is.EqualTo(HandSide.Right), "The active hand starts on the right.");
            Assert.That(input.HandState(true), Is.EqualTo(HandSlotState.Holding));
            Assert.That(input.HandState(false), Is.EqualTo(HandSlotState.Holding));
            Assert.That(input.ItemInHand(true), Is.SameAs(paper));
            Assert.That(input.ItemInHand(false), Is.SameAs(other));
            Assert.That(input.HeldItemId(true), Is.Not.Zero);
            Assert.That(Item.CountCarriedBy(player), Is.EqualTo(2), "One item per hand slot is allowed.");

            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            ManualInput();
            void Keys(params Key[] keys)
            {
                InputSystem.Update();
                InputState.Change(keyboard, new KeyboardState(keys));
                keyboard.MakeCurrent();
            }
            void Scroll(float value)
            {
                InputSystem.Update();
                InputState.Change(mouse, new MouseState { scroll = new Vector2(0f, value) });
                mouse.MakeCurrent();
            }
            try
            {
                Keys(Key.Tab);
                yield return null;
                Keys();
                yield return null;
                Assert.That(input.ActiveHand, Is.EqualTo(HandSide.Left), "Tab switches the active hand even with both hands full.");
                Scroll(120f);
                yield return null;
                Scroll(0f);
                yield return null;
                Assert.That(input.ActiveHand, Is.EqualTo(HandSide.Right), "The wheel switches the active hand.");
                Assert.That(input.ItemInHand(true), Is.SameAs(paper), "Switching hands never moves an item.");
                Assert.That(input.ItemInHand(false), Is.SameAs(other));
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
                RestoreInput();
            }
        }

        [UnityTest]
        public IEnumerator ShortPressPicksIntoTheActiveSlotLongPressAimsAndThrowOrCancelReleasesCorrectly()
        {
            Place(new Vector3(0f, 1.84f, 12f), new Vector3(0f, 2.4f, 16f));
            float sensitivity = player.Sensitivity;
            player.Sensitivity = 0f;
            var items = Object.FindObjectsByType<PlaceableItem>(FindObjectsSortMode.None)
                .Where(item => item.GetComponent<PalaceShelf>() == null && item.RemainingUses != 0)
                .Take(3).ToArray();
            Assert.That(items.Length, Is.EqualTo(3), "Three simple Palace items are needed for the slot scenarios.");
            var forward = player.transform.forward;
            var right = player.transform.right;
            var origin = player.transform.position + Vector3.up * 1.45f + forward * 1f;
            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];
                item.PickupContainer = null;
                item.StandingReachFloor = null;
                item.PickupHeightOffset = 1.5f;
                item.ApplySharedRest(origin + right * ((i - 1) * .35f), Quaternion.identity);
            }
            Physics.SyncTransforms();

            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            InputState.Change(mouse, new MouseState());
            mouse.MakeCurrent();
            ManualInput();
            input.ThrowAimHoldSeconds = 10f;
            void Keys(params Key[] keys)
            {
                InputSystem.Update();
                InputState.Change(keyboard, new KeyboardState(keys));
                keyboard.MakeCurrent();
            }
            IEnumerator TapE()
            {
                Keys(Key.E);
                yield return WaitUntil(() => input.HandGestureHeld);
                Assert.That(input.HandGestureHeld, Is.True, "Pressing E must start the hand gesture.");
                Keys();
                yield return WaitUntil(() => !input.HandGestureHeld);
                yield return null;
            }
            try
            {
                player.LookAt(items[0].transform.position);
                yield return null;
                Assert.That(items[0].CanPickupForHand(player), Is.True, "The test item is configured in reach.");
                Assert.That(input.CrosshairTarget, Is.EqualTo(CrosshairTargetType.Pickable),
                    $"view={player.ViewRay} item={items[0].transform.position} hint={input.HandHint} item={items[0].PickedUpBy}/{items[0].Stored}");
                yield return TapE();
                Assert.That(items[0].PickedUpBy, Is.SameAs(player));
                Assert.That(input.ItemInHand(false), Is.SameAs(items[0]), "The empty right active slot receives the item.");
                Assert.That(input.ActiveHand, Is.EqualTo(HandSide.Right));

                player.LookAt(items[1].transform.position);
                yield return TapE();
                Assert.That(items[1].PickedUpBy, Is.SameAs(player));
                Assert.That(input.ItemInHand(true), Is.SameAs(items[1]), "A held active hand switches to the empty other hand before picking.");
                Assert.That(input.ActiveHand, Is.EqualTo(HandSide.Left));

                player.LookAt(items[2].transform.position);
                yield return TapE();
                Assert.That(items[2].PickedUpBy, Is.Null, "Two full hands never pick up a third item.");
                Assert.That(input.ActiveHand, Is.EqualTo(HandSide.Left));
                Assert.That(input.HandHint, Does.Contain("双手已满"));

                input.ThrowAimHoldSeconds = .35f;
                Keys(Key.E);
                yield return WaitUntil(() => input.HandGestureHeld);
                yield return WaitUntil(() => input.AimingThrow, 2f);
                Assert.That(input.AimingThrow, Is.True);
                Assert.That(input.ThrowHand, Is.EqualTo(HandSide.Left));
                Keys(Key.E, Key.Escape);
                yield return WaitUntil(() => !input.AimingThrow);
                Keys();
                yield return WaitUntil(() => !input.HandGestureHeld);
                Assert.That(input.AimingThrow, Is.False);
                Assert.That(items[1].PickedUpBy, Is.SameAs(player), "Cancelling throw aim keeps the item in the same hand.");
                Assert.That(input.ItemInHand(true), Is.SameAs(items[1]));

                Keys(Key.E);
                yield return WaitUntil(() => input.HandGestureHeld);
                yield return WaitUntil(() => input.AimingThrow, 2f);
                Assert.That(input.AimingThrow, Is.True);
                Keys();
                yield return WaitUntil(() => !input.AimingThrow);
                Assert.That(input.AimingThrow, Is.False);
                Assert.That(items[1].PickedUpBy, Is.Null, "Releasing E while aiming throws and frees the slot.");
                Assert.That(input.ItemInHand(true), Is.Null);
                Assert.That(input.ActiveHand, Is.EqualTo(HandSide.Left));
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
                RestoreInput();
                player.Sensitivity = sensitivity;
            }
        }

        [UnityTest]
        public IEnumerator PlacementSnapsToSurfaceNormalsUsesColliderExtentsAndFallsBackInFront()
        {
            Place(new Vector3(0f, 1.84f, 12f), new Vector3(0f, 2.4f, 16f));
            var item = Object.FindObjectsByType<PlaceableItem>(FindObjectsSortMode.None)
                .First(value => value.name == "Flowers" && value.GetComponent<PalaceShelf>() == null);
            item.FloorOnly = false;
            item.ApplySharedPickup(player, HandSide.Right);
            var platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
            platform.transform.position = player.transform.position + player.transform.forward * 1.2f + Vector3.up * 1f;
            platform.transform.localScale = new Vector3(.8f, .15f, .8f);
            platform.transform.rotation = Quaternion.Euler(0f, 0f, 22f);
            Physics.SyncTransforms();
            try
            {
                var ray = new Ray(platform.transform.position + Vector3.up * .5f, Vector3.down);
                Assert.That(Physics.Raycast(ray, out var hit, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), Is.True);
                Assert.That(HandPlacement.TryCompute(item, player, player.ViewRay, hit, out var position, out var rotation, out var reason),
                    Is.True, reason);
                Assert.That(Vector3.Dot(rotation * Vector3.up, hit.normal), Is.GreaterThan(.999f), "The item up axis snaps to the surface normal.");
                var bounds = HandPlacement.LocalBounds(item);
                var scale = item.transform.lossyScale;
                var center = position + rotation * Vector3.Scale(bounds.center, scale);
                var extent = Vector3.Scale(bounds.extents, scale);
                var support = Mathf.Abs(Vector3.Dot(hit.normal, rotation * Vector3.right)) * extent.x +
                    Mathf.Abs(Vector3.Dot(hit.normal, rotation * Vector3.up)) * extent.y +
                    Mathf.Abs(Vector3.Dot(hit.normal, rotation * Vector3.forward)) * extent.z;
                Assert.That(Vector3.Dot(center, hit.normal), Is.EqualTo(Vector3.Dot(hit.point, hit.normal) + support).Within(.02f),
                    "The surface offset uses the real collider extents instead of a fixed world offset.");

                Object.DestroyImmediate(platform);
                Physics.SyncTransforms();
                Assert.That(HandPlacement.TryCompute(item, player, new Ray(player.ViewOrigin, player.transform.forward), null,
                    out var fallback, out _, out var fallbackReason), Is.True, fallbackReason);
                Assert.That(Vector3.Distance(fallback, player.transform.position), Is.LessThanOrEqualTo(HandPlacement.MaxDistance));
            }
            finally
            {
                if (platform != null) Object.Destroy(platform);
            }
            yield return null;
        }
    }
}
#endif
