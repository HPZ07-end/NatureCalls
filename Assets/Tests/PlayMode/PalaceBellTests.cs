#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Player;
using NatureCalls.Tasks;
using NatureCalls.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.Tests
{
    /// <summary>The Palace bell, the spray it sets off, and the tools that clean up after it (docs/design/palace-bell.md).</summary>
    public sealed class PalaceBellTests
    {
        private static readonly string[] Tasks = { "DI-06", "BA-01", "KI-02", "HA-07", "BE-02" };
        private Playground world;
        private Movement player;
        private PlayerInput input;
        private Spray spray;
        private PalaceRound round;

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
            spray = player.GetComponent<Spray>();
            round = PalaceRound.Current;
            Open();
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale = 1;
            Match.End();
            // The next fixture looks its objects up by type and must not find this scene's.
            var scene = SceneManager.GetSceneByPath("Assets/Scenes/Palace.unity");
            if (!scene.isLoaded) yield break;
            if (SceneManager.sceneCount == 1) SceneManager.CreateScene("Runtime test cleanup");
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        private void Place(Vector3 position, Vector3 aim)
        {
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = position;
            player.LookAt(aim);
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        // The middle of the salon, on open floor.
        private void Open()
        {
            var flower = Object.FindObjectsByType<PlaceableItem>(FindObjectsSortMode.None)
                .First(p => p.name == "Flowers" && p.transform.parent != null && p.transform.parent.name == "Central salon" && p.transform.position.y < 2.5f);
            var at = flower.transform.position - Vector3.forward * 1.95f;
            at.y = 1.84f;
            Place(at, at - Vector3.forward);
        }

        private void Burst(float seconds) => spray.Begin(new SprayState { Start = Mess.Now - Spray.WarningSeconds, Seconds = seconds });
        private Mess[] Trail => world.Messes.Where(m => m && m.Kind == MessKind.LooseStool).ToArray();
        private float Area => Standings.Calculate(world.Messes, new List<Standing> { new() { Author = StoolOutput.AuthorOf(player) } })[0].Tiles * (float)Footprint.TileArea;

        private int Drop(Vector3 at, float age, Author? author = null, int amount = Spray.PatchAmount)
        {
            int index = world.AddMess(MessKind.LooseStool, at);
            world.Messes[index].SetPortion(new Portion(author ?? StoolOutput.AuthorOf(player), StoolKind.Loose, amount), Mess.Now - age);
            return index;
        }

        private void Capture(string name)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var camera = world.Camera.Output;
            var target = new RenderTexture(1280, 720, 24);
            var moved = new List<Canvas>();
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = .4f;
                moved.Add(canvas);
            }
            var before = camera.targetTexture;
            camera.targetTexture = target;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            RenderTexture.active = null;
            camera.targetTexture = before;
            foreach (var canvas in moved) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            System.IO.Directory.CreateDirectory("Artifacts/PalaceBell");
            System.IO.File.WriteAllBytes($"Artifacts/PalaceBell/{name}.png", image.EncodeToPNG());
            Object.Destroy(image);
            target.Release();
        }

        [UnityTest]
        public IEnumerator EachBellWantsOneMoreTaskAndLongerDebtsSprayLonger()
        {
            round.BeginRound(7);
            var tasks = PalaceTaskManager.Current.LocalAssignment.Tasks;
            Assert.That(PalaceRound.Bells, Is.LessThan(PalaceTaskManager.TasksPerPlayer), "The fifth task is a choice.");
            Assert.That(round.Owed(player), Is.EqualTo(1));
            round.Advance(100);
            Assert.That(spray.Phase, Is.EqualTo(SprayPhase.None));
            yield return null;
            yield return null;
            var view = Object.FindFirstObjectByType<PalaceTaskView>();
            Assert.That(view.Rows.Count(r => r.Due), Is.EqualTo(1));
            Capture("bell-soon");
            round.Advance(21);
            Assert.That(spray.Phase, Is.EqualTo(SprayPhase.Warning));
            Assert.That(spray.Seconds, Is.EqualTo(8));
            yield return null;
            yield return null;
            Assert.That(view.Rows.Count(r => r.Due), Is.EqualTo(2), "The next bell wants two in all.");
            tasks[0].Completed = tasks[1].Completed = true;
            Assert.That(round.Owed(player), Is.Zero);
            spray.Apply(default);
            round.Advance(120);
            Assert.That(round.BellsRung, Is.EqualTo(2));
            Assert.That(spray.Phase, Is.EqualTo(SprayPhase.None), "Nothing owed, nothing happens.");
            tasks[0].Completed = tasks[1].Completed = false;
            round.Advance(120);
            Assert.That(spray.Seconds, Is.EqualTo(16));
            round.Advance(120);
            Assert.That(spray.Seconds, Is.EqualTo(20));
            Assert.That(round.NextBellIn, Is.EqualTo(float.PositiveInfinity));
            Assert.That(round.Owed(player), Is.Zero, "The last two minutes are for cleaning.");
            spray.Apply(default);
            round.Advance(119);
            Assert.That(spray.Phase, Is.EqualTo(SprayPhase.None));
        }

        [UnityTest]
        public IEnumerator WarningLeavesTheBodyFreeThenTheSprayRunsAndLeavesATrail()
        {
            spray.Begin(1);
            yield return new WaitForSeconds(1);
            Assert.That(spray.Phase, Is.EqualTo(SprayPhase.Warning));
            Assert.That(spray.OutOfHands, Is.False);
            yield return new WaitForSeconds(1.4f);
            Capture("warning");
            var start = player.transform.position;
            yield return new WaitForSeconds(1.6f);
            Assert.That(spray.OutOfHands, Is.True);
            Assert.That(Vector3.Distance(player.transform.position, start), Is.GreaterThan(1), "Recoil moves an idle player.");
            Assert.That(Trail.Length, Is.GreaterThan(1));
            Assert.That(Trail.All(m => m.Portion.Author.Equals(StoolOutput.AuthorOf(player))), Is.True);
            yield return new WaitForSeconds(1);
            Capture("spraying");
            yield return new WaitForSeconds(6.6f);
            Assert.That(spray.Phase, Is.EqualTo(SprayPhase.None).Or.EqualTo(SprayPhase.Recovery));
            int left = Trail.Length;
            yield return new WaitForSeconds(1.2f);
            Assert.That(spray.OutOfHands, Is.False);
            Assert.That(Trail.Length, Is.EqualTo(left), "The slide afterwards is clean.");
            var rest = player.transform.position;
            yield return new WaitForSeconds(.3f);
            Assert.That(Vector3.Distance(player.transform.position, rest), Is.LessThan(.05f));
            Debug.Log($"SPRAY_STRAIGHT|patches={left}|area={Area:0.00}");
            Assert.That(left, Is.GreaterThan(20), "Not steering at all has to cost more than circling on the spot.");
        }

        [UnityTest]
        public IEnumerator ATaskFinishedOnTheStrokeOfTheBellStillCounts()
        {
            spray.Begin(2);
            spray.Settle(1);
            Assert.That(spray.Seconds, Is.EqualTo(Spray.BaseSeconds));
            spray.Settle(0);
            Assert.That(spray.Phase, Is.EqualTo(SprayPhase.None));
            spray.Begin(1);
            yield return new WaitForSeconds(1.2f);
            spray.Settle(0);
            Assert.That(spray.Phase, Is.EqualTo(SprayPhase.Warning), "After that it is simply late.");
        }

        [UnityTest]
        public IEnumerator PalaceWalksAtTwiceThePaceWithoutBeingHurtByWhatLiesAround()
        {
            input.enabled = false;
            var avatar = player.GetComponent<Network.Avatar>();
            player.transform.rotation = Quaternion.identity;
            var prize = PalaceItem.Grant(player, 3);
            prize.Take(player);
            yield return null;
            prize.ReleaseAt(player.transform.position + Vector3.forward * 1.2f + Vector3.up * .6f, Quaternion.identity);
            yield return new WaitForSeconds(1.5f);
            Assert.That(prize.Harmless, Is.False, "Test setup: an ordinary item by now.");
            float walked = 0;
            for (int way = 0; way < 4; way++)
                for (float t = 0; t < .5f; t += Time.deltaTime)
                {
                    var from = player.transform.position;
                    player.MoveStep(player.transform.forward * (1.9f * Time.deltaTime * (way % 2 == 0 ? 1 : -1)), Time.deltaTime);
                    walked = Mathf.Max(walked, Vector3.ProjectOnPlane(player.transform.position - from, Vector3.up).magnitude / Time.deltaTime);
                    Assert.That(avatar.IsStunned, Is.False, "Walking into a resting item is not being hit by it.");
                    yield return null;
                }
            Assert.That(walked, Is.InRange(1.9f * 2 * .85f, 1.9f * 2 * 1.4f));
        }

        [UnityTest]
        public IEnumerator CirclingKeepsTheDisasterSmall()
        {
            input.enabled = false;
            Burst(6);
            while (spray.Phase == SprayPhase.Spraying)
            {
                spray.Drive(Vector2.zero, 1, Time.deltaTime);
                yield return null;
            }
            Debug.Log($"SPRAY_CIRCLE|patches={Trail.Length}|area={Area:0.00}");
            Assert.That(Trail.Length, Is.InRange(5, 16), "Six seconds cover 30 m, but the circle is only about 5 m round.");
        }

        [UnityTest]
        public IEnumerator BellThrowsASitterOffTheToilet()
        {
            var toilet = Object.FindObjectsByType<Toilet>(FindObjectsSortMode.None).First(t => t.Anchor != null);
            var front = toilet.SittingRotation * Vector3.forward;
            var at = toilet.TargetCenter + front * .85f;
            at.y = MessLook.FloorBelow(at).y + .04f;
            Place(at, toilet.TargetCenter);
            yield return new WaitForSeconds(.2f);
            Assert.That(toilet.Sit(player), Is.True, "Test setup: sits down.");
            yield return new WaitForSeconds(1);
            Assert.That(player.GetComponent<Posture>().IsResting, Is.True);
            var seat = player.transform.position;
            Burst(4);
            yield return new WaitForSeconds(1.5f);
            Assert.That(toilet.Occupant, Is.Null);
            Assert.That(player.GetComponent<Posture>().State, Is.EqualTo(PostureState.Standing));
            Assert.That(Vector3.Distance(player.transform.position, seat), Is.GreaterThan(.4f));
            Assert.That(Trail.Length, Is.GreaterThan(0));
            Capture("off-the-toilet");
        }

        [UnityTest]
        public IEnumerator EveryClosedDoorBurstsOpenAndALockedOneIsAWall()
        {
            var failures = new List<string>();
            foreach (var door in Object.FindObjectsByType<Door>(FindObjectsSortMode.None).Where(d => d.Panel.size.y > 1.5f).OrderBy(d => d.name))
                foreach (int side in new[] { 1, -1 })
                {
                    // Locked on one side only: a wall is a wall from both.
                    foreach (bool locked in side > 0 ? new[] { true, false } : new[] { false })
                    {
                        // The last run must be over, or it opens the next door while that one is closing.
                        spray.Apply(default);
                        Open();
                        yield return null;
                        door.Locked = false;
                        door.SetOpen(false);
                        yield return new WaitForSeconds(.4f);
                        var bounds = door.Panel.bounds;
                        var through = (bounds.size.x < bounds.size.z ? Vector3.right : Vector3.forward) * side;
                        var before = bounds.center - through * 1.1f;
                        before.y = bounds.min.y + .04f;
                        door.Locked = locked;
                        Place(before, before + through);
                        Burst(1);
                        float furthest = float.NegativeInfinity;
                        for (float t = 0; t < .9f; t += Time.deltaTime)
                        {
                            furthest = Mathf.Max(furthest, Vector3.Dot(player.transform.position - bounds.center, through));
                            yield return null;
                        }
                        if (locked ? door.IsOpen || furthest > 0 : !door.IsOpen || furthest < .3f)
                            failures.Add($"{door.transform.parent.name}/{door.name} side {side} locked {locked}: open {door.IsOpen}, reached {furthest:0.00}, from {before}, " +
                                string.Join(" ", Physics.CapsuleCastAll(before + Vector3.up * .5f, before + Vector3.up * 1.4f, .3f, through, 1.6f, ~0, QueryTriggerInteraction.Ignore).Select(h => h.collider.name + "@" + h.distance.ToString("0.00"))));
                        door.Locked = false;
                    }
                }
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }

        [UnityTest]
        public IEnumerator SprayGoesOnWhileStunnedAndRunningIntoSomebodyStaggersBoth()
        {
            Burst(5);
            yield return new WaitForSeconds(.4f);
            var avatar = player.GetComponent<Network.Avatar>();
            avatar.Stagger(.6f);
            yield return null;
            var at = player.transform.position;
            yield return new WaitForSeconds(.3f);
            Assert.That(Vector3.Distance(player.transform.position, at), Is.LessThan(.15f));
            Assert.That(spray.Phase, Is.EqualTo(SprayPhase.Spraying));
            yield return new WaitForSeconds(1);
            var body = Object.Instantiate(world.PlayerPrefab, player.transform.position + player.transform.forward * .7f, Quaternion.identity);
            var victim = body.GetComponent<Network.Avatar>();
            bool both = false;
            for (float t = 0; t < 1.5f && !both; t += Time.deltaTime)
            {
                body.transform.position = victim.IsStunned ? body.transform.position : player.transform.position + player.transform.forward * .6f;
                both = victim.IsStunned && avatar.IsStunned;
                yield return null;
            }
            Object.Destroy(body);
            Assert.That(both, Is.True);
        }

        [UnityTest]
        public IEnumerator RewardsLandAtTheFeetWithoutStunningTheirWinner()
        {
            var avatar = player.GetComponent<Network.Avatar>();
            var floor = player.transform.position;
            for (int i = 0; i < PalaceTaskManager.TasksPerPlayer; i++)
            {
                var prize = PalaceItem.Grant(player, i);
                for (float t = 0; t < 1.2f; t += Time.deltaTime)
                {
                    Assert.That(avatar.IsStunned, Is.False, prize.Spec.model);
                    yield return null;
                }
                Assert.That(prize.transform.position.y, Is.GreaterThan(floor.y - .05f), prize.Spec.model + " fell through the floor.");
                Assert.That(Vector3.Distance(prize.transform.position, floor), Is.LessThan(2.2f), prize.Spec.model);
                Assert.That(prize.CanPickup(player), Is.True, prize.Spec.model);
            }
        }

        [UnityTest]
        public IEnumerator WideMopTakesTheFloorAroundItAndCountsAsOneStrokeOfDisgust()
        {
            var mop = PalaceItem.Grant(player, 3);
            Assert.That(mop.Spec.model, Is.EqualTo("WideMop"));
            mop.Take(player);
            yield return null;
            var needs = player.GetComponent<PlayerNeeds>();
            var near = player.transform.position + player.transform.forward * .7f;
            for (int i = -2; i <= 2; i++) Drop(near + player.transform.right * (i * .7f), 1);
            int dry = Drop(near + player.transform.forward * .5f, Portion.DrySeconds + 1);
            int far = Drop(near + player.transform.right * 3.2f, 1);
            needs.BeginRound(0);
            float before = needs.Disgust;
            Assert.That(input.BeginCleaning(world.Messes.First(m => m && m.CanClean(player))), Is.True);
            input.ContinueCleaning(true, 60);
            Assert.That(Trail.Select(m => m.Index), Is.EquivalentTo(new[] { dry, far }));
            Assert.That(needs.Disgust - before, Is.InRange(.01f, NeedsRules.CleaningDisgust + .5f));
        }

        [UnityTest]
        public IEnumerator RoseWaterMakesDriedStoolMoppableAgain()
        {
            var bottle = PalaceItem.Grant(player, 1);
            Assert.That(bottle.Spec.model, Is.EqualTo("Sprayer"));
            bottle.Take(player);
            yield return null;
            Assert.That(bottle.Use(player, null, false), Is.False, "Nothing dry, nothing spent.");
            int index = Drop(player.transform.position + player.transform.forward, Portion.DrySeconds + 5);
            Assert.That(world.Messes[index].Dry, Is.True);
            yield return null;
            Capture("rose-water");
            Assert.That(bottle.Use(player, null, false), Is.True);
            Assert.That(world.Messes[index].Dryness, Is.LessThan(.01f));
            Assert.That(bottle.RemainingUses, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator TurtleCrawlsFromPatchToPatchThenIsSpent()
        {
            var item = PalaceItem.Grant(player, 2);
            Assert.That(item.Spec.model, Is.EqualTo("Turtle"));
            var turtle = item.GetComponent<Turtle>();
            item.Take(player);
            yield return null;
            var other = new Author(987654);
            for (int i = 0; i < 6; i++) Drop(player.transform.position + player.transform.forward * (1 + i * .5f), i % 2 == 0 ? 1 : Portion.DrySeconds + 1);
            int theirs = Drop(player.transform.position + player.transform.forward * 1.2f + player.transform.right * .4f, 1, other);
            Assert.That(item.Use(player, null, false), Is.True);
            Assert.That(item.IsPickedUp, Is.False);
            yield return new WaitForSeconds(.7f);
            Assert.That(turtle.Running, Is.True);
            Assert.That(item.CanPickup(player), Is.False);
            Capture("turtle");
            yield return new WaitForSeconds(6);
            Assert.That(Trail.Select(m => m.Index), Is.EqualTo(new[] { theirs }), "Fresh and dry, but only its owner's.");
            Time.timeScale = 6;
            yield return new WaitForSeconds(Turtle.RunSeconds - 2.5f);
            Time.timeScale = 1;
            Assert.That(item.Stored, Is.True);
        }

        [UnityTest]
        public IEnumerator SealPassesASpillOnAndNobodyAloneGetsOne()
        {
            Assert.That(PalaceItem.RewardModel(4), Is.EqualTo("Turtle"), "Nobody to pass it on to.");
            var body = Object.Instantiate(world.PlayerPrefab, player.transform.position + player.transform.right * 2.5f, Quaternion.identity);
            yield return null;
            var seal = PalaceItem.Grant(player, 4);
            Assert.That(seal.Spec.model, Is.EqualTo("Stamp"));
            seal.Take(player);
            yield return null;
            Assert.That(seal.Use(player, null, false), Is.False);
            for (int i = 0; i < 3; i++) Drop(player.transform.position + player.transform.forward * (.8f + i * .5f), 200);
            int far = Drop(player.transform.position + player.transform.forward * 4.5f, 1);
            // Unspawned avatars share client zero, so the change of owner is checked with an author of its own.
            var them = new Author(42);
            Assert.That(PalaceItem.PassOn(player, them), Is.True);
            Assert.That(Trail.Count(m => m.Portion.Author.Equals(them)), Is.EqualTo(3));
            Assert.That(world.Messes[far].Portion.Author, Is.EqualTo(StoolOutput.AuthorOf(player)));
            Assert.That(Trail.Count(m => m.Dry), Is.EqualTo(3), "Its age does not change.");
            Drop(player.transform.position + player.transform.forward * .8f, 1);
            Assert.That(seal.Use(player, null, false), Is.True);
            Assert.That(seal.Stored, Is.True);
            Object.Destroy(body);
        }

        [UnityTest]
        public IEnumerator AFloorOfTrailsStaysPlayable()
        {
            var floor = player.transform.position;
            IEnumerator Measure(System.Action<float> done)
            {
                yield return new WaitForSecondsRealtime(1);
                float start = Time.realtimeSinceStartup;
                int frames = 0;
                while (Time.realtimeSinceStartup - start < 3) { frames++; yield return null; }
                done((Time.realtimeSinceStartup - start) * 1000 / frames);
            }
            float empty = 0, full = 0;
            yield return Measure(ms => empty = ms);
            for (int i = 0; i < 1500; i++)
                Drop(new Vector3(floor.x + (i % 50 - 25) * .5f, floor.y, floor.z + (i / 50 - 15) * .5f), 1, new Author((ulong)(i % 4)));
            yield return Measure(ms => full = ms);
            Debug.Log($"SPRAY_LOAD|empty={empty:0.0}ms|patches1500={full:0.0}ms");
            Capture("fifteen-hundred");
            Assert.That(full - empty, Is.LessThan(12), $"{empty:0.0} ms became {full:0.0} ms.");
        }
    }
}
#endif
