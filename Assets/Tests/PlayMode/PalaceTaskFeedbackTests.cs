#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
    /// <summary>A task step that changes nothing on screen, or a target that cannot be found with the crosshair, reads as a bug.</summary>
    public sealed class PalaceTaskFeedbackTests
    {
        private const int Width = 320, Height = 240;
        private Movement player;
        private PlayerInput input;
        private PalaceTaskManager manager;
        private UnityEngine.Camera eye;
        private RenderTexture view;

        [UnitySetUp]
        public IEnumerator Load()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Palace.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            input = player.GetComponent<PlayerInput>();
            input.CaptureMouse = false;
            manager = PalaceTaskManager.Current;
            view = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            eye = new GameObject("Feedback eye").AddComponent<UnityEngine.Camera>();
            eye.CopyFrom(Object.FindFirstObjectByType<Playground>().Camera.Output);
            eye.enabled = false;
            eye.fieldOfView = 60;
            eye.nearClipPlane = .05f;
            eye.targetTexture = view;
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            if (eye) Object.Destroy(eye.gameObject);
            if (view) Object.Destroy(view);
            Match.End();
            yield return null;
        }

        // These are answered by the tick at the crosshair, or by the thing leaving the player's hand.
        private static bool LeavesTheWorldAsItIs(string rule) => rule is "check_locked" or "confirm_off" or "confirm_flames" or "test_lights" or
            "clear_items" or "move_pot" or "return_pot" or "return_cloth";

        private static void Unlock(PalaceTaskManager manager)
        {
            // Playground calls Tick through PalaceRules even on a disabled component.
            // Keep timed wear and bell spray out of the fixed-camera comparisons.
            if (PalaceRound.Current) PalaceRound.Current.SetAuthority(false);
            foreach (var point in Object.FindObjectsByType<RepairPoint>(FindObjectsSortMode.None)) if (point.SharedEntryCount == 3) point.ApplyShared(0, default);
            foreach (var door in Object.FindObjectsByType<HingedContainer>(FindObjectsSortMode.None)) door.Locked = false;
        }

        private InteractionContext Context => new(player, 0, false, null, false, player.ActiveHand);

        private void Stand(Vector3 feet, Vector3 aim)
        {
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = feet;
            player.LookAt(aim);
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        private static float Floor(PalaceTaskObject fixture)
        {
            if (fixture.ObjectId == "ha07_vase") return fixture.Source.position.y < 1.8f ? 0 : 1.8f;
            return fixture.GetComponentInParent<PalaceTaskStation>().FloorY;
        }

        private static string[] Five(PalaceTaskManager manager, string id) =>
            new[] { id }.Concat(manager.Catalog.Definitions.Select(d => d.TaskId).Where(t => t != id).Take(4)).ToArray();

        private Color32[] Look(Vector3 from, Vector3 at)
        {
            var hidden = new List<Renderer>();
            foreach (var part in player.GetComponentsInChildren<Renderer>()) if (part.enabled) { part.enabled = false; hidden.Add(part); }
            eye.transform.position = from;
            eye.transform.LookAt(at);
            eye.Render();
            foreach (var part in hidden) part.enabled = true;
            var previous = RenderTexture.active;
            RenderTexture.active = view;
            var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = previous;
            var pixels = image.GetPixels32();
            Object.Destroy(image);
            return pixels;
        }

        private static int Changed(Color32[] a, Color32[] b)
        {
            int count = 0;
            for (int i = 0; i < a.Length; i++)
                if (Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b) > 36) count++;
            return count;
        }

        // A standing place with a free line of sight, as a player would choose one.
        private (Vector3 feet, Vector3 eye) Spot(PalaceTaskObject fixture, bool search = false)
        {
            var at = fixture.AimPoint;
            float floor = Floor(fixture);
            // In front of the furniture, where the round's player would stand.
            var front = fixture.ObjectId switch
            {
                "ba01_toilet" => new Vector2(-1.05f, .1f), "ba03_holder" => new Vector2(0, -.95f), "ba05_faucet" => new Vector2(.95f, 0),
                "ba07_mirror" => new Vector2(1.6f, 0), "be03_mirror" => new Vector2(-1.2f, 0), "ba09_tub" => new Vector2(.75f, -.9f),
                "be01_bed" => new Vector2(-1.4f, 1.75f), "be02_wardrobe" => new Vector2(1.25f, -.65f), "be04_curtain" => new Vector2(.9f, -1.5f),
                "be05_fireplace" => new Vector2(0, -1.2f), "ki02_stove" => new Vector2(.4f, -1.2f), "ki05_stove" => new Vector2(-.42f, -1.2f),
                "di01_table" => new Vector2(0, 1f), "di02_table" => new Vector2(0, -1f), "di04_table" => new Vector2(-.72f, 1.8f),
                "di07_table" => new Vector2(.85f, -.3f), "ha01_painting" => new Vector2(0, -1.2f), "ha05_window" => new Vector2(-1.2f, 0),
                "ha03_chandelier" => new Vector2(.9f, 1.1f), "ha03_switch" => new Vector2(1f, 0), "ki01_sink" => new Vector2(-.55f, .3f),
                "ki01_dishes" => at.x > 16.5f ? new Vector2(-1.1f, -.4f) : new Vector2(1f, .5f),
                "ki03_cabinet" or "di04_cabinet" or "di07_cabinet" => new Vector2(0, -1.1f), "ki07_tea" => new Vector2(.95f, .5f),
                _ => Vector2.zero
            };
            if (front != Vector2.zero && !search)
            {
                var side = (fixture.ObjectId == "ha03_switch" ? fixture.Source.rotation : fixture.transform.rotation) * new Vector3(front.x, 0, front.y);
                var stand = new Vector3(at.x, floor, at.z) + side;
                return (stand, stand + Vector3.up * Movement.StandingEyeHeight);
            }
            (Vector3, Vector3) best = default;
            float score = float.NegativeInfinity;
            for (int n = 0; n < 16; n++)
                foreach (float distance in new[] { .65f, .9f, 1.3f, 1.6f })
                {
                    var feet = new Vector3(at.x, floor, at.z) + Quaternion.Euler(0, n * 22.5f, 0) * Vector3.forward * distance;
                    var from = feet + Vector3.up * Movement.StandingEyeHeight;
                    float value = -Mathf.Abs(distance - 1);
                    if (Physics.CheckCapsule(feet + Vector3.up * .4f, feet + Vector3.up * 1.5f, .2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) value -= 2;
                    if (Physics.CheckSphere(from, .15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) value -= 6;
                    if (Physics.Linecast(from, at, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) value -= Vector3.Distance(hit.point, at) * 5;
                    if (value > score) { score = value; best = (feet, from); }
                }
            return best;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator EveryStepChangesWhatThePlayerSees()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("Needs a graphics device.");
            // The full catalog takes several minutes. Involuntary release can move
            // the actor out of reach and animate unrelated patches in the comparison.
            player.GetComponent<PlayerNeeds>().StopRound();
            var folder = System.Environment.GetEnvironmentVariable("NATURECALLS_CAPTURE_PATH");
            var silent = new List<string>();
            foreach (var task in manager.Catalog.Definitions.OrderBy(d => d.TaskId).ToArray())
            {
                manager.BeginRoundWithTasks(PalaceTaskManager.LocalPlayerId, player, Five(manager, task.TaskId), 123);
                Unlock(manager);
                yield return null;
                var frames = new List<Color32[]>();
                foreach (var step in task.Steps)
                {
                    if (step.Kind == TaskStepKind.Wait)
                    {
                        foreach (var any in Object.FindObjectsByType<PalaceTaskObject>(FindObjectsSortMode.None)) if (any.OwnedBy(task.TaskId)) any.AdvanceAuto(step.WaitSeconds);
                        continue;
                    }
                    if (manager.GetObject(step.ObjectId) is not PalaceTaskObject fixture) continue;
                    var held = Item.FindInSlot(player, player.ActiveHand);
                    if (held) held.ApplySharedRest(new Vector3(0, -40, 0), Quaternion.identity);
                    var tool = string.IsNullOrEmpty(step.ToolId) ? null : manager.Supply(task.TaskId, step.ToolId);
                    if (tool) tool.ApplySharedPickup(player, player.ActiveHand);
                    var (feet, from) = Spot(fixture);
                    Stand(feet, fixture.AimPoint);
                    var at = fixture.AimPoint;
                    // The player looks around: straight at the target, at its far end or foot, and from a second place.
                    var views = new List<(Vector3 from, Vector3 at)> { (from, at), (Spot(fixture, true).eye, at),
                        (from, fixture.ObjectId switch {
                            "be01_bed" => at + fixture.transform.rotation * new Vector3(-1.7f, .1f, 0),
                            "di04_table" => at + new Vector3(-1.2f, 0, .1f),
                            _ => at + Vector3.down * .9f }) };
                    Color32[][] LookAll() => views.Select(v => Look(v.from, v.at)).ToArray();
                    yield return null;
                    yield return null;
                    var idles = LookAll();
                    yield return null;
                    var befores = LookAll();
                    for (int wait = 0; wait < 12 && Enumerable.Range(0, views.Count).Any(i => Changed(idles[i], befores[i]) > 20); wait++)
                    {
                        yield return new WaitForSeconds(.05f);
                        idles = befores;
                        befores = LookAll();
                    }
                    bool done = fixture.TryRule(step.RuleId, Context);
                    if (!done) Debug.Log($"REFUSED {fixture.ObjectId}.{step.RuleId} can={fixture.CanInteract(Context)} held={Item.FindInSlot(player, player.ActiveHand)} fields={string.Join(",", fixture.Fields.Select(f => f.Name + "=" + fixture.Value(f.Name)))} supply={(fixture.Source && fixture.Source.TryGetComponent<Sink>(out var basin) ? $"{basin.SupplySwitch.IsOn} {basin.IsBroken} {basin.SupplySwitch.CanInteract(Context)} {basin.SupplySwitch.Shape.bounds}" : "")}");
                    yield return new WaitForSeconds(step.RuleId.Contains("cabinet") || step.RuleId.Contains("closet") ? .8f : .32f);
                    var afters = LookAll();
                    int seen = Enumerable.Range(0, views.Count).OrderByDescending(i => Changed(befores[i], afters[i]) - 2 * Changed(idles[i], befores[i])).First();
                    var before = befores[seen];
                    var after = afters[seen];
                    int noise = Changed(idles[seen], before), change = Changed(before, after);
                    if (frames.Count == 0 || frames.Count > 0 && Changed(frames[^1], before) > 0) frames.Add(before);
                    frames.Add(after);
                    Debug.Log($"FEEDBACK {task.TaskId} {step.ObjectId}.{step.RuleId} done={done} change={change} noise={noise} feet={feet}");
                    Assert.That(!done || Time.unscaledTime - PalaceTaskObject.StepDoneAt < 5, step.RuleId);
                    if (!done || !LeavesTheWorldAsItIs(step.RuleId) && change < 60 + noise * 3 / 2) silent.Add($"{task.TaskId} {step.ObjectId}.{step.RuleId} done={done} change={change} noise={noise}");
                }
                if (!string.IsNullOrEmpty(folder) && frames.Count > 0)
                {
                    int columns = Mathf.Min(6, frames.Count), rows = (frames.Count + columns - 1) / columns;
                    var sheet = new Texture2D(columns * Width, rows * Height, TextureFormat.RGB24, false);
                    for (int i = 0; i < frames.Count; i++) sheet.SetPixels32(i % columns * Width, (rows - 1 - i / columns) * Height, Width, Height, frames[i]);
                    System.IO.Directory.CreateDirectory(folder + "/steps");
                    System.IO.File.WriteAllBytes(folder + "/steps/" + task.TaskId + ".png", sheet.EncodeToPNG());
                    Object.Destroy(sheet);
                }
            }
            Assert.That(silent, Is.Empty, string.Join("\n", silent));
        }

        /// <summary>Points on the visible target from places where the player can stand. Counts what the crosshair selects.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator EveryTargetAnswersWhereItLooksLikeIt()
        {
            var weak = new List<string>();
            foreach (var task in manager.Catalog.Definitions.OrderBy(d => d.TaskId).ToArray())
            {
                manager.BeginRoundWithTasks(PalaceTaskManager.LocalPlayerId, player, Five(manager, task.TaskId), 123);
                Unlock(manager);
                yield return null;
                foreach (var step in task.Steps)
                {
                    if (step.Kind == TaskStepKind.Wait)
                    {
                        foreach (var any in Object.FindObjectsByType<PalaceTaskObject>(FindObjectsSortMode.None)) if (any.OwnedBy(task.TaskId)) any.AdvanceAuto(step.WaitSeconds);
                        continue;
                    }
                    if (manager.GetObject(step.ObjectId) is not PalaceTaskObject fixture) continue;
                    var held = Item.FindInSlot(player, player.ActiveHand);
                    if (held) held.ApplySharedRest(new Vector3(0, -40, 0), Quaternion.identity);
                    var tool = string.IsNullOrEmpty(step.ToolId) ? null : manager.Supply(task.TaskId, step.ToolId);
                    if (tool) tool.ApplySharedPickup(player, player.ActiveHand);
                    yield return null; // some areas answer to a held tool only
                    var parts = new List<Renderer>();
                    NatureCalls.UI.TargetOutline.Collect(fixture, parts);
                    var (feet, from) = Spot(fixture);
                    int hit = 0, seen = 0;
                    var others = new Dictionary<string, int>();
                    if (parts.Count > 0)
                    {
                        var bounds = parts[0].bounds;
                        foreach (var part in parts) bounds.Encapsulate(part.bounds);
                        var centre = bounds.ClosestPoint(from);
                        for (int x = -3; x <= 3; x++)
                            for (int y = -3; y <= 3; y++)
                            {
                                Stand(feet, fixture.AimPoint);
                                var ray = player.ViewRay;
                                var turn = Quaternion.LookRotation(ray.direction) * Quaternion.Euler(y * 6, x * 6, 0) * Vector3.forward;
                                if (!Hits(parts, new Ray(ray.origin, turn), 2.1f)) continue;
                                player.LookAt(ray.origin + turn);
                                input.RefreshFocus();
                                seen++;
                                if (ReferenceEquals(input.Focus, fixture) || fixture.Source && input.Focus is HingedContainer box && box.transform == fixture.Source) hit++;
                                else
                                {
                                    var name = input.Focus is Component c ? c.name : "nothing";
                                    others[name] = others.GetValueOrDefault(name) + 1;
                                }
                            }
                    }
                    if (seen == 0) Debug.Log($"UNSEEN {fixture.ObjectId} parts={string.Join(";", parts.Select(p => p.name + p.bounds))} visuals={string.Join(";", fixture.Visuals.Select(v => v.Field + (v.Target ? v.Target.activeInHierarchy : false)))}");
                    var line = $"{task.TaskId} {step.ObjectId}.{step.RuleId} hit={hit}/{seen} feet={feet} other={string.Join(",", others.Select(p => p.Key + ":" + p.Value))}";
                    Debug.Log("AIM " + line);
                    if (seen == 0 || hit < seen * .5f) weak.Add(line);
                    Stand(feet, fixture.AimPoint);
                    fixture.TryRule(step.RuleId, Context);
                    yield return null;
                }
            }
            Assert.That(weak, Is.Empty, string.Join("\n", weak));
        }

        /// <summary>The lamp's switch is an ordinary switch: it can be pressed at the wrong moment, and round wear must not lock it.</summary>
        [UnityTest]
        public IEnumerator ChandelierCanBeFinishedAfterStraySwitchPresses()
        {
            var lamp = (PalaceTaskObject)manager.GetObject("ha03_chandelier");
            var power = (PalaceTaskObject)manager.GetObject("ha03_switch");
            Assert.That(PalaceRound.Current.Phase, Is.EqualTo(PalaceRoundPhase.Playing));
            PalaceRound.Current.Advance(PalaceRound.Duration - 5);
            Assert.That(Object.FindObjectsByType<RepairPoint>(FindObjectsSortMode.None).Count(p => p.State != RepairState.Normal), Is.GreaterThan(0));
            PalaceRound.Current.enabled = false;
            manager.BeginRoundWithTasks(PalaceTaskManager.LocalPlayerId, player, Five(manager, "HA-03"), 123);
            Unlock(manager);
            yield return null;
            var task = manager.GetDefinition("HA-03");
            var real = power.Source.GetComponent<FixtureSwitch>();
            string Next()
            {
                int i = 0;
                while (i < task.Steps.Length && PalaceTaskHint.Done(manager, task.Steps, i)) i++;
                return i < task.Steps.Length ? task.Steps[i].RuleId : "done";
            }
            void Do(PalaceTaskObject fixture, string rule)
            {
                Assert.That(Next(), Is.EqualTo(rule));
                if (rule == "install_bulb") manager.Supply("HA-03", "new_bulb").ApplySharedPickup(player, player.ActiveHand);
                Stand(Spot(fixture).feet, fixture.AimPoint);
                Assert.That(fixture.TryRule(rule, Context), Is.True, rule);
            }
            // The random fault of this very lamp must not lock the switch the task depends on.
            var bulb = lamp.Source.GetComponent<RepairPoint>();
            bulb.Break();
            Assert.That(bulb.State, Is.EqualTo(RepairState.Broken));
            Do(power, "turn_off");
            Do(lamp, "position_ladder");
            real.SetOn(true);
            Do(power, "turn_off");
            Do(lamp, "remove_damaged_bulb");
            Do(lamp, "remove_damaged_bulb");
            Do(lamp, "install_bulb");
            yield return null;
            Do(lamp, "install_bulb");
            yield return null;
            Do(power, "turn_on");
            real.SetOn(false);
            Do(power, "turn_on");
            Do(lamp, "test_lights");
            yield return null;
            Assert.That(Next(), Is.EqualTo("done"));
            yield return new WaitForSeconds(.3f);
            Assert.That(manager.GetTask("HA-03").Completed, Is.True);
        }

        [UnityTest]
        public IEnumerator ShortPressStillUsesTheFurnitureUnderATask()
        {
            manager.BeginRoundWithTasks(PalaceTaskManager.LocalPlayerId, player, Five(manager, "BE-01"), 123);
            Unlock(manager);
            yield return null;
            var bed = (PalaceTaskObject)manager.GetObject("be01_bed");
            Stand(Spot(bed).feet, bed.AimPoint);
            input.RefreshFocus();
            Assert.That(input.Focus, Is.SameAs(bed));
            Assert.That(input.UseBehindTask(), Is.True, "A short press has to lie down on the bed.");
            Assert.That(input.Focus, Is.Not.InstanceOf<PalaceTaskObject>());
            Assert.That(bed.Value("SheetFlat"), Is.Zero, "The task itself needs the long press.");
        }

        private static bool Hits(List<Renderer> parts, Ray ray, float reach)
        {
            foreach (var part in parts)
            {
                if (!part || !part.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh || !part.bounds.IntersectRay(ray, out var d) || d > reach) continue;
                if (!filter.sharedMesh.isReadable) return true;
                var local = new Ray(part.transform.InverseTransformPoint(ray.origin), part.transform.InverseTransformVector(ray.direction));
                if (part.isPartOfStaticBatch) local = ray;
                Vector3 way = part.isPartOfStaticBatch ? ray.direction : part.transform.InverseTransformVector(ray.direction); // keeps world length
                var points = filter.sharedMesh.vertices;
                var corners = filter.sharedMesh.triangles;
                for (int i = 0; i < corners.Length; i += 3)
                {
                    Vector3 a = points[corners[i]], ab = points[corners[i + 1]] - a, ac = points[corners[i + 2]] - a;
                    var p = Vector3.Cross(way, ac);
                    float det = Vector3.Dot(ab, p);
                    if (Mathf.Abs(det) < 1e-9f) continue;
                    var t = local.origin - a;
                    float u = Vector3.Dot(t, p) / det;
                    if (u < 0 || u > 1) continue;
                    var q = Vector3.Cross(t, ab);
                    float v = Vector3.Dot(way, q) / det;
                    if (v < 0 || u + v > 1) continue;
                    float along = Vector3.Dot(ac, q) / det;
                    if (along > 0 && along <= reach) return true;
                }
            }
            return false;
        }
    }
}
#endif
