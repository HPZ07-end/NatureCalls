#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NatureCalls.Core;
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
        public IEnumerator PalaceToolHoldUsesStationOnceInsteadOfThrowing()
        {
            var tasks = Object.FindFirstObjectByType<NatureCalls.Tasks.PalaceTaskManager>();
            tasks.BeginRoundWithTasks(0,player,new[] { "BA-01","BA-06","BA-03","BA-04","BA-05" });
            var toilet = Object.FindObjectsByType<NatureCalls.Tasks.PalaceTaskObject>(FindObjectsSortMode.None)
                .First(value => value.ObjectId == "ba01_toilet");
            var tool = Object.FindObjectsByType<NatureCalls.Tasks.PalaceTaskTool>(FindObjectsSortMode.None)
                .First(value => value.ToolId == "detergent" && value.OwnedBy("BA-01"));
            var keyboard = InputSystem.AddDevice<Keyboard>();
            ManualInput();
            try
            {
                tool.ApplySharedPickup(player, input.ActiveHand);
                Place(new Vector3(toilet.transform.position.x - .85f,1.8f,toilet.transform.position.z), toilet.AimPoint);
                InputSystem.Update();
                InputState.Change(keyboard, new KeyboardState(Key.F));
                keyboard.MakeCurrent();
                yield return WaitUntil(() => input.HoldCompleted || input.AimingThrow, 3f);
                Assert.That(input.AimingThrow, Is.False);
                Assert.That(input.HoldCompleted, Is.True);
                Assert.That(toilet.Value("AgentApplied"), Is.EqualTo(1));
                Assert.That(tool.PickedUpBy, Is.SameAs(player));
                Assert.That(input.ToggleActiveHand(), Is.True);
                Assert.That(toilet.Prompt(new InteractionContext(player, 0, false, null)), Does.Contain("按住 E"));
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                RestoreInput();
            }
        }

        [UnityTest]
        public IEnumerator HeldFPlungesTheAimedBowlWithoutFlushingOrDroppingTool()
        {
            var toilet = Object.FindObjectsByType<Toilet>(FindObjectsSortMode.InstanceID).First(t => t.Anchor);
            var tool = Object.FindFirstObjectByType<Plunger>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            ManualInput();
            try
            {
                tool.Take(player, input.ActiveHand);
                toilet.Clog();
                var start = toilet.transform.position + toilet.SittingRotation * Vector3.forward * .6f;
                start.y = 1.84f;
                Place(start, toilet.TargetCenter);
                var flushes = toilet.FlushCount;
                InputSystem.Update();
                keyboard.MakeCurrent();
                InputState.Change(keyboard, new KeyboardState(Key.F));
                yield return null;
                Assert.True(toilet.Blocked, "One stroke must not clear the blockage");
                yield return WaitUntil(() => !toilet.Blocked, 4);
                Assert.False(toilet.Blocked, $"{input.Focus} / {input.ToolTarget(tool)} / {toilet.WaterPrompt}");
                Assert.AreEqual(flushes, toilet.FlushCount);
                Assert.AreSame(tool, input.HeldItem);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                RestoreInput();
            }
        }

        [UnityTest]
        public IEnumerator WrenchUsesInletAndNeverTogglesValveWithF()
        {
            var manager = Tasks.PalaceTaskManager.Current;
            manager.BeginRoundWithTasks(Tasks.PalaceTaskManager.LocalPlayerId, player,
                new[]{"WG-01","BA-01","BA-05","HA-07","DI-06"},55);
            yield return null;
            var port = Object.FindObjectsByType<PipeControl>(FindObjectsSortMode.None)
                .Single(c => c.Action == PipeAction.Inlet && c.Pipe.Sink && c.Pipe.Sink.transform.parent.name=="Bathroom");
            var pipe = port.Pipe;
            var wrench = Object.FindFirstObjectByType<Wrench>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            ManualInput();
            try
            {
                pipe.InletRepair.Break();
                pipe.ValveOpen = false;
                var sink = pipe.Sink.transform;
                var feet = sink.position + sink.forward * .75f;
                feet.y = 1.84f;
                Place(feet, port.AimPoint);
                wrench.Take(player, input.ActiveHand);
                InputSystem.Update();
                keyboard.MakeCurrent();
                InputState.Change(keyboard, new KeyboardState(Key.F));
                yield return null;
                yield return null;
                Assert.False(pipe.ValveOpen);
                Assert.True(pipe.Worker == player || pipe.InletRepair.State == RepairState.Repairing,
                    $"focus={input.Focus}, use={input.ToolTarget(wrench)}, port={port.CanWork(player)}");
                pipe.Advance(10);
                pipe.InletRepair.Advance(10);
                Assert.False(pipe.InletFault);
                Assert.AreSame(wrench, input.HeldItem);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                RestoreInput();
            }
        }

        [UnityTest]
        public IEnumerator DrinksRespondToFInEitherActiveSlot()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            ManualInput();
            try
            {
                var items = Object.FindObjectsByType<PalaceItem>(FindObjectsSortMode.None);
                var side = HandSide.Left;
                foreach (var model in new[] { "Coffee", "Calm", "Laxative", "Relief" })
                {
                    var drink = items.First(x => x.Spec.model == model && !x.Stored);
                    drink.Take(player, side);
                    input.SetActiveHand(side);
                    InputSystem.Update();
                    keyboard.MakeCurrent();
                    InputState.Change(keyboard, new KeyboardState(Key.F));
                    yield return null;
                    Assert.True(drink.Stored, model);
                    Assert.IsNull(drink.PickedUpBy);
                    InputState.Change(keyboard, new KeyboardState());
                    yield return null;
                    side = side == HandSide.Left ? HandSide.Right : HandSide.Left;
                }
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                RestoreInput();
            }
        }

        [Test]
        public void ThrowUsesElapsedSeconds()
        {
            Assert.That(PlayerInput.ReachedThrowThreshold(.349f, .35f), Is.False);
            Assert.That(PlayerInput.ReachedThrowThreshold(.35f, .35f), Is.True);
            var view = Quaternion.Euler(0, 90, 0);
            Assert.That(PlayerInput.AimDirection(view, 20, 0).y, Is.GreaterThan(.3f));
            Assert.That(PlayerInput.AimDirection(view, 0, 20).z, Is.LessThan(-.3f));
            var velocity = new Vector3(2, 3, 4);
            var point = PlayerInput.TrajectoryPoint(Vector3.zero, velocity, .5f);
            Assert.That(Vector3.Distance(point, velocity * .5f + Physics.gravity * .125f), Is.LessThan(.0001f));
        }

        [UnityTest]
        public IEnumerator PalaceTabSwitchesHandsAndWheelOnlyZooms()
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
                Scroll(-120f);
                yield return null;
                Scroll(0f);
                yield return null;
                Assert.That(input.ActiveHand, Is.EqualTo(HandSide.Left));
                Assert.That(input.CameraZoom, Is.GreaterThan(0f));
                input.AdjustCameraZoom(-40);
                Assert.That(input.CameraZoom, Is.EqualTo(1f));
                input.AdjustCameraZoom(40);
                Assert.That(input.CameraZoom, Is.Zero);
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
            // Scene enumeration order can pick overlapping furniture instead of three small props.
            var items = Enumerable.Range(0, 3).Select(i =>
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = $"Slot test {i}";
                go.transform.localScale = Vector3.one * .14f;
                return go.AddComponent<PlaceableItem>();
            }).ToArray();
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
                Assert.That(items[0].PickedUpBy, Is.SameAs(player), $"target={input.CrosshairTarget}, held={input.HeldItem}, hint={input.HandHint}");
                var left = new InteractionContext(player, 0, false, null, false, HandSide.Left);
                Assert.That(items[0].Perform(left), Is.False);
                Assert.That(items[1].Pickup(player, HandSide.Right), Is.False);
                Assert.That(items[1].CanInteract(left), Is.True);
                var near = items[1].transform.position;
                items[1].transform.position += Vector3.forward * 20;
                Assert.That(items[1].Perform(left), Is.False);
                items[1].transform.position = near;
                Physics.SyncTransforms();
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
                Assert.That(input.ToggleActiveHand(), Is.False);
                Assert.That(input.ActiveHand, Is.EqualTo(HandSide.Left));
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
                foreach (var item in items) if (item != null) Object.Destroy(item.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator PalaceBothPicksIntoFreeHandAndShortPressReleasesOnlyTheActiveSlot()
        {
            Place(new Vector3(0, 1.84f, 12), new Vector3(0, 3.49f, 16));
            player.Sensitivity = 0;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            InputState.Change(mouse, new MouseState());
            mouse.MakeCurrent();
            ManualInput();
            input.ThrowAimHoldSeconds = 10;
            var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var held = GameObject.CreatePrimitive(PrimitiveType.Cube);
            IEnumerator Tap()
            {
                InputSystem.Update();
                InputState.Change(keyboard, new KeyboardState(Key.E));
                keyboard.MakeCurrent();
                yield return WaitUntil(() => input.HandGestureHeld);
                Assert.That(input.HandGestureHeld, Is.True);
                InputSystem.Update();
                InputState.Change(keyboard, new KeyboardState());
                yield return WaitUntil(() => !input.HandGestureHeld);
                yield return null;
            }
            try
            {
                var ray = player.ViewRay;
                target.transform.position = ray.GetPoint(1);
                target.transform.localScale = Vector3.one * .3f;
                platform.transform.position = ray.GetPoint(1.21f);
                platform.transform.localScale = new Vector3(.9f, .9f, .1f);
                var pick = target.AddComponent<PlaceableItem>();
                pick.PickupHeightOffset = 1.65f;
                pick.PromptLabel = "搬起茶杯";
                held.transform.localScale = Vector3.one * .12f;
                var item = held.AddComponent<PlaceableItem>();
                item.ApplySharedPickup(player, HandSide.Left);
                Physics.SyncTransforms();
                yield return null;
                Assert.That(Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                    .Any(t => t.name == "Hand placement preview"), Is.False);
                Assert.That(input.CrosshairTarget, Is.EqualTo(CrosshairTargetType.Both));
                Assert.That(input.CrosshairHighlight, Is.True);
                Assert.That(input.HandHint, Does.Contain("短按 E 拾取茶杯").And.Contain("右手"));
                yield return Tap();
                Assert.That(input.ItemInHand(false), Is.SameAs(pick));
                pick.ApplySharedRest(ray.GetPoint(1), Quaternion.identity);
                Physics.SyncTransforms();
                input.SetActiveHand(HandSide.Left);
                yield return null;
                Assert.That(input.HandHint, Does.Contain("右手（自动切换）").And.Contain("长按 E 投掷左手物品"));
                yield return Tap();
                Assert.That(input.ActiveHand, Is.EqualTo(HandSide.Right));
                Assert.That(input.ItemInHand(false), Is.SameAs(pick));
                Assert.That(input.ItemInHand(true), Is.SameAs(item));
                var third = GameObject.CreatePrimitive(PrimitiveType.Cube);
                try
                {
                    third.transform.position = ray.GetPoint(1);
                    third.transform.localScale = Vector3.one * .3f;
                    var extra = third.AddComponent<PlaceableItem>();
                    extra.PickupHeightOffset = 1.65f;
                    Physics.SyncTransforms();
                    yield return null;
                    Assert.That(input.CrosshairTarget, Is.EqualTo(CrosshairTargetType.Both));
                    Assert.That(input.CrosshairHighlight, Is.False);
                    Assert.That(input.HandHint, Does.Contain("双手已满").And.Contain("放置").And.Contain("投掷"));
                    yield return Tap();
                    Assert.That(extra.IsPickedUp, Is.False);
                    Assert.That(input.ItemInHand(false), Is.SameAs(pick));
                    Assert.That(input.ItemInHand(true), Is.SameAs(item));
                }
                finally { third.SetActive(false); Object.Destroy(third); }
                input.SetActiveHand(HandSide.Left);
                Physics.SyncTransforms();
                yield return Tap();
                Assert.That(item.IsPickedUp, Is.False);
                Assert.That(input.HandState(true), Is.EqualTo(HandSlotState.Empty));
                Assert.That(input.ActiveHand, Is.EqualTo(HandSide.Left));
                Assert.That(item.GetComponent<Collider>().enabled, Is.True);
                var body = item.GetComponent<Rigidbody>();
                Assert.That(body.useGravity, Is.True);
                Assert.That(body.isKinematic, Is.False);
                platform.SetActive(false);
                float height = item.transform.position.y;
                yield return new WaitForSeconds(.2f);
                Assert.That(item.transform.position.y, Is.LessThan(height - .05f));
            }
            finally
            {
                Object.Destroy(target);
                Object.Destroy(platform);
                Object.Destroy(held);
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
                RestoreInput();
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

        [UnityTest]
        public IEnumerator HeldItemsUseTheCharactersActualLeftAndRightHands()
        {
            var appearance = player.GetComponent<PlayerAppearance>();
            var original = appearance.BodyType;
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.localScale = Vector3.one * .12f;
            var item = cube.AddComponent<PlaceableItem>();
            try
            {
                foreach (var type in new[] { PlayerBodyType.Swift, PlayerBodyType.Balanced, PlayerBodyType.Tall })
                {
                    appearance.SetBodyType(type);
                    yield return null;
                    var left = appearance.GetHandBone(true);
                    var right = appearance.GetHandBone(false);
                    Assert.That(left, Is.Not.Null, type.ToString());
                    Assert.That(right, Is.Not.Null, type.ToString());
                    Assert.That(Vector3.Dot(right.position - left.position, player.transform.right), Is.GreaterThan(0f),
                        $"{type}: the actual right hand must stay on the character's right side.");
                    item.ApplySharedPickup(player, HandSide.Left);
                    yield return null;
                    yield return null;
                    Assert.That(item.GetComponent<HeldItemVisual>().Visual.transform.parent, Is.SameAs(left),
                        $"{type}: a left-slot item must follow the actual left hand.");
                    item.ApplySharedPickup(player, HandSide.Right);
                    yield return null;
                    yield return null;
                    Assert.That(item.GetComponent<HeldItemVisual>().Visual.transform.parent, Is.SameAs(right),
                        $"{type}: a right-slot item must follow the actual right hand.");
                    item.ApplySharedRest(player.transform.position + player.transform.forward * 2f, Quaternion.identity);
                    Physics.SyncTransforms();
                    yield return null;
                }
            }
            finally
            {
                appearance.SetBodyType(original);
                if (cube != null) Object.Destroy(cube);
            }
        }
    }
}
#endif
