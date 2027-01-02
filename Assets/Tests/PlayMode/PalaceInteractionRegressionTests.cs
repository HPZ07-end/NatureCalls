#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Network;
using NatureCalls.Player;
using NatureCalls.Tasks;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using PlayerInput = NatureCalls.Input.PlayerInput;
using Avatar = NatureCalls.Network.Avatar;

namespace NatureCalls.Tests
{
    public sealed class PalaceInteractionRegressionTests
    {
        private Playground world;
        private Movement player;
        private PlayerInput input;
        private Keyboard keyboard;
        private InputSettings settings;
        private InputSettings.UpdateMode updateMode;
        private InputSettings.BackgroundBehavior background;
        private InputSettings.EditorInputBehaviorInPlayMode editorMode;
        private GameObject dummy;

        [UnitySetUp]
        public IEnumerator Load()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Palace.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            world = Object.FindFirstObjectByType<Playground>();
            player = world.OfflinePlayer;
            input = player.GetComponent<PlayerInput>();
            input.enabled = false;
            input.CaptureMouse = false;
            keyboard = InputSystem.AddDevice<Keyboard>();
            settings = InputSystem.settings;
            updateMode = settings.updateMode;
            background = settings.backgroundBehavior;
            editorMode = settings.editorInputBehaviorInPlayMode;
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (dummy != null) Object.Destroy(dummy);
            input.enabled = false;
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (settings != null)
            {
                settings.updateMode = updateMode;
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = editorMode;
            }
            Match.End();
            yield return null;
        }

        private static void CapturePickup(string name)
        {
            var folder = System.Environment.GetEnvironmentVariable("NATURECALLS_CAPTURE_PATH");
            if (string.IsNullOrEmpty(folder)) return;
            System.IO.Directory.CreateDirectory(folder);
            var camera = UnityEngine.Camera.allCameras.Where(c => c.targetTexture == null).OrderBy(c => c.depth).Last();
            var target = RenderTexture.GetTemporary(960, 540, 24);
            var previous = RenderTexture.active;
            var image = new Texture2D(960, 540, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                image.Apply();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name + ".png"), image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(image);
            }
        }

        private void Keys(params Key[] keys)
        {
            InputSystem.Update();
            InputState.Change(keyboard, new KeyboardState(keys));
            keyboard.MakeCurrent();
        }

        private void Place(Movement target, Vector3 position, Vector3 aim)
        {
            var controller = target.GetComponent<CharacterController>();
            controller.enabled = false;
            target.transform.position = position;
            target.LookAt(aim);
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator WardrobeDrawerDoesNotToggleDoorAndClothesCanBePutAway()
        {
            var manager = PalaceTaskManager.Current;
            manager.BeginRoundWithTasks(PalaceTaskManager.LocalPlayerId, player,
                new[] { "BA-01", "KI-02", "KI-03", "DI-03", "BE-02" }, 123);
            yield return null;
            var fixture = (PalaceTaskObject)manager.GetObject("be02_wardrobe");
            var cabinet = fixture.Source.GetComponent<HingedContainer>();
            var drawer = fixture.transform.Find("Task drawer");
            var handle = drawer.Find("Task part Gilt");
            var at = cabinet.transform.position + cabinet.transform.forward * 1.15f;
            at.y = cabinet.Shape.bounds.min.y + .04f;
            Place(player, at, cabinet.Shape.bounds.center);
            input.enabled = true;
            yield return null;

            IEnumerator Press(Key key, float duration = 0)
            {
                Keys(key);
                yield return null;
                if (duration > 0) yield return new WaitForSeconds(duration);
                Keys();
                yield return new WaitForSeconds(.65f);
            }

            yield return Press(Key.E);
            Assert.That(cabinet.IsOpen, Is.True, $"Open door, focus {input.Focus}");
            Assert.That(handle.gameObject.activeInHierarchy, Is.True);
            player.LookAt(handle.position);
            yield return null;
            Assert.That(input.Focus, Is.SameAs(fixture), $"Handle {handle.position}, player {player.transform.position}, door {cabinet.Shape.bounds}");
            var outline = Object.FindFirstObjectByType<NatureCalls.UI.Crosshair>().Outline;
            Assert.That(outline.Target, Is.SameAs(fixture));
            Assert.That(outline.Color, Is.EqualTo(Color.white));
            Assert.That(outline.Renderers, Is.Not.Empty);
            Assert.That(outline.Renderers.All(r => r.transform.IsChildOf(drawer)), Is.True);
            yield return Press(Key.E);
            Assert.That(cabinet.IsOpen, Is.True, "An interrupted drawer press must not close the door.");
            Assert.That(fixture.Value("DrawerOpen"), Is.Zero);
            yield return Press(Key.E, .65f);
            Assert.That(fixture.Value("DrawerOpen"), Is.EqualTo(1));
            Assert.That(cabinet.IsOpen, Is.True);
            player.LookAt(handle.position);
            yield return null;
            yield return Press(Key.E);
            Assert.That(cabinet.IsOpen, Is.True, "The extended drawer must still shield the door.");
            foreach (var tool in new[] { "hanging_clothes", "hanging_clothes", "folded_clothes", "folded_clothes" })
            {
                var supply = manager.Supply("BE-02", tool);
                Assert.That(supply.Stored, Is.False);
                supply.Take(player);
                player.LookAt(tool == "folded_clothes" ? handle.position : cabinet.Shape.bounds.center);
                yield return null;
                yield return Press(Key.F, .65f);
                Assert.That(input.HeldItem == null, Is.True, tool);
            }
            player.LookAt(handle.position);
            yield return null;
            yield return Press(Key.E, .65f);
            Assert.That(fixture.Value("DrawerOpen"), Is.Zero);
            Assert.That(cabinet.IsOpen, Is.True);
            player.LookAt(cabinet.Shape.bounds.center);
            yield return null;
            yield return Press(Key.E);
            manager.Refresh();
            Assert.That(manager.GetTask("BE-02").Completed, Is.True);
        }

        [UnityTest]
        public IEnumerator CrouchedEmptyHandShowsEOpenPromptAndRealEClosesOpenCabinet()
        {
            var cabinet = Object.FindObjectsByType<HingedContainer>(FindObjectsSortMode.None).First(c => c.transform.parent.name == "Wardrobe");
            cabinet.ApplyShared(0, new SharedFacilityValue(0));
            var at = cabinet.transform.TransformPoint(new Vector3(0, 0, 1.05f));
            at.y = cabinet.Shape.bounds.min.y + .04f;
            Place(player, at, cabinet.AimPoint);
            yield return null;
            input.enabled = true;
            Keys(Key.LeftCtrl);
            yield return null;
            yield return null;
            Assert.That(player.IsCrouching, Is.True);
            player.LookAt(cabinet.AimPoint);
            Keys(Key.LeftCtrl, Key.E);
            yield return null;
            Assert.That(cabinet.IsOpen, Is.True, "Crouched empty-handed E opens the cabinet.");
            Assert.That(input.HandHint, Does.Contain("E").And.Contain("开柜门"), "Crouch must show the same actionable E prompt as standing.");
            Keys();
            yield return new WaitForSeconds(.65f);
            var panel = cabinet.Hinges[0].GetComponentInChildren<Renderer>();
            player.LookAt(panel.bounds.center);
            yield return null;
            Assert.That(input.HandHint, Does.Contain("关柜门"), "The opened door panel remains aimable.");
            Keys(Key.E);
            yield return null;
            Assert.That(cabinet.IsOpen, Is.False, "E on the opened panel closes the cabinet again.");
            Keys();
            input.enabled = false;
        }

        [UnityTest]
        public IEnumerator OpenCabinetRevealsPickupPromptAndItemsArePickableByRealE()
        {
            var cabinet = Object.FindObjectsByType<HingedContainer>(FindObjectsSortMode.None).First(c => c.transform.parent.name == "Bathroom");
            var wrench = Object.FindObjectsByType<Wrench>(FindObjectsSortMode.None).First();
            Assert.That(wrench.PickupContainer, Is.SameAs(cabinet));
            cabinet.ApplyShared(0, new SharedFacilityValue(0));
            var at = cabinet.transform.TransformPoint(new Vector3(0, 0, 1.05f));
            at.y = cabinet.Shape.bounds.min.y + .04f;
            Place(player, at, cabinet.AimPoint);
            yield return null;
            input.enabled = true;
            Keys(Key.E);
            yield return null;
            Keys();
            yield return new WaitForSeconds(.65f);
            Assert.That(cabinet.IsOpen, Is.True);
            player.LookAt(wrench.AimPoint);
            yield return null;
            HandPlacement.Trace(player, player.ViewRay, input.HandReach, out var traced, out _);
            Assert.That(traced, Is.SameAs(wrench), "The cabinet shell must not intercept tracing after opening.");
            Assert.That(input.HandHint, Does.Contain("短按 E 拾取扳手").And.Contain("右手"));
            yield return new WaitForSeconds(.35f);
            Assert.That(input.CrosshairHighlight, Is.True);
            CapturePickup("wrench");
            Keys(Key.E);
            yield return null;
            Keys();
            yield return null;
            Assert.That(wrench.PickedUpBy, Is.SameAs(player), "Real E short press picks the wrench through the open cabinet.");
            Assert.That(cabinet.IsOpen, Is.True);
            input.enabled = false;
        }

        [UnityTest]
        public IEnumerator PalaceItemsFLocksAndUnlocksRoomDoor()
        {
            var key = Object.FindObjectsByType<PalaceItem>(FindObjectsSortMode.None)
                .First(i => !i.Reward && i.Spec.model == "Key");
            key.Take(player);
            var door = Object.FindObjectsByType<Door>(FindObjectsSortMode.None).First(d => d.name == "Bath WC door");
            door.SetOpen(false);
            // The bath door starts open. Aim at the closed leaf, not the old position of the swinging panel.
            yield return new WaitForSeconds(.75f);
            Physics.SyncTransforms();
            var target = door.Panel.bounds.center;
            target.y = door.transform.position.y + Movement.StandingEyeHeight;
            Place(player, target + door.Leaf.forward * .65f - Vector3.up * Movement.StandingEyeHeight, target);
            yield return null;
            input.enabled = true;
            Keys(Key.F);
            yield return null;
            Assert.That(door.Locked && !door.IsOpen);
            Keys();
            yield return null;
            Keys(Key.F);
            yield return null;
            Assert.That(!door.Locked && door.IsOpen && key.Stored, $"focus={input.Focus}, locked={door.Locked}, open={door.IsOpen}, mask={key.ChargeMask}, held={input.HeldItem}, hint={input.HandHint}");
        }

        [UnityTest]
        public IEnumerator FrontItemWinsOverDoorAndLosingTargetDoesNotDropHeldItem()
        {
            var door = Object.FindObjectsByType<Door>(FindObjectsSortMode.None).First(d => d.name == "Bath WC door");
            door.SetOpen(false);
            // The bath door starts open. Aim at the closed leaf, not the old position of the swinging panel.
            yield return new WaitForSeconds(.75f);
            Physics.SyncTransforms();
            var target = door.Panel.bounds.center;
            target.y = door.transform.position.y + Movement.StandingEyeHeight;
            Place(player, target + door.Leaf.forward * .85f - Vector3.up * Movement.StandingEyeHeight, target);
            // Let the capsule settle on the threshold before placing the small prop at eye level.
            input.enabled = true;
            yield return new WaitForSeconds(.25f);
            var held = Object.FindFirstObjectByType<Wrench>();
            held.ApplySharedPickup(player, HandSide.Right);
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.localScale = Vector3.one * .12f;
            cube.transform.position = player.ViewRay.GetPoint(.4f);
            var item = cube.AddComponent<PlaceableItem>();
            item.PickupHeightOffset = Movement.StandingEyeHeight;
            Physics.SyncTransforms();
            yield return null;
            Assert.That(input.Focus, Is.SameAs(item),
                $"ray={player.ViewRay}, cube={cube.transform.position}, eligible={item.CanPickupForHand(player)}, hint={input.HandHint}, hits=" +
                string.Join(", ", Physics.RaycastAll(player.ViewRay, input.HandReach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)
                    .OrderBy(h => h.distance).Select(h => $"{h.collider.name}@{h.distance:F2}")));
            Assert.That(input.HandHint, Does.Contain("拾取").And.Contain("左手"));
            Keys(Key.E);
            yield return null;
            cube.SetActive(false);
            Keys();
            yield return null;
            Assert.That(door.IsOpen, Is.False);
            Assert.That(input.ItemInHand(false), Is.SameAs(held));
            yield return null;
            Assert.That(input.HandHint, Does.Contain("取消"));
            Object.Destroy(cube);
        }

        [UnityTest]
        public IEnumerator StandingDoorAndLoosePropShowHintsAndRespondToRealE()
        {
            var door = Object.FindObjectsByType<Door>(FindObjectsSortMode.None).First(d => d.name == "Bath WC door");
            door.SetOpen(false);
            var target = door.Panel.bounds.center;
            target.y = door.transform.position.y + Movement.StandingEyeHeight;
            var at = target + door.Leaf.forward * .65f - Vector3.up * Movement.StandingEyeHeight;
            Place(player, at, target);
            yield return null;
            input.enabled = true;
            Keys(Key.E);
            yield return null;
            Assert.That(input.HandHint, Does.Contain("E").And.Contain("开门"));
            Assert.That(door.IsOpen, Is.True, "Real E opens a room door.");
            Keys();
            yield return null;
            var flower = Object.FindObjectsByType<PlaceableItem>(FindObjectsSortMode.None)
                .First(p => p.name == "Flowers" && p.transform.parent != null && p.transform.parent.name == "Central salon" && p.transform.position.y < 2.5f);
            var near = flower.transform.position - Vector3.forward * .75f;
            near.y = 1.84f;
            Place(player, near, flower.AimPoint);
            yield return null;
            Assert.That(input.HandHint, Does.Contain("短按 E 拾取鲜花").And.Contain("右手"));
            CapturePickup("flower");
            Keys(Key.E);
            yield return null;
            Keys();
            yield return null;
            Assert.That(flower.PickedUpBy, Is.SameAs(player), "Real E picks a loose prop and keeps the existing hand slot rule.");
            input.enabled = false;
        }

        [UnityTest]
        public IEnumerator TaskJournalShowsActionClueAndCollapsibleSteps()
        {
            var view = Object.FindFirstObjectByType<PalaceTaskView>();
            var manager = PalaceTaskManager.Current;
            manager.BeginRoundWithTasks(PalaceTaskManager.LocalPlayerId, player, new[] { "BA-01", "KI-02", "KI-03", "DI-03", "BE-02" }, 123);
            yield return null;
            view.Refresh();
            view.SelectRow(-1);
            yield return null;
            Assert.That(view.SelectedId, Is.Null);
            Assert.That(view.Located, Is.False);
            float foldedHeight = view.PanelRect.sizeDelta.y;
            view.SelectRow(0);
            yield return null;
            Assert.That(view.SelectedId, Is.EqualTo("BA-01"));
            Assert.That(view.SelectedHint, Is.EqualTo("清洁剂 · 综合储藏间"));
            Assert.That(view.SelectedHint, Does.Not.Contain("detergent"), "The clue tells where to search without revealing the internal answer id.");
            Assert.That(view.PanelRect.sizeDelta.y, Is.GreaterThan(foldedHeight + 20f), "Selecting a large task expands its steps and current action.");
            view.TogglePanel();
            yield return null;
            Assert.That(view.Folded, Is.True);
            Assert.That(view.SelectedHint, Is.Empty);
            view.TogglePanel();
            yield return null;
            Assert.That(view.Folded, Is.False);
            view.SelectRow(0);
            yield return null;
            Assert.That(view.SelectedId, Is.EqualTo("BA-01"), "The same digit keeps the task open.");
            view.SelectRow(1);
            yield return null;
            Assert.That(view.SelectedHint, Does.Contain("锅具 · ").And.Not.Contain("下一步"));
            view.SelectRow(3);
            yield return null;
            Assert.That(view.SelectedHint, Is.EqualTo("餐桌椅A · 餐厅"));
        }

        private static Bounds ToolBounds(PalaceTaskTool tool)
        {
            var parts = tool.GetComponentsInChildren<MeshRenderer>(true);
            Assert.That(parts, Is.Not.Empty, tool.name);
            var bounds = parts[0].bounds;
            foreach (var part in parts) bounds.Encapsulate(part.bounds);
            return bounds;
        }

        [UnityTest]
        public IEnumerator KitchenCabinetsRestToolsAndFixturesOnRealSupports()
        {
            var manager = PalaceTaskManager.Current;
            manager.BeginRoundWithTasks(PalaceTaskManager.LocalPlayerId, player, new[] { "KI-01", "KI-02", "KI-03", "KI-07", "KI-06" }, 321);
            yield return null;
            yield return null;
            foreach (var tool in Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None).Where(t => t.gameObject.activeInHierarchy && !t.Stored && !t.Installed))
            {
                var bounds = ToolBounds(tool);
                Assert.That(bounds.min.y, Is.GreaterThanOrEqualTo(1.795f), tool.name + " is embedded below the Palace floor.");
                // The pot rests on a task trigger, checked against the stove below.
                if (tool.ToolId == "pot") continue;
                var support = SupportedTop(bounds, tool.transform);
                Assert.That(support, Is.Not.Null, "No support found under " + tool.name);
                Assert.That(bounds.min.y, Is.InRange(support.Value - .006f, support.Value + .03f), tool.name + " should rest on, not sink into, its support.");
            }
            var pot = Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None).First(t => t.ToolId == "pot");
            var stove = (PalaceTaskObject)manager.GetObject("ki02_stove");
            var stoveBounds = stove.GetComponent<Collider>().bounds;
            var potBounds = ToolBounds(pot);
            Assert.That(potBounds.min.y, Is.InRange(stoveBounds.max.y - .008f, stoveBounds.max.y + .025f), "The pot starts on its stove top.");
            Assert.That(potBounds.center.x, Is.InRange(stoveBounds.min.x, stoveBounds.max.x));
            Assert.That(potBounds.center.z, Is.InRange(stoveBounds.min.z, stoveBounds.max.z));
            foreach (var flowers in Object.FindObjectsByType<Item>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                         .Where(i => i.name == "Flowers" && i is not IPalaceTaskObject))
            {
                var renderers = flowers.GetComponentsInChildren<Renderer>(true);
                Assert.That(renderers.Length, Is.GreaterThan(0), "Decor flowers have rendered parts.");
                var b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                var top = SupportedTop(b, flowers.transform);
                Assert.That(top, Is.Not.Null, "No support under " + flowers.transform.parent.name + " flowers");
                Assert.That(b.min.y, Is.InRange(top.Value - .008f, top.Value + .022f), flowers.transform.parent.name + " flowers should sit on the cabinet, not sink into it.");
            }
        }

        private static float? SupportedTop(Bounds bounds, Transform item)
        {
            float origin = bounds.max.y + .6f;
            float top = float.NegativeInfinity;
            foreach (var hit in Physics.RaycastAll(new Ray(new Vector3(bounds.center.x, origin, bounds.center.z), Vector3.down),
                         origin - (bounds.min.y - .35f), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider == null || hit.transform.IsChildOf(item) || hit.normal.y < .9f || hit.point.y > bounds.min.y + .32f || hit.point.y < bounds.min.y - .35f) continue;
                top = Mathf.Max(top, hit.point.y);
            }
            return float.IsNegativeInfinity(top) ? null : top;
        }

        [UnityTest]
        public IEnumerator WorkingHandAnimationsDifferAndNeverStick()
        {
            // Sample every gesture at the same simulation time even on a slow graphics runner.
            float previous = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = 1f / 60f;
                yield return CheckHandGestures();
            }
            finally { Time.captureDeltaTime = previous; }
        }

        private IEnumerator CheckHandGestures()
        {
            var appearance = player.GetComponent<PlayerAppearance>();
            var arm = appearance.GetHandBone(false);
            Vector3 baseline = arm.position;
            var positions = new Vector3[4];
            var animations = new[] { HandAnimation.Open, HandAnimation.Pickup, HandAnimation.Place, HandAnimation.Throw };
            for (int i = 0; i < animations.Length; i++)
            {
                appearance.PlayGesture(animations[i], HandSide.Right);
                yield return new WaitForSeconds(.10f);
                Assert.That(appearance.ActiveAnimation, Is.EqualTo(animations[i]));
                positions[i] = arm.position;
                Assert.That(Vector3.Distance(positions[i], baseline), Is.GreaterThan(.025f), animations[i] + " should visibly move the arm.");
                Assert.That(Vector3.Distance(positions[i], baseline), Is.LessThan(.20f), animations[i] + " must stay a compact first-person motion instead of filling the camera.");
                yield return new WaitForSeconds(.40f);
                Assert.That(appearance.ActiveAnimation, Is.EqualTo(HandAnimation.Reach), animations[i] + " expires without sticking.");
                Assert.That(Vector3.Distance(arm.position, baseline), Is.LessThan(.03f), animations[i] + " returns the rig to rest.");
            }
            for (int a = 0; a < positions.Length; a++)
                for (int b = a + 1; b < positions.Length; b++)
                    Assert.That(Vector3.Distance(positions[a], positions[b]), Is.GreaterThan(.018f), animations[a] + " and " + animations[b] + " must not reuse one arm pose.");
        }

        [UnityTest]
        public IEnumerator ActivelyThrownItemStaysVisibleAfterLanding()
        {
            var item = Object.FindObjectsByType<PlaceableItem>(FindObjectsSortMode.None)
                .First(i => i.name == "Flowers" && i.transform.parent != null && i.transform.parent.name == "Central salon" && i.transform.position.y < 2.5f);
            var near = item.transform.position - Vector3.forward * .75f;
            near.y = 1.84f;
            Place(player, near, item.AimPoint);
            yield return null;
            input.enabled = true;
            Keys(Key.E);
            yield return null;
            Keys();
            yield return null;
            Assert.That(item.PickedUpBy, Is.SameAs(player));
            Keys(Key.E);
            yield return new WaitForSeconds(input.ThrowAimHoldSeconds + .20f);
            Assert.That(input.AimingThrow, Is.True, "Holding E enters the existing throw aim.");
            Assert.That(item.GetComponentsInChildren<Renderer>(true).All(r => !r.enabled), Is.True, "The original renderer is hidden only while carried.");
            Keys();
            yield return null;
            yield return null;
            Assert.That(item.PickedUpBy, Is.Null);
            var renderers = item.GetComponentsInChildren<Renderer>(true);
            Assert.That(renderers.Length, Is.GreaterThan(0));
            Assert.That(renderers.All(r => r.enabled && r.gameObject.activeInHierarchy && !r.forceRenderingOff), Is.True, "Throw must restore the original visuals.");
            Assert.That(item.gameObject.activeInHierarchy, Is.True);
            Assert.That(item.Stored, Is.False);
            Assert.That(item.IsFollowing, Is.False);
            Assert.That(renderers.All(r => ((world.Camera.Output.cullingMask & (1 << r.gameObject.layer)) != 0)), Is.True, "The thrown renderer must stay on a camera-visible layer.");
            var start = item.transform.position;
            yield return new WaitForSeconds(.35f);
            Assert.That((item.transform.position - start).sqrMagnitude, Is.GreaterThan(.01f), "The thrown item leaves the hand and travels.");
            yield return new WaitForSeconds(1.2f);
            Assert.That(float.IsFinite(item.transform.position.x + item.transform.position.y + item.transform.position.z), Is.True);
            Assert.That(item.transform.position.y, Is.GreaterThan(0f), "The thrown item lands in the map rather than falling out of the world.");
            Assert.That(renderers.All(r => r.enabled && r.gameObject.activeInHierarchy && !r.forceRenderingOff), Is.True, "The landed item remains visible.");
            input.enabled = false;
        }

        [UnityTest]
        public IEnumerator ThrownItemStunsRecoversBlocksMotionAndDeduplicates()
        {
            var item = Object.FindObjectsByType<PlaceableItem>(FindObjectsSortMode.None)
                .First(i => i.name == "Flowers" && i.transform.parent != null && i.transform.parent.name == "Central salon" && i.transform.position.y < 2.5f);
            var nearItem = item.transform.position - Vector3.forward * .75f;
            nearItem.y = 1.84f;
            Place(player, nearItem, item.AimPoint);
            item.ThrowSpeed = 6f;
            item.ThrowUpwardSpeed = 0f;
            Assert.That(item.Pickup(player, HandSide.Right), Is.True);
            yield return CheckStun(item);
        }

        [UnityTest]
        public IEnumerator PalaceItemsWeightStunsAtConfiguredSpeed()
        {
            var weight = Object.FindObjectsByType<PalaceItem>(FindObjectsSortMode.None)
                .First(i => !i.Reward && i.Spec.model == "Weight");
            weight.Take(player);
            yield return CheckStun(weight);
        }

        private IEnumerator CheckStun(Item item)
        {
            Place(player, new Vector3(0f, 1.84f, 11f), new Vector3(0f, 1.84f, 13.7f));
            dummy = Object.Instantiate(world.PlayerPrefab, new Vector3(0f, 1.84f, 13.65f), Quaternion.LookRotation(Vector3.back));
            var dummyInput = dummy.GetComponent<PlayerInput>();
            dummyInput.enabled = false;
            dummyInput.CaptureMouse = false;
            var dummyMovement = dummy.GetComponent<Movement>();
            dummyMovement.SetControl(true);
            dummyInput.enabled = true;
            var dummyAppearance = dummy.GetComponent<PlayerAppearance>();
            var avatar = dummy.GetComponent<Avatar>();
            Physics.SyncTransforms();
            Assert.That(item.Throw(player, Vector3.forward), Is.True);
            item.SendMessage("CheckMovingImpact");
            Assert.IsFalse(avatar.IsStunned, "A distant target at the same elevation has not been hit.");
            for (int frame = 0; frame < 180 && !avatar.IsStunned; frame++)
            {
                yield return null;
                dummyMovement.Move(Vector2.zero, Time.deltaTime);
            }
            Assert.That(avatar.IsStunned, Is.True, $"A thrown item must stun the hit player. item={item.transform.position}, dummy={dummy.transform.position}, speed={item.CurrentVelocity}");
            Assert.That(avatar.StunEvents, Is.EqualTo(1));
            Assert.That(avatar.StunFeedbackPlays, Is.EqualTo(1), "Stun starts with one audible cue.");
            Assert.That(dummyMovement.Stunned, Is.True);
            Assert.That(dummyAppearance.StunAmount, Is.GreaterThan(0f));
            yield return new WaitForSeconds(.20f);
            Assert.That(dummyAppearance.StunAmount, Is.GreaterThan(.6f), "The body wobble and raised arms blend in.");
            Assert.That(avatar.StunRemaining, Is.GreaterThan(0f));
            avatar.ReportImpact(8f);
            Assert.That(avatar.StunEvents, Is.EqualTo(1), "A second hit while stunned cannot restart or stack the stun.");
            var start = dummy.transform.position;
            Keys(Key.W);
            yield return new WaitForSeconds(.15f);
            Keys();
            yield return null;
            Assert.That(Vector3.ProjectOnPlane(dummy.transform.position - start, Vector3.up).magnitude, Is.LessThan(.01f), "Real movement input is blocked while stunned.");
            float duration = avatar.LastStunDuration;
            Assert.That(duration, Is.InRange(Avatar.MinStunSeconds, Avatar.MaxStunSeconds));
            // Observe the first recovered frame, even if scene loading made earlier waits overshoot.
            float deadline = Time.time + duration + .5f;
            while (avatar.IsStunned && Time.time < deadline) yield return null;
            Assert.That(avatar.IsStunned, Is.False);
            Assert.That(dummyMovement.Stunned, Is.False);
            Assert.That(avatar.StunEvents, Is.EqualTo(1));
            avatar.ReportImpact(6f);
            Assert.That(avatar.StunEvents, Is.EqualTo(1), "Immediate post-recovery contact stays inside the deduplication grace window.");
            yield return new WaitForSeconds(Avatar.StunGraceSeconds + .3f);
            Assert.That(dummyAppearance.StunAmount, Is.Zero, "The stun animation fully returns to rest.");
            start = dummy.transform.position;
            Keys(Key.W);
            yield return new WaitForSeconds(.25f);
            Keys();
            yield return null;
            Assert.That(Vector3.ProjectOnPlane(dummy.transform.position - start, Vector3.up).magnitude, Is.GreaterThan(.05f), "Real movement resumes after recovery.");
            avatar.ReportImpact(6f);
            Assert.That(avatar.StunEvents, Is.EqualTo(2), "A later valid hit can stun again after the grace window.");
            Assert.That(avatar.IsStunned, Is.True);
        }
    }
}
#endif
