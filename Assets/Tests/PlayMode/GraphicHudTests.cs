#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Player;
using NatureCalls.Tasks;
using NatureCalls.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.Tests
{
    public sealed class InteractionVisibilityTests
    {
        [UnityTest]
        public IEnumerator BuildScenes()
        {
            var missing = new System.Collections.Generic.List<string>();
            int checkedScenes = 0;
            for(int i=0;i<SceneManager.sceneCountInBuildSettings;i++)
            {
                Match.End();
                string path=SceneUtility.GetScenePathByBuildIndex(i);
                if(!path.StartsWith("Assets/Scenes/"))continue;
                checkedScenes++;
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path,new LoadSceneParameters(LoadSceneMode.Single));
                yield return null;
                yield return null;
                var entries=InteractionRegistry.All.ToArray();
                Debug.Log($"AUDIT {path} {entries.Length}");
                if (path.EndsWith("/Smoke.unity")) continue;
                Assert.IsNotEmpty(entries, path);
                var cross = Object.FindFirstObjectByType<Crosshair>();
                Assert.IsNotNull(Object.FindFirstObjectByType<HandBar>(), path);
                Assert.IsNotNull(cross, path);
                var world = Object.FindFirstObjectByType<Playground>();
                Assert.IsNotNull(world.Camera.Output, path);
                // Inspect all rooms at once, including lamps culled from the spawn camera.
                var visibility = Object.FindFirstObjectByType<PalaceVisibility>();
                if (visibility) visibility.enabled = false;
                int inspected = 0;
                bool rendered = false;
                void Check(IInteractable entry)
                {
                    if (entry is Item item && (item.Stored || item.IsPickedUp) ||
                        entry is PalaceTaskObject task && !task.Presented ||
                        entry is PalaceTaskMovable movable && movable.PhysicalItem != movable ||
                        entry is PrisonSeize seize && seize.Target == seize.transform) return;
                    if (entry is RepairPoint repair)
                    {
                        if (!repair.HitArea || !repair.HitArea.enabled) return;
                        repair.Break(); // The marker is only shown while broken.
                    }
                    if (entry is PipeControl control)
                        Assert.IsNotNull(ItemIcons.Glyph(control.Action == PipeAction.Valve ? "turn" : "fit"));
                    inspected++;
                    if (entry is PalaceTaskTool { ToolId: "bag_full" } bag)
                        bag.RevealBag(); // The closed bin deliberately hides it and rejects pickups.
                    cross.Outline.Show(entry, TargetOutline.Usable, world.Camera.Output);
                    Assert.AreSame(entry, cross.Outline.Target);
                    Assert.AreEqual(Color.white, cross.Outline.Color);
                    if (!cross.Outline.Renderers.Any(p=>p.gameObject.activeInHierarchy && p.enabled && !p.forceRenderingOff &&
                        p.sharedMaterial && p.bounds.size.sqrMagnitude > 0 && p.bounds.SqrDistance(entry.AimPoint)<=2.25f))
                        missing.Add($"{path} {entry.GetType().Name} {entry.Target?.name} {entry.AimPoint}");
                    if (entry is SpaceHandrail rail && cross.Outline.Renderers.Count > 0)
                    {
                        bool edge = RendersWhiteEdge(world.Camera.Output, cross.Outline);
                        if (!edge) missing.Add($"{path} rail {rail.AimPoint} has no edge from inside the cabin");
                        rendered |= edge;
                    }
                    else if (!rendered && cross.Outline.Renderers.Count > 0)
                        rendered = RendersWhiteEdge(world.Camera.Output, cross.Outline);
                }
                foreach(var entry in entries.Where(e => e is not SpaceHandrail)) Check(entry);
                var rails = entries.OfType<SpaceHandrail>().ToArray();
                if (rails.Length > 0)
                {
                    // The loose steel plate covers D's second rail. E must select the plate
                    // until it has actually been picked up. Never draw the rail through it.
                    var plate = entries.OfType<SpaceRepairItem>().Single(p => p.name == "Steel plate");
                    var behind = rails.OrderBy(r => Vector3.Distance(r.AimPoint, plate.AimPoint)).First();
                    var player = world.OfflinePlayer;
                    var input = player.GetComponent<PlayerInput>();
                    input.CaptureMouse = false;
                    var controller = player.GetComponent<CharacterController>();
                    controller.enabled = false;
                    player.transform.position = behind.AimPoint + Vector3.forward * 1.5f + Vector3.down * 1.4f;
                    controller.enabled = true;
                    player.LookAt(behind.AimPoint);
                    Physics.SyncTransforms();
                    yield return null;
                    yield return null;
                    Assert.AreSame(plate, input.AimTarget);
                    Assert.AreSame(plate, cross.Outline.Target);
                    Assert.IsTrue(input.TryInteract());
                    yield return null;
                    yield return null;
                    Assert.AreSame(behind, input.AimTarget);
                    Assert.AreSame(behind, cross.Outline.Target);
                    foreach (var rail in rails) Check(rail);
                }
                if (PalaceTaskManager.Current is { } manager && manager)
                {
                    var ids = manager.Catalog.Definitions.Select(d => d.TaskId).ToArray();
                    for (int start = 0; start < ids.Length; start += 5)
                    {
                        manager.BeginRoundWithTasks(PalaceTaskManager.LocalPlayerId, world.OfflinePlayer,
                            ids.Skip(start).Take(5).ToArray(), 123);
                        yield return null;
                        foreach (var entry in InteractionRegistry.All.OfType<IPalaceTaskObject>().OfType<IInteractable>()) Check(entry);
                    }
                }
                if (visibility) visibility.enabled = true;
                cross.Outline.Hide();
                Assert.IsTrue(rendered, path + " did not draw a white edge");
                Debug.Log($"OUTLINES {path} {inspected}");
            }
            Assert.Greater(checkedScenes,0);
            Assert.IsEmpty(missing,string.Join("\n",missing));
        }

        // Compare the same camera and model with the outline pass on and off, without advancing time.
        internal static bool RendersWhiteEdge(UnityEngine.Camera camera, TargetOutline outline)
        {
            var part = outline.Renderers.OrderByDescending(p => p.bounds.size.sqrMagnitude).First();
            var bounds = part.bounds;
            if (bounds.size.magnitude < .05f) return false;
            var saved = new Pose(camera.transform.position, camera.transform.rotation);
            var original = camera.targetTexture;
            var previous = RenderTexture.active;
            var texture = RenderTexture.GetTemporary(320, 240, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(320, 240, TextureFormat.RGB24, false);
            Color32[] Frame()
            {
                camera.Render();
                RenderTexture.active = texture;
                pixels.ReadPixels(new Rect(0, 0, 320, 240), 0, 0);
                return pixels.GetPixels32();
            }
            try
            {
                camera.targetTexture = texture;
                var direction = new Vector3(.4f, -.6f, 1).normalized;
                if (outline.Target is SpaceHandrail rail)
                {
                    var model = part.transform;
                    while (model.parent && model.parent != rail.transform.parent) model = model.parent;
                    direction = model.forward;
                }
                float distance = outline.Target is SpaceHandrail ? .85f : Mathf.Max(.4f, bounds.size.magnitude * 1.2f);
                if (outline.Target is PipeControl { Action: PipeAction.Float } port)
                {
                    direction = Vector3.left;
                    bounds.center = port.AimPoint;
                    distance = port.Internal ? .48f : .85f;
                }
                camera.transform.SetPositionAndRotation(bounds.center - direction * distance,
                    Quaternion.LookRotation(direction));
                var on = Frame();
                outline.Hide();
                var off = Frame();
                int white = 0;
                for (int i = 0; i < on.Length; i++)
                    if (on[i].r > 190 && on[i].g > 190 && on[i].b > 190 &&
                        on[i].r + on[i].g + on[i].b > off[i].r + off[i].g + off[i].b + 90) white++;
                Debug.Log($"EDGE {part.name} {white}");
                return white >= 10;
            }
            finally
            {
                camera.transform.SetPositionAndRotation(saved.position, saved.rotation);
                camera.targetTexture = original;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(texture);
                Object.Destroy(pixels);
            }
        }
        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Match.End();
            var scene=SceneManager.GetActiveScene();
            SceneManager.CreateScene("Visibility cleanup");
            yield return SceneManager.UnloadSceneAsync(scene);
        }
    }

    /// <summary>Hand bar, crosshair outline and item pictures in the real Palace.</summary>
    public sealed class GraphicHudTests
    {
        private Playground world;
        private Movement player;
        private PlayerInput input;
        private HandBar bar;
        private Crosshair crosshair;

        [UnitySetUp]
        public IEnumerator Load()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Palace.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            world = Object.FindFirstObjectByType<Playground>();
            player = world.OfflinePlayer;
            input = player.GetComponent<PlayerInput>();
            input.CaptureMouse = false;
            bar = Object.FindFirstObjectByType<HandBar>();
            crosshair = Object.FindFirstObjectByType<Crosshair>();
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Match.End();
            // The next fixture looks its objects up by type and must not find this scene's.
            var scene = SceneManager.GetSceneByPath("Assets/Scenes/Palace.unity");
            if (!scene.isLoaded) yield break;
            if (SceneManager.sceneCount == 1) SceneManager.CreateScene("Runtime test cleanup");
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        private static bool Graphics => SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;

        private void Place(Vector3 position, Vector3 aim)
        {
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = position;
            player.LookAt(aim);
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        private PlaceableItem AimAtFlowers()
        {
            var flower = Object.FindObjectsByType<PlaceableItem>(FindObjectsSortMode.None)
                .First(p => p.name == "Flowers" && p.transform.parent != null && p.transform.parent.name == "Central salon" && p.transform.position.y < 2.5f);
            var near = flower.transform.position - Vector3.forward * .75f;
            near.y = 1.84f;
            Place(near, flower.AimPoint);
            return flower;
        }

        [UnityTest]
        public IEnumerator PalaceContactAudit()
        {
            yield return null;
            var tool = Object.FindFirstObjectByType<Screwdriver>();
            Assert.AreEqual("Screwdriver", tool.GetComponent<MeshFilter>().sharedMesh.name);
            Assert.AreEqual(1, tool.GetComponentsInChildren<Collider>().Length);
            var repairs = Object.FindObjectsByType<RepairPoint>(FindObjectsSortMode.None);
            foreach (var repair in repairs)
            {
                Assert.IsFalse(repair.GetComponentsInChildren<MeshRenderer>(true)
                    .Any(m => m.enabled && m.name is "Fault" or "Completion" or "FaucetModel"), repair.name);
                if (repair.name == "BulbPoint") Assert.AreSame(repair.transform.parent, repair.ContactSurface);
                if (repair.name == "FaucetPoint")
                    Assert.AreEqual("Gilt", repair.ContactSurface.GetComponent<Renderer>().sharedMaterial.name);
            }
            var lamp = repairs.First(r => r.name == "BulbPoint" && r.transform.parent.parent.name == "Central salon");
            lamp.Break();
            Place(lamp.transform.position + new Vector3(.35f, -2.5f, 0), lamp.AimPoint);
            tool.Take(player);
            input.RefreshFocus();
            Assert.AreSame(lamp, input.Focus);
            Assert.IsTrue(lamp.Perform(input.AimContext));
            lamp.Advance(lamp.Config.Duration);
            Assert.AreEqual(RepairState.Normal, lamp.State);
            yield return null;
            yield return null;
            var parts = new System.Collections.Generic.List<Renderer>();
            TargetOutline.Collect(lamp, parts);
            Assert.IsNotEmpty(parts);
            Assert.IsTrue(parts.All(m => m.transform.IsChildOf(lamp.ContactSurface) && !m.GetComponentInParent<FixtureSwitch>()));
            Assert.That(parts.Min(m => m.bounds.SqrDistance(lamp.AimPoint)), Is.LessThan(.001f));
            var flush = Object.FindFirstObjectByType<ToiletFlushButton>();
            Assert.AreSame(flush.transform, repairs.Single(r => r.name == "FlushHandlePoint").ContactSurface);
            var ports = Object.FindObjectsByType<PipeControl>(FindObjectsSortMode.None);
            Assert.That(ports.All(p => p.GetComponentsInChildren<Renderer>(true).Length == 0), Is.True);
            var floats = ports.Where(p => p.Action == PipeAction.Float).ToArray();
            Assert.AreEqual(2, floats.Length);
            foreach (var port in floats)
            {
                Assert.IsTrue(port.ContactSurface);
                Assert.AreEqual(port.Internal ? "检修侧墙" : "供排水检修立管", port.ContactSurface.name);
                Assert.IsFalse(port.Owns(port.Pipe.Toilet.transform));
                crosshair.Outline.Show(port, Color.white, world.Camera.Output);
                Assert.AreSame(port.ContactSurface, crosshair.Outline.Renderers.Single().transform);
                Assert.IsTrue(InteractionVisibilityTests.RendersWhiteEdge(world.Camera.Output, crosshair.Outline), port.name);
            }
        }

        [UnityTest]
        public IEnumerator PalaceFloatAndRiserContactsResolveOnTheActualSurfaces()
        {
            yield return null;
            var ports = Object.FindObjectsByType<PipeControl>(FindObjectsSortMode.None);
            var wrench = Object.FindFirstObjectByType<Wrench>();
            player.GetComponent<PlayerAppearance>().SetBodyType(Core.PlayerBodyType.Tall);
            wrench.Take(player);
            foreach (var valve in ports.Where(p => p.Action == PipeAction.Valve && p.Pipe.Level < 2))
            {
                var at = valve.AimPoint + Vector3.right * .85f;
                at.y = 1.84f;
                Place(at, valve.AimPoint);
                input.RefreshFocus();
                Assert.AreSame(valve, input.Focus, valve.Pipe.name);
                var regulator = ports.Single(p => p.Pipe == valve.Pipe && p.Action == PipeAction.Regulator);
                valve.Pipe.ValveOpen = false;
                valve.Pipe.RegulatorRepair.Break();
                Assert.AreSame(regulator, input.ToolTarget(wrench));
                valve.Pipe.ValveOpen = true;
            }
            foreach (var p in ports.Where(p => p.Action == PipeAction.Float).OrderBy(p => p.Internal))
            {
                p.Pipe.FloatRepair.Break();
                if (p.Internal)
                {
                    wrench.Store(wrench.transform.position);
                    player.GetComponent<PlayerAppearance>().SetBodyType(Core.PlayerBodyType.Swift);
                }
                var at = p.AimPoint + Vector3.right * (p.Internal ? .38f : .85f);
                at.y = p.Internal ? .84f : 1.84f;
                Place(at, p.AimPoint);
                player.RefreshVentPosture();
                player.LookAt(p.AimPoint);
                Assert.AreEqual(p.Internal, player.IsCrawling);
                input.RefreshFocus();
                Assert.AreSame(p, input.Focus, $"{p.name} eye={player.ViewOrigin} can={p.CanInteract(input.AimContext)}");
                Assert.IsTrue(input.TryInteract(), p.name);
                p.Pipe.Advance(p.Duration);
                Assert.IsFalse(p.Pipe.FloatFault);
            }
        }

        [UnityTest]
        public IEnumerator SeatedEOutlinesTheToiletWithoutTheStandingCrosshair()
        {
            var toilet = Object.FindFirstObjectByType<Toilet>();
            var front = toilet.TargetCenter + toilet.SittingRotation * Vector3.forward * .8f;
            front.y = 1.84f;
            Place(front, toilet.TargetCenter);
            Assert.IsTrue(input.TryToilet());
            yield return new WaitForSeconds(.9f);
            Assert.IsFalse(crosshair.Visible);
            Assert.That(bar.Actions, Does.Contain("E use"));
            Assert.AreSame(toilet, crosshair.Outline.Target);
            Assert.AreEqual(Color.white, crosshair.Outline.Color);
            Assert.IsNotEmpty(crosshair.Outline.Renderers);
        }

        [UnityTest]
        public IEnumerator ValveCueMatchesTheControlUnderTheCrosshair()
        {
            var valve = Object.FindObjectsByType<PipeControl>(FindObjectsSortMode.None)
                .Single(p => p.Pipe.Sink && p.Pipe.Sink.transform.parent.name=="WC" && p.Action==PipeAction.Valve);
            var sink = valve.Pipe.Sink.transform;
            Place(sink.position + sink.forward*1.05f + Vector3.up*.05f, valve.AimPoint);
            yield return null;
            yield return null;
            input.RefreshFocus();
            Assert.AreSame(valve, input.Focus, input.FocusPrompt);
            Assert.AreSame(valve, crosshair.PipeTarget);
            Assert.IsNotEmpty(crosshair.Outline.Renderers);
            Assert.IsTrue(input.TryInteract());
            yield return new WaitForSeconds(valve.Duration+.2f);
            Assert.IsFalse(valve.Pipe.ValveOpen);
            player.LookAt(player.ViewOrigin + sink.forward);
            yield return null;
            yield return null;
            Assert.AreNotSame(valve, crosshair.PipeTarget);
        }

        // Moves the overlay canvases onto the camera for one frame, so the file shows what the player sees.
        private void Capture(string name)
        {
            var folder = System.Environment.GetEnvironmentVariable("NATURECALLS_CAPTURE_PATH");
            if (string.IsNullOrEmpty(folder) || !Graphics) return;
            System.IO.Directory.CreateDirectory(folder);
            var camera = world.Camera.Output;
            var overlays = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .Where(c => c.isRootCanvas && c.enabled && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
            var target = RenderTexture.GetTemporary(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            camera.targetTexture = target;
            foreach (var canvas in overlays)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = .3f;
            }
            Canvas.ForceUpdateCanvases();
            foreach (var scaler in Object.FindObjectsByType<CanvasScaler>(FindObjectsSortMode.None))
                scaler.SendMessage("Handle", SendMessageOptions.DontRequireReceiver);
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            image.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name + ".png"), image.EncodeToPNG());
            camera.targetTexture = null;
            foreach (var canvas in overlays) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(image);
        }

        [UnityTest]
        public IEnumerator AimedItemIsOutlinedAndPreviewedInTheHandThatTakesIt()
        {
            var flower = AimAtFlowers();
            yield return null;
            yield return null;
            Assert.That(input.AimTarget, Is.SameAs(flower));
            Assert.That(crosshair.Outline.Target, Is.SameAs(flower));
            Assert.That(crosshair.Outline.Color, Is.EqualTo(TargetOutline.Usable));
            Assert.That(crosshair.Outline.Renderers, Is.Not.Empty);
            Assert.That(crosshair.Outline.Renderers.All(r => r.transform.IsChildOf(flower.transform)), Is.True);
            Assert.That(crosshair.Outline.Renderers.All(r => !r.HasPropertyBlock()), Is.True, "Pointing must not recolour the model.");
            Assert.That(bar.Actions, Is.EqualTo(new[] { "E grab" }));
            if (Graphics)
            {
                Assert.That(bar.Picture(false), Is.Not.Null, "The empty active hand previews the item.");
                Assert.That(bar.Picture(true), Is.Null);
            }
            Capture("aim-empty");

            var wrench = Object.FindFirstObjectByType<Wrench>();
            wrench.ApplySharedPickup(player, HandSide.Right);
            yield return null;
            yield return null;
            Assert.That(bar.Actions, Is.EqualTo(new[] { "E grab", "E throw", "F use" }));
            if (Graphics) Assert.That(bar.Picture(true), Is.Not.Null, "With the active hand full the free hand previews it.");
            Capture("aim-one-held");

            var mop = Object.FindObjectsByType<Item>(FindObjectsSortMode.None).First(Mop.IsMop);
            mop.ApplySharedPickup(player, HandSide.Left);
            yield return null;
            yield return null;
            Assert.That(crosshair.Outline.Color, Is.EqualTo(TargetOutline.Unavailable), "Both hands are full.");
            Assert.That(bar.Actions, Does.Not.Contain("E grab"));
            Assert.That(bar.transform.Find("Right hand/ring").GetComponent<Image>().color, Is.EqualTo(Color.white));
            Capture("aim-full");
            input.SetActiveHand(HandSide.Left);
            Place(player.transform.position, player.transform.position + Vector3.up * 6 + Vector3.back);
            yield return new WaitForSeconds(.3f);
            Assert.That(bar.Actions, Does.Contain("F sweep"));
            Capture("mop-left");
        }

        [UnityTest]
        public IEnumerator FixturesAreOutlinedWithoutTheirContents()
        {
            foreach (var cabinet in Object.FindObjectsByType<HingedContainer>(FindObjectsSortMode.None))
            {
                var parts = new System.Collections.Generic.List<Renderer>();
                TargetOutline.Collect(cabinet, parts);
                Assert.That(parts, Is.Not.Empty, cabinet.name);
                Assert.That(parts.All(p => p.GetComponentInParent<Item>() == null || !p.GetComponentInParent<Item>().transform.IsChildOf(cabinet.transform)), Is.True);
            }
            foreach (var stool in Object.FindObjectsByType<HardStool>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var parts = new System.Collections.Generic.List<Renderer>();
                TargetOutline.Collect(stool, parts);
                Assert.That(parts.Any(p => p.GetComponent<Wisps>()), Is.False, "The smell is not outlined.");
            }
            var bare = InteractionRegistry.All.Where(target => target is not Item)
                .Where(target => { var parts = new System.Collections.Generic.List<Renderer>(); TargetOutline.Collect(target, parts); return parts.Count == 0; })
                .Select(target => $"{target.GetType().Name} {target.Target.name}").Distinct().ToArray();
            Debug.Log("NO_OUTLINE " + string.Join(" | ", bare));
            var wide = InteractionRegistry.All.Select(target =>
            {
                var parts = new System.Collections.Generic.List<Renderer>();
                TargetOutline.Collect(target, parts);
                if (parts.Count == 0) return "";
                var bounds = parts[0].bounds;
                foreach (var part in parts) bounds.Encapsulate(part.bounds);
                return bounds.size.magnitude > 5 ? $"{target.GetType().Name} {target.Target.name} {bounds.size}" : "";
            }).Where(text => text.Length > 0).Distinct();
            Debug.Log("WIDE_OUTLINE " + string.Join(" | ", wide));
            var door = Object.FindObjectsByType<Door>(FindObjectsSortMode.None).First(d => d.name == "Bath WC door");
            door.SetOpen(false);
            var target = door.Panel.bounds.center;
            target.y = door.transform.position.y + Movement.StandingEyeHeight;
            Place(target + door.Leaf.forward * 1.2f - Vector3.up * Movement.StandingEyeHeight, target);
            yield return null;
            yield return null;
            Assert.That(crosshair.Outline.Target, Is.SameAs(door));
            Assert.That(bar.Actions, Is.EqualTo(new[] { "E use" }));
            Capture("aim-door");
        }

        [UnityTest]
        public IEnumerator TaskStepsShowTheActionAndWhetherTheHandMustBeEmpty()
        {
            var manager = PalaceTaskManager.Current;
            foreach (var fixture in Object.FindObjectsByType<PalaceTaskObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                foreach (var rule in fixture.Rules)
                {
                    var name = PalaceTaskHint.Gesture(rule);
                    Assert.That(name, Is.Not.Null, fixture.ObjectId + " " + rule.RuleId);
                    Assert.That(ItemIcons.Glyph(name), Is.Not.Null, name);
                }
            manager.BeginRoundWithTasks(PalaceTaskManager.LocalPlayerId, player, new[] { "DI-06", "BA-01", "KI-02", "HA-07", "BE-02" }, 123);
            yield return null;
            var view = Object.FindFirstObjectByType<PalaceTaskView>();
            view.Refresh();
            view.SelectRow(0);
            var table = (PalaceTaskObject)manager.GetObject("di06_table");
            var service = manager.Supply("DI-06", "tableware_set");
            yield return null;
            Assert.That(view.Pictured, Is.EqualTo("grab"), "First fetch the tableware.");
            var context = new InteractionContext(player, 0, false, null);
            service.ApplySharedPickup(player, HandSide.Right);
            // The hem has to answer all along both sides. Cups and candlesticks on top stay targets of their own.
            var top = table.Source.GetComponent<BoxCollider>().bounds;
            int cloths = 0, stands = 0;
            var seen = new System.Collections.Generic.List<string>();
            Vector3 stand = default, aim = default;
            foreach (float side in new[] { -1f, 1f })
                for (int i = -3; i <= 3; i++)
                {
                    var edge = new Vector3(top.center.x + side * top.extents.x, top.max.y, top.center.z + top.extents.z * i / 3.5f);
                    var from = new Vector3(edge.x + side * .55f, top.min.y, edge.z);
                    Place(from, edge);
                    yield return null;
                    yield return null;
                    // Chairs line the table and push the player into the gaps. Look at the hem straight ahead from there.
                    var feet = player.transform.position;
                    if ((feet.x - edge.x) * side < .3f || Mathf.Abs(feet.z - top.center.z) > top.extents.z - .1f) continue;
                    var hem = new Vector3(edge.x, edge.y - .1f, feet.z);
                    player.LookAt(hem);
                    yield return null;
                    yield return null;
                    stands++;
                    seen.Add($"{(input.AimTarget as Component)?.name ?? "-"}@{player.transform.position}/{player.ViewRay.direction}");
                    if (ReferenceEquals(input.AimTarget, table)) { cloths++; stand = player.transform.position; aim = hem; }
                }
            Assert.That(stands, Is.GreaterThanOrEqualTo(4));
            Assert.That(cloths, Is.EqualTo(stands), string.Join("\n", seen));
            Place(stand, aim);
            yield return null;
            yield return null;
            Assert.That(view.Pictured, Is.EqualTo("grab"));
            Assert.That(input.AimTarget, Is.SameAs(table));
            Assert.That(bar.Actions, Does.Contain("F grab"));
            Assert.That(table.TryRule("clear_items", context), Is.True);
            yield return null;
            yield return null;
            Assert.That(view.Pictured, Is.EqualTo("hand grab"), "The old cloth comes off with a bare hand.");
            Assert.That(input.AimTarget, Is.SameAs(table));
            Assert.That(bar.Actions, Is.EqualTo(new[] { "E grab" }),
                $"After clearing the table: {service.name} still held = {service.IsPickedUp}, active item = {input.HeldItem?.name}");
            Capture("task-bare-hand");

            // With a tool in the active hand the fixture used to vanish from the HUD without a reason.
            var detergent = manager.Supply("BA-01", "detergent");
            detergent.ApplySharedPickup(player, HandSide.Right);
            // This close, the whole table is within reach as furniture to carry. The step on it comes first.
            Place(new Vector3(aim.x + Mathf.Sign(stand.x - aim.x) * .4f, stand.y, stand.z), aim);
            yield return null;
            yield return null;
            Assert.That(input.Focus, Is.Not.SameAs(table));
            Assert.That(input.AimTarget, Is.SameAs(table));
            Assert.That(crosshair.Outline.Color, Is.EqualTo(TargetOutline.Unavailable));
            Assert.That(bar.WantedHand, Is.EqualTo("left grab"));
            Capture("task-hand-occupied");
            input.SetActiveHand(HandSide.Left);
            yield return null;
            yield return null;
            Assert.That(bar.WantedHand, Is.Empty);
            Assert.That(bar.Actions, Is.EqualTo(new[] { "E grab" }));
            Assert.That(table.TryRule("remove_old_cloth", context), Is.True);
            yield return null;
            Assert.That(view.Pictured, Is.EqualTo("grab"), "Next fetch the new cloth.");
            var cloth = manager.Supply("DI-06", "new_tablecloth");
            cloth.ApplySharedPickup(player, HandSide.Left);
            yield return null;
            yield return null;
            Assert.That(view.Pictured, Is.EqualTo("fit"));
            Assert.That(bar.Actions, Is.EqualTo(new[] { "E drop", "E throw", "F fit" }), "Laying the cloth must not look like putting it down.");
            Capture("task-lay-cloth");
            Assert.That(table.TryRule("install_new_cloth", context), Is.True);
            yield return null;
            yield return null;
            Assert.That(view.Pictured, Is.EqualTo("hand wipe"));
            Capture("task-smooth");
            Assert.That(table.TryRule("spread_cloth", context), Is.True);
            yield return null;
            yield return null;
            Assert.That(view.Pictured, Is.EqualTo("hand align"));
        }

        private static float Edge(RectTransform rect, int corner)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return corners[corner].y;
        }

        [UnityTest]
        public IEnumerator MapLabelsClearTheHands([Values("Playground", "MapLayoutPrototype", "Map1", "Map2",
            "Map3", "Gallery", "SpaceMapV2Prototype")] string scene)
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode($"Assets/Scenes/{scene}.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            world = Object.FindFirstObjectByType<Playground>();
            world.OfflinePlayer.GetComponent<PlayerInput>().CaptureMouse = false;
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
            bar = Object.FindFirstObjectByType<HandBar>();
            Assert.That(bar.Visible, Is.True, scene);
            var area = new Rect(Screen.width * .5f - 185 * HandBar.ScreenScale, 0,
                370 * HandBar.ScreenScale, HandBar.Top * HandBar.ScreenScale);
            foreach (var text in Object.FindObjectsByType<Text>(FindObjectsSortMode.None))
            {
                if (!text.enabled || string.IsNullOrWhiteSpace(text.text) || text.transform.IsChildOf(bar.transform) ||
                    !text.canvas || text.canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                var corners = new Vector3[4];
                text.rectTransform.GetWorldCorners(corners);
                Assert.That(area.Overlaps(Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y)),
                    Is.False, scene + " / " + text.name + " / " + text.text);
            }
            Capture(scene);
        }

        [UnityTest]
        public IEnumerator RemainingUsesStayAboveTheInactiveHand()
        {
            var roll = Object.FindFirstObjectByType<PaperRoll>();
            roll.ApplySharedPickup(player, HandSide.Left);
            input.SetActiveHand(HandSide.Right);
            yield return null;
            yield return null;
            var caption = bar.transform.Find("Left hand caption").GetComponent<Text>();
            Assert.That(caption.text, Does.EndWith(roll.RemainingUses.ToString()));
            Assert.That(Edge(caption.rectTransform, 0), Is.GreaterThan(Edge((RectTransform)bar.transform.Find("Left hand"), 1)));
            Capture("remaining-uses");
        }

        [UnityTest]
        public IEnumerator DressingRoomPromptsStayAboveBothHands()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/DressingRoom.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            world = Object.FindFirstObjectByType<Playground>();
            world.OfflinePlayer.GetComponent<PlayerInput>().CaptureMouse = false;
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
            bar = Object.FindFirstObjectByType<HandBar>();
            var hint = Object.FindFirstObjectByType<DressingRoomHints>();
            Assert.That(bar.Visible && hint.Label.enabled, Is.True);
            Assert.That(hint.Label.text, Is.Not.Empty);
            foreach (string hand in new[] { "Left hand", "Right hand" })
            {
                var caption = (RectTransform)bar.transform.Find(hand + " caption");
                Assert.That(Edge(caption, 0), Is.GreaterThan(Edge((RectTransform)bar.transform.Find(hand), 1)));
                Assert.That(Edge(hint.Label.rectTransform, 0), Is.GreaterThan(Edge(caption, 1)));
            }
            Capture("dressing-room");
        }

        [UnityTest]
        public IEnumerator PrisonPromptsStayAboveTheHands()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Prison.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            world = Object.FindFirstObjectByType<Playground>();
            world.OfflinePlayer.GetComponent<PlayerInput>().CaptureMouse = false;
            bar = Object.FindFirstObjectByType<HandBar>();
            yield return null;
            yield return null;
            Assert.That(bar.Visible, Is.True);
            Capture("prison");
            yield return null;
            float hands = Edge((RectTransform)bar.transform.Find("Right hand caption"), 1);
            var hud = Object.FindFirstObjectByType<PrisonHud>().transform;
            Assert.That(Edge((RectTransform)hud.Find("Controls"), 0), Is.GreaterThanOrEqualTo(hands));
        }

        [UnityTest]
        public IEnumerator RewardShinesUntilPickedUpAndShowsInTheJournal()
        {
            var manager = PalaceTaskManager.Current;
            manager.BeginRoundWithTasks(PalaceTaskManager.LocalPlayerId, player, new[] { "DI-06", "BA-01", "KI-02", "HA-07", "BE-02" }, 123);
            var flower = AimAtFlowers();
            yield return null;
            var prize = PalaceItem.Grant(player, 0);
            Assert.That(prize.Spec.model, Is.EqualTo("Scraper"));
            Assert.That(prize.RemainingUses, Is.EqualTo(1));
            input.ShowReward(prize);
            yield return new WaitForSeconds(.6f);
            var beam = prize.GetComponent<RewardBeam>();
            Assert.That(beam.Lit, Is.True);
            Assert.That(bar.GiftShown, Is.True);
            Assert.That(ItemIcons.Glyph("scrape"), Is.Not.Null);
            Assert.That(ItemIcons.Glyph("rays"), Is.Not.Null);
            var back = player.transform.position - player.transform.forward * 1.3f;
            Place(back, prize.transform.position + Vector3.up * .5f);
            yield return null;
            yield return null;
            Capture("reward-gift");
            yield return new WaitForSeconds(1.6f);
            Assert.That(bar.GiftShown, Is.False);
            Capture("reward-beam");
            prize.Take(player);
            yield return null;
            yield return null;
            Assert.That(beam.Lit, Is.False);
            prize.ReleaseAt(player.transform.position + player.transform.forward * .6f + Vector3.up * .3f, Quaternion.identity);
            yield return null;
            yield return null;
            Assert.That(beam.Lit, Is.False, "The beam marks a new reward only, not every dropped item.");
        }

        [UnityTest]
        public IEnumerator ScraperClearsOneSpotWetOrDryAndIsSpent()
        {
            var author = StoolOutput.AuthorOf(player);
            AimAtFlowers();
            var open = player.transform.position - Vector3.forward * 1.2f;
            Place(open, open - Vector3.forward);
            int Drop(float ahead, float age)
            {
                int index = world.AddMess(NatureCalls.Core.MessKind.Dropping, player.transform.position + player.transform.forward * ahead);
                world.Messes[index].SetPortion(new NatureCalls.Core.Portion(author, NatureCalls.Core.StoolKind.Soft, 5), Mess.Now - age);
                return index;
            }
            foreach (float age in new[] { 1f, NatureCalls.Core.Portion.DrySeconds + 1 })
            {
                var scraper = PalaceItem.Grant(player, 0);
                scraper.Take(player);
                int aimed = Drop(.8f, age), beside = Drop(1.4f, 1), beyond = Drop(2.4f, 1);
                player.LookAt(world.Messes[aimed].transform.position);
                yield return null;
                yield return null;
                Assert.That(bar.Actions, Does.Contain("F scrape"));
                if (age > 1) Capture("scraper");
                Assert.That(input.BeginCleaning(world.Messes[aimed]), Is.True);
                input.ContinueCleaning(true, 10);
                Assert.That(world.Messes[aimed], Is.Null);
                Assert.That(world.Messes[beside], Is.Null);
                Assert.That(world.Messes[beyond], Is.Not.Null);
                Assert.That(scraper.Stored, Is.True, "One spot, then it is spent.");
                world.RemoveMess(beyond);
            }
        }

        [UnityTest]
        public IEnumerator EveryPalaceItemHasAPicture()
        {
            if (!Graphics) Assert.Ignore("Item pictures need a graphics device.");
            yield return null;
            var items = Object.FindObjectsByType<Item>(FindObjectsSortMode.None).Where(i => i.GetComponentsInChildren<MeshFilter>().Length > 0)
                .GroupBy(i => i is PalaceTaskTool tool ? tool.ToolId : i is PalaceItem prop ? prop.Spec.model : i.GetType().Name + i.name)
                .Select(g => g.First()).ToArray();
            Assert.That(items.Length, Is.GreaterThan(30));
            const int cell = 96, columns = 10;
            var sheet = new Texture2D(cell * columns, cell * ((items.Length + columns - 1) / columns), TextureFormat.RGB24, false);
            sheet.SetPixels(Enumerable.Repeat(new Color(.22f, .13f, .2f), sheet.width * sheet.height).ToArray());
            var small = RenderTexture.GetTemporary(cell, cell, 0);
            var read = new Texture2D(cell, cell, TextureFormat.RGBA32, false);
            var blank = new System.Collections.Generic.List<string>();
            for (int i = 0; i < items.Length; i++)
            {
                var icon = ItemIcons.For(items[i]);
                if (icon == null) { blank.Add(items[i].name + " (none)"); continue; }
                UnityEngine.Graphics.Blit(icon, small);
                RenderTexture.active = small;
                read.ReadPixels(new Rect(0, 0, cell, cell), 0, 0);
                RenderTexture.active = null;
                var pixels = read.GetPixels();
                float covered = pixels.Count(p => p.a > .5f) / (float)pixels.Length;
                if (covered < .04f || covered > .98f) blank.Add($"{items[i].name} ({covered:P0})");
                int x = i % columns * cell, y = sheet.height - (i / columns + 1) * cell;
                for (int p = 0; p < pixels.Length; p++)
                    sheet.SetPixel(x + p % cell, y + p / cell, Color.Lerp(new Color(.22f, .13f, .2f), pixels[p], pixels[p].a));
            }
            RenderTexture.ReleaseTemporary(small);
            var folder = System.Environment.GetEnvironmentVariable("NATURECALLS_CAPTURE_PATH");
            if (!string.IsNullOrEmpty(folder))
            {
                System.IO.Directory.CreateDirectory(folder);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, "icons.png"), sheet.EncodeToPNG());
                System.IO.File.WriteAllLines(System.IO.Path.Combine(folder, "icons.txt"), items.Select((item, i) => $"{i / columns},{i % columns} {item.GetType().Name} {item.name}"));
            }
            Object.Destroy(sheet);
            Object.Destroy(read);
            Assert.That(blank, Is.Empty);
        }

        [UnityTest]
        public IEnumerator JournalSaysTheStepAndDrawsTheObject()
        {
            var view = Object.FindFirstObjectByType<PalaceTaskView>();
            var manager = PalaceTaskManager.Current;
            manager.BeginRoundWithTasks(PalaceTaskManager.LocalPlayerId, player, new[] { "BA-01", "KI-02", "KI-03", "HA-07", "BE-02" }, 123);
            yield return null;
            view.Refresh();
            view.SelectRow(0);
            yield return null;
            Assert.That(view.SelectedHint, Is.EqualTo("清洁剂 · 综合储藏间"));
            Assert.That(view.SaidStep, Is.EqualTo("去拿清洁剂"));
            Assert.That(view.WrittenHint, Does.StartWith("综合储藏间").And.Contain("第 1 步"));
            Capture("journal-find");
            var detergent = manager.Supply("BA-01", "detergent");
            detergent.ApplySharedPickup(player, HandSide.Right);
            yield return null;
            yield return null;
            Assert.That(view.WrittenHint, Does.StartWith("厕间"));
            Capture("journal-held");
            view.SelectRow(1);
            yield return null;
            Assert.That(view.SelectedHint, Does.StartWith("锅具 · "));
            Assert.That(view.SaidStep, Is.EqualTo("去拿锅具"));
            Capture("journal-find-distinct");

            view.SelectRow(4);
            yield return null;
            Assert.That(view.SaidStep, Is.EqualTo("打开衣柜").Or.Contain("万能钥匙"));
            Assert.That(view.WrittenHint, Does.Contain("第 1 步，共 8 步"));
            Capture("journal-wardrobe");
            Assert.That(view.Located, Is.True, "The next step is marked without asking.");

            // Napkins, cloths and bin bags share one model, so the picture needs its name.
            var napkin = Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None).First(t => t.ToolId == "napkin");
            Assert.That(ItemIcons.NameIfShared(napkin), Is.EqualTo(napkin.DisplayName));
            var bouquet = Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None).First(t => t.ToolId == "fresh_bouquet");
            Assert.That(ItemIcons.NameIfShared(bouquet), Is.Empty);
            napkin.ApplySharedPickup(player, HandSide.Left);
            yield return null;
            yield return null;
            Capture("shared-model");
        }
    }
}
#endif
