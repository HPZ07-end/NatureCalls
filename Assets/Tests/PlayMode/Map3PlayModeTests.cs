#if UNITY_EDITOR
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Player;
using NatureCalls.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NatureCalls.Tests
{
    public sealed class Map3PlayModeTests
    {
        private const string ScenePath = "Assets/Scenes/Map3.unity";
        private Playground world;
        private Movement player;

        [UnitySetUp]
        public IEnumerator OpenMap3()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            world = Object.FindFirstObjectByType<Playground>();
            Assert.That(world, Is.Not.Null);
            world.Practice();
            yield return null;
            player = world.OfflinePlayer;
            Assert.That(player, Is.Not.Null);
            Assert.That(world.Camera.Output.enabled, Is.True, "The player's camera renders (it was saved disabled, so Player builds were black).");
            player.GetComponent<NatureCalls.Input.PlayerInput>().enabled = false;
            player.GetComponent<CharacterController>().enabled = false;
        }

        // Map3 is opened as the single scene; leave an empty scene behind so later fixtures that load their own map
        // (additively) do not find this Playground.
        [UnityTearDown]
        public IEnumerator CloseMap3()
        {
            if (world != null) world.StopPractice();
            Match.End();
            var map3 = SceneManager.GetSceneByPath(ScenePath);
            var empty = SceneManager.CreateScene("Map3 test teardown " + System.Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(empty);
            if (map3.IsValid() && map3.isLoaded) yield return SceneManager.UnloadSceneAsync(map3);
            var manager = Unity.Netcode.NetworkManager.Singleton;
            if (manager != null) { if (manager.IsListening) manager.Shutdown(); Object.Destroy(manager.gameObject); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator Map3HasFourGroundedSpawnsAndConfiguredFacilities()
        {
            Assert.That(world.Spawns, Has.Length.EqualTo(4));
            foreach (var spawn in world.Spawns)
            {
                Assert.That(Physics.Raycast(spawn.position + Vector3.up, Vector3.down, out var hit, 3f), Is.True, spawn.name);
                Assert.That(spawn.position.y - hit.point.y, Is.EqualTo(.1f).Within(.06f), spawn.name);
                // Players are instantiated with the spawn rotation: it must be upright (the Blender marker pointed down).
                Assert.That(Vector3.Dot(spawn.up, Vector3.up), Is.GreaterThan(.99f), spawn.name + " is upright");
            }
            Assert.That(Vector3.Dot(world.OfflinePlayer.transform.up, Vector3.up), Is.GreaterThan(.99f), "The player stands upright on Map3.");
            Assert.That(world.Camera.Output.enabled, Is.True, "The saved player camera is enabled (Player builds render nothing otherwise).");
            // Every rerun of the integration used to add another set of floor supports.
            var supports = SceneManager.GetSceneByPath(ScenePath).GetRootGameObjects().Where(o => o.name.StartsWith("Map3 Walkable Floor ")).Select(o => o.name).ToArray();
            Assert.That(supports, Is.Unique, "One floor support per section.");
            Assert.That(Object.FindObjectsByType<StallDoor>(FindObjectsSortMode.None), Has.Length.EqualTo(56));
            Assert.That(Object.FindObjectsByType<Toilet>(FindObjectsSortMode.None).Length, Is.GreaterThanOrEqualTo(40));
            Assert.That(Object.FindObjectsByType<Portal>(FindObjectsSortMode.None), Has.Length.EqualTo(2));
            Assert.That(Object.FindObjectsByType<PaperRoll>(FindObjectsSortMode.None).Length, Is.GreaterThan(20));
            foreach (var roll in Object.FindObjectsByType<PaperRoll>(FindObjectsSortMode.None))
                foreach (var collider in roll.GetComponentsInChildren<Collider>())
                    Assert.That(collider.bounds.size.y, Is.LessThan(.3f), $"{roll.transform.parent.name}: the roll's collider fits the roll (was a 1 m cube).");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Map3HasWalkableItemCountsCeilingsMirrorsAndLights()
        {
            var root = GameObject.Find("Map3_Backrooms");
            Assert.That(root, Is.Not.Null);
            var transforms = root.GetComponentsInChildren<Transform>(true);
            Assert.That(transforms.Count(t => t.name == "PaperRollHolder"), Is.EqualTo(42));
            Assert.That(Object.FindObjectsByType<Toolbox>(FindObjectsSortMode.None), Has.Length.EqualTo(4));
            Assert.That(Object.FindObjectsByType<Mop>(FindObjectsSortMode.None), Has.Length.EqualTo(4));
            var ceilings = transforms.Where(t => t.name.StartsWith("Ceiling_")).SelectMany(t => t.GetComponentsInChildren<Renderer>(true)).ToArray();
            Assert.That(ceilings, Is.Not.Empty);
            // Ceilings are single upward-facing quads: they are only visible from inside with culling off.
            foreach (var ceiling in ceilings)
                Assert.That(ceiling.sharedMaterial.GetFloat("_Cull"), Is.EqualTo((float)UnityEngine.Rendering.CullMode.Off), ceiling.name + " is two-sided");
            Assert.That(Object.FindObjectsByType<PlanarMirror>(FindObjectsSortMode.None).Length, Is.GreaterThan(0));
            Assert.That(Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length, Is.GreaterThanOrEqualTo(6));
            foreach (var stall in transforms.Where(t => t.name.StartsWith("Stall_") && (t.name.Contains("PipeChase") || t.name.Contains("Janitor") || t.name.Contains("Empty"))))
                Assert.That(stall.GetComponentInChildren<Toilet>(true), Is.Null, stall.name);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Map3PlayersStayOnTheFloorAtEverySpawn()
        {
            var controller = player.GetComponent<CharacterController>();
            var input = player.GetComponent<NatureCalls.Input.PlayerInput>();
            input.enabled = false;
            foreach (var spawn in world.Spawns)
            {
                controller.enabled = false;
                player.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
                controller.enabled = true;
                var startY = player.transform.position.y;
                for (var frame = 0; frame < 12; frame++)
                {
                    player.Move(Vector2.zero, Time.fixedDeltaTime);
                    yield return null;
                }
                Assert.That(player.transform.position.y, Is.GreaterThanOrEqualTo(startY - .05f), spawn.name);
                Assert.That(controller.isGrounded, Is.True, spawn.name);
                player.transform.rotation = spawn.rotation;
                CaptureMap3(spawn == world.Spawns[0] ? "spawn_level.png" : $"spawn_{spawn.name}.png");
            }
            controller.enabled = false;
        }

        [UnityTest]
        public IEnumerator Map3HudAndNearestMirrorAreLive()
        {
            var crosshair = Object.FindFirstObjectByType<Crosshair>();
            var gauge = Object.FindFirstObjectByType<IntestineGauge>();
            var versusHud = Object.FindFirstObjectByType<VersusHud>();
            Assert.That(crosshair, Is.Not.Null);
            Assert.That(gauge, Is.Not.Null);
            Assert.That(versusHud, Is.Not.Null);
            MatchContext.Phase = MatchPhase.Playing;
            var hudInput = player.GetComponent<NatureCalls.Input.PlayerInput>();
            hudInput.enabled = true;
            hudInput.CaptureMouse = false;
            player.GetComponent<CharacterController>().enabled = true;
            yield return null;
            yield return null;
            Assert.That(crosshair.Visible, Is.True, "Map3 first-person crosshair is visible in play mode.");
            Assert.That(versusHud.GetComponent<Canvas>().enabled, Is.True, "Map3 organ HUD canvas is enabled in a round.");
            var mirrors = Object.FindObjectsByType<PlanarMirror>(FindObjectsSortMode.None);
            Assert.That(mirrors.Length, Is.GreaterThan(0));
            Assert.That(mirrors.Count(m => m.enabled), Is.EqualTo(1), "Only the nearest Map3 mirror renders.");
            Assert.That(mirrors.Single(m => m.enabled).ReflectionCamera, Is.Not.Null);
            Assert.That(mirrors.Single(m => m.enabled).Surface, Is.Not.Null);
            var mirror = mirrors.Single(m => m.enabled);
            var normal = -mirror.Surface.transform.forward;
            Assert.That(Mathf.Abs(normal.y), Is.LessThan(.01f), "The reflection surface stands on the wall, not along the Blender pivot.");
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.SetPositionAndRotation(mirror.Surface.bounds.center + normal * 1.25f + Vector3.up * .15f,
                Quaternion.LookRotation(-normal, Vector3.up));
            controller.enabled = true;
            yield return new WaitForSeconds(.3f);
            Assert.That(mirror.UpdateView(), Is.True, "The player in front of the glass gets a valid reflection view.");
            CaptureMap3("mirror.png");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Map3ToiletAnchorsAreInsideStallsAndFaceDoors()
        {
            foreach (var toilet in Object.FindObjectsByType<Toilet>(FindObjectsSortMode.None))
            {
                var stall = toilet.GetComponentInParent<StallDoor>();
                Assert.That(stall, Is.Not.Null, toilet.name);
                var bounds = stall.GetComponentsInChildren<Renderer>(true).Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                Assert.That(bounds.Contains(toilet.Anchor.position), Is.True, $"Anchor inside {stall.name}");
                Assert.That(toilet.Anchor.position.y, Is.InRange(bounds.min.y + .04f, bounds.max.y - .04f), toilet.name);
                var toDoor = Vector3.ProjectOnPlane(stall.DoorLeaf.position - toilet.Anchor.position, Vector3.up).normalized;
                UnityEngine.Debug.Log($"MAP3_TOILET_ORIENTATION|toilet={toilet.name}|forward={toilet.transform.forward}|anchorForward={toilet.Anchor.forward}|toDoor={toDoor}|dot={Vector3.Dot(toilet.Anchor.forward, toDoor):F3}");
                Assert.That(Vector3.Dot(toilet.Anchor.forward, toDoor), Is.GreaterThan(.1f), $"Toilet faces door: {toilet.name}");
                Assert.That(bounds.Contains(toilet.Target.position), Is.True, $"Flush target inside {stall.name}");
                // The Anchor is the front of the toilet (door side): the bowl estimate lies behind it and the flush
                // button (top of the tank) further back still. They used to be the other way round.
                var outward = toilet.Anchor.forward;
                Assert.That(Vector3.Dot(toilet.Anchor.position - toilet.TargetCenter, outward), Is.GreaterThan(.1f), $"Bowl behind the front: {toilet.name}");
                var button = toilet.GetComponentInChildren<ToiletFlushButton>(true);
                Assert.That(button, Is.Not.Null, toilet.name);
                button.SnapToModel();
                Assert.That(Vector3.Dot(button.transform.position - toilet.TargetCenter, outward), Is.LessThan(-.1f), $"Flush button on the tank behind the bowl: {toilet.name}");
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator Map3ToiletCanBeUsedAndCapturesSeatedView()
        {
            var toilet = Object.FindObjectsByType<Toilet>(FindObjectsSortMode.None).First();
            var input = player.GetComponent<NatureCalls.Input.PlayerInput>();
            input.enabled = true;
            var controller = player.GetComponent<CharacterController>();
            var stall = toilet.GetComponentInParent<StallDoor>();
            Assert.That(stall, Is.Not.Null);
            if (stall.State != StallDoorState.Open)
            {
                controller.enabled = false;
                var outward = -toilet.Anchor.forward;
                player.transform.position = new Vector3(stall.DoorColliderPivot.position.x, 0f, stall.DoorColliderPivot.position.z) + outward * .6f;
                controller.enabled = true;
                Assert.That(stall.Interact(player), Is.True, "Open Map3 stall before using its toilet.");
            }
            controller.enabled = false;
            var front = toilet.TargetCenter + toilet.SittingRotation * Vector3.forward * .7f;
            front.y = toilet.Anchor.position.y;
            player.transform.position = front;
            player.LookAt(toilet.TargetCenter);
            input.CaptureMouse = false;
            controller.enabled = true;
            Physics.SyncTransforms();
            Assert.That(input.TryToilet(), Is.True, "C seats the player on the Map3 toilet.");
            yield return new WaitForSeconds(.85f);
            Assert.That(toilet.Occupant, Is.SameAs(player));
            Assert.That(toilet.SeatReady, Is.True);
            Assert.That(player.GetComponent<FurniturePose>().Toilet, Is.SameAs(toilet));
            CaptureMap3("toilet_seated.png");
            yield return null;
            controller.enabled = false;
        }

        [UnityTest]
        public IEnumerator Map3PlayersCanWalkIntoEveryUsableStall()
        {
            var controller = player.GetComponent<CharacterController>();
            var failures = new System.Collections.Generic.List<string>();
            foreach (var toilet in Object.FindObjectsByType<Toilet>(FindObjectsSortMode.None).OrderBy(t => t.name))
            {
                var stall = toilet.GetComponentInParent<StallDoor>();
                if (stall == null || stall.State == StallDoorState.Locked) continue;
                var outward = toilet.Anchor.forward;
                var doorPlane = Vector3.Dot(stall.DoorLeaf.position, outward);
                var start = toilet.Anchor.position + outward * (doorPlane - Vector3.Dot(toilet.Anchor.position, outward) + 1f);
                start.y = world.Spawns[0].position.y;
                controller.enabled = false;
                player.transform.SetPositionAndRotation(start, Quaternion.LookRotation(-outward, Vector3.up));
                controller.enabled = true; Physics.SyncTransforms();
                stall.ApplySharedState(StallDoorState.Open);
                yield return null;
                float lowest = float.MaxValue;
                for (float t = 0; t < 1.6f && doorPlane - Vector3.Dot(player.transform.position, outward) < .6f; t += Time.fixedDeltaTime)
                {
                    player.Move(Vector2.up, Time.fixedDeltaTime);
                    lowest = Mathf.Min(lowest, player.transform.position.y);
                    yield return new WaitForFixedUpdate();
                }
                var inside = doorPlane - Vector3.Dot(player.transform.position, outward);
                if (inside < .3f)
                {
                    var probe = player.transform.position - outward * .45f + Vector3.up * 1f;
                    var blockers = Physics.OverlapBox(probe, new Vector3(.3f, .8f, .15f), Quaternion.LookRotation(outward), ~0, QueryTriggerInteraction.Ignore)
                        .Where(c => c.transform.root != player.transform.root).Select(c => $"{c.name}:{c.GetType().Name}:{c.bounds.center}/{c.bounds.size}");
                    UnityEngine.Debug.Log($"MAP3_WALK_BLOCK|{toilet.name}|stall={stall.name}|{string.Join(",", blockers)}");
                    var near = Physics.OverlapSphere(player.transform.position + Vector3.up, 1.1f, ~0, QueryTriggerInteraction.Ignore)
                        .Where(c => c.transform.root != player.transform.root && !c.name.StartsWith("Map3 Walkable") && !c.name.StartsWith("Corridor") && !c.name.StartsWith("Shell"))
                        .Select(c => $"{c.name}<{c.transform.parent?.name}>:{c.GetType().Name}:{c.enabled}:{c.bounds.center}/{c.bounds.size}");
                    UnityEngine.Debug.Log($"MAP3_WALK_NEAR|{toilet.name}|player={player.transform.position}|{string.Join(",", near)}");
                    var gap = new Vector3(toilet.Anchor.position.x, 0, toilet.Anchor.position.z) + outward * (doorPlane - Vector3.Dot(toilet.Anchor.position, outward));
                    var side = Vector3.Cross(Vector3.up, outward);
                    string Cast(Vector3 from, Vector3 dir) => Physics.Raycast(from, dir, out var h, 3f, ~0, QueryTriggerInteraction.Ignore) ? $"{h.collider.name}@{h.distance:F2}" : "none";
                    UnityEngine.Debug.Log($"MAP3_DOORWAY|{toilet.name}|up={Cast(gap + Vector3.up * 1f, Vector3.up)}|left={Cast(gap + Vector3.up * 1f, side)}|right={Cast(gap + Vector3.up * 1f, -side)}|capsule={controller.height}/{controller.radius}/{controller.skinWidth}");
                }
                UnityEngine.Debug.Log($"MAP3_WALK_IN|{toilet.name}|start={start}|end={player.transform.position}|lowest={lowest:F2}|inside={inside:F2}|door={stall.State}");
                if (lowest < start.y - .1f || inside < .3f) failures.Add($"{toilet.name}: lowest {lowest:F2}, inside {inside:F2}");
                stall.ApplySharedState(StallDoorState.Closed);
            }
            Assert.That(failures, Is.Empty, string.Join("; ", failures));
        }

        private static void CaptureMap3(string name)
        {
            var directory = Path.Combine(Application.dataPath, "..", "Artifacts", "Map3Check");
            Directory.CreateDirectory(directory);
            var camera = Object.FindFirstObjectByType<Playground>()?.Camera?.Output ?? UnityEngine.Camera.main;
            if (camera == null) return;
            var texture = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            var previousTarget = camera.targetTexture;
            camera.targetTexture = texture;
            camera.Render();
            RenderTexture.active = texture;
            var image = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Path.Combine(directory, name), image.EncodeToPNG());
            Object.Destroy(image);
            camera.targetTexture = previousTarget;
            RenderTexture.active = previous;
            texture.Release();
            Object.Destroy(texture);
        }

        [UnityTest]
        public IEnumerator PortalTeleportsPlayerAndCarriedPaperExactly()
        {
            var portal = Object.FindObjectsByType<Portal>(FindObjectsSortMode.None).First(p => p.CrossingDirectionX > 0);
            var roll = Object.FindObjectsByType<PaperRoll>(FindObjectsSortMode.None).First();
            var direction = portal.transform.TransformDirection(portal.CrossingAxis.normalized);
            if (direction == Vector3.zero) direction = portal.transform.right;
            player.transform.position = portal.transform.position - direction * .005f;
            player.GetComponent<CharacterController>().enabled = true;
            Physics.SyncTransforms();
            new GaitDriver().Move(player, direction);
            Assert.That(Vector3.Dot(player.transform.position - portal.transform.position, direction), Is.Positive);
            roll.ApplySharedPickup(player);
            var before = player.transform.position;
            var paperBefore = roll.transform.position;
            var collider = player.gameObject.GetComponent<CharacterController>();
            portal.SendMessage("OnTriggerEnter", collider, SendMessageOptions.RequireReceiver);
            Assert.That((player.transform.position - (before + portal.Offset)).sqrMagnitude, Is.LessThan(.0001f));
            Assert.That((roll.transform.position - (paperBefore + portal.Offset)).sqrMagnitude, Is.LessThan(.0001f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator PortalOwnerUsesNetworkTransformTeleportBoundary()
        {
            Assert.That(player.GetComponent<NetworkTransform>(), Is.Not.Null);
            var portal = Object.FindFirstObjectByType<Portal>();
            var direction = portal.transform.TransformDirection(portal.CrossingAxis.normalized);
            if (direction == Vector3.zero) direction = portal.transform.right;
            player.transform.position = portal.transform.position - direction * .005f;
            player.GetComponent<CharacterController>().enabled = true;
            Physics.SyncTransforms();
            new GaitDriver().Move(player, direction);
            Assert.That(Vector3.Dot(player.transform.position - portal.transform.position, direction), Is.Positive);
            var before = player.transform.position;
            portal.SendMessage("OnTriggerEnter", player.GetComponent<CharacterController>(), SendMessageOptions.RequireReceiver);
            Assert.That((player.transform.position - (before + portal.Offset)).sqrMagnitude, Is.LessThan(.0001f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator EngagedAndOutOfOrderDoorsRemainLocked()
        {
            foreach (var door in Object.FindObjectsByType<StallDoor>(FindObjectsSortMode.None).Where(d => d.name.Contains("Engaged") || d.name.Contains("OutOfOrder")))
                Assert.That(door.State, Is.EqualTo(StallDoorState.Locked), door.name);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ContainingOneFrameIsMeasuredForMap3()
        {
            var watch = Stopwatch.StartNew();
            StallDoor found = null;
            for (var i = 0; i < 100; i++) found = StallDoor.Containing(player);
            watch.Stop();
            UnityEngine.Debug.Log($"MAP3_STALL_CONTAINING_100_CALLS_MS={watch.Elapsed.TotalMilliseconds:F3}|LAST={(found != null ? found.name : "none")}");
            yield return null;
        }

    }
}
#endif
