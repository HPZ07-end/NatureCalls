using System.Collections;
using System.IO;
using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Input;
using NatureCalls.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.Tests
{
    /// <summary>GLOSSARY Squatting/统一如厕过程: timed look-down, the falling stool and splash.</summary>
    public sealed class ToiletingViewTests
    {
        private Map.Playground world;
        private Movement player;
        private PlayerInput input;
        private PlayerNeeds needs;

        [UnitySetUp] public IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync("Assets/Scenes/Playground.unity", LoadSceneMode.Additive);
            yield return null;
            world = Object.FindFirstObjectByType<Map.Playground>(); player = world.OfflinePlayer;
            input = player.GetComponent<PlayerInput>(); input.enabled = false;
            needs = player.GetComponent<PlayerNeeds>(); needs.BeginRound(0);
        }
        [UnityTearDown] public IEnumerator Unload()
        {
            MatchContext.Reset(); ToiletingFx.ButtSplashChance = .5f;
            world.StopPractice();
            yield return SceneManager.UnloadSceneAsync("Playground");
        }
        private void Place(Vector3 position, Vector3 forward)
        {
            player.GetComponent<CharacterController>().enabled = false;
            player.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
        }
        private Toilet Sit()
        {
            var toilet = Object.FindFirstObjectByType<Toilet>();
            Place(toilet.Anchor.position - toilet.Anchor.forward * .15f, toilet.Anchor.forward);
            Transit.Ready(player);
            Assert.That(input.TryToilet(), Is.True);
            player.SetPitch(55); input.RefreshAimPhase(); // looking down is the aim; a second C would poop
            Assert.That(input.Phase, Is.EqualTo(PlayerInput.Stage.Aiming));
            return toilet;
        }

        [Test] public void ViewIsAttachedToThePlayer()
        {
            Assert.That(player.GetComponent<ToiletGaze>(), Is.Not.Null);
            Assert.That(player.GetComponent<ToiletingFx>(), Is.Not.Null);
            Assert.That(player.GetComponent<ComfortSparkle>(), Is.Not.Null);
        }

        [UnityTest] public IEnumerator LookingDownIsTimedShowsTheLandingAndEarnsComfort()
        {
            MatchContext.Phase = MatchPhase.Playing;
            Sit();
            var gaze = player.GetComponent<ToiletGaze>();
            player.SetPitch(0); // head up first (the view now stays wherever the mouse puts it)
            yield return null;
            Assert.That(gaze.Looking, Is.False);
            float comfort = needs.Comfort;
            for (float t = 0; t < .6f; t += Time.deltaTime) { gaze.Push(1); yield return null; }
            Assert.That(gaze.Looking, Is.True);
            Assert.That(player.Pitch, Is.GreaterThan(45), "Head bowed (positive pitch looks down).");
            Capture("toileting-defecation-aim.png");
            Assert.That(gaze.Marker == null || !gaze.Marker.activeSelf, Is.True, "Blind aim has no landing marker.");
            Assert.That(gaze.DriftScale, Is.EqualTo(ToiletGaze.DriftWhileLooking));
            yield return null;
            Assert.That(input.Phase, Is.EqualTo(PlayerInput.Stage.Aiming), "Looking down far enough is the squat aim.");
            for (float t = 0; t < ToiletGaze.Budget + 1.5f; t += Time.deltaTime) yield return null;
            Assert.That(gaze.Looking, Is.True, "No time limit: the head stays bowed while the player keeps looking down.");
            Assert.That(player.Pitch, Is.GreaterThan(45), "Nothing pulls the view back up.");
            player.SetPitch(0); yield return null;
            Assert.That(input.Phase, Is.EqualTo(PlayerInput.Stage.Squatting), "Looking back up leaves the aim.");
            Assert.That(gaze.Marker == null || !gaze.Marker.activeSelf, Is.True);
            Assert.That(needs.Comfort, Is.GreaterThan(comfort), "PlayerNeeds rewards the bowed head.");
        }

        [UnityTest] public IEnumerator StoolFallsIntoTheWaterAndCanSplashTheButtocks()
        {
            Sit();
            ToiletingFx.ButtSplashChance = 1;
            var delta = input.TargetCenter - input.CurrentLanding; input.TickAim(.01f, new Vector2(delta.x, delta.z));
            var fx = player.GetComponent<ToiletingFx>();
            bool? inBowl = null, butt = null; fx.Dropped += (bowl, splash) => { inBowl = bowl; butt = splash; };
            fx.BeginDrop();
            Assert.That(fx.Dropping, Is.True);
            for (float t = 0; t < 5 && inBowl == null; t += Time.deltaTime) yield return null; // a soft log is squeezed out slowly
            Assert.That(inBowl, Is.True, "Seen falling into the bowl.");
            Assert.That(butt, Is.True);
            Assert.That(SplashOverlay.Current != null && SplashOverlay.Current.gameObject.activeSelf, Is.True, "The splash is obvious on screen.");
        }

        [UnityTest] public IEnumerator SecondPressStartsEscOnlyLeavesAnUnstartedAim()
        {
            MatchContext.Phase = MatchPhase.Playing;
            Transit.Full(player);
            Assert.That(needs.InEndurance, Is.True, "A full bowel turns on the red endurance state.");
            Sit(); player.SetPitch(0); input.RefreshAimPhase();
            Assert.That(input.Phase, Is.EqualTo(PlayerInput.Stage.Squatting));
            Assert.That(input.CancelAim(), Is.True, "Esc stands up from an unstarted squat.");
            Assert.That(input.Phase, Is.EqualTo(PlayerInput.Stage.None));
            Sit(); yield return null;
            player.SetPitch(0);
            int drops = input.DropSerial;
            PlayerInput.ReleaseScale = 1f; // real timing for this check
            try
            {
                Assert.That(input.TryToilet(), Is.True, "A second C poops even without looking down.");
                for (int i = 0; i < 5; i++) yield return null;
                Assert.That(input.Releasing, Is.True, "Pooping takes time.");
                Assert.That(input.Phase, Is.EqualTo(PlayerInput.Stage.Squatting).Or.EqualTo(PlayerInput.Stage.Aiming), "Regression: the release no longer stands the player up at once.");
                Assert.That(input.CancelAim(), Is.False, "Esc does nothing once pooping has started.");
                var before = player.transform.position; input.Shuffle(new Vector2(1, 0), .2f);
                Assert.That(Vector3.Distance(player.transform.position, before), Is.GreaterThan(.05f), "WASD still shifts the squat while pooping.");
                var fx = player.GetComponent<ToiletingFx>();
                Assert.That(fx.EmergingPieces, Is.GreaterThan(0), "Stage 1: the stool is coming out of the buttocks.");
                float deadline = Time.time + 6;
                while (fx.FallingPieces == 0 && Time.time < deadline) yield return null;
                Assert.That(fx.FallingPieces, Is.GreaterThan(0), "Stage 2: it lets go and the physics engine drops it.");
                deadline = Time.time + 6;
                while (input.Phase != PlayerInput.Stage.None && Time.time < deadline) yield return null;
            }
            finally { PlayerInput.ReleaseScale = 0f; }
            Assert.That(input.Phase, Is.EqualTo(PlayerInput.Stage.None), "Settled when the release time is over.");
            Assert.That(input.DropSerial, Is.EqualTo(drops + 1), "The falling stool plays even without looking down.");
            Assert.That(needs.InEndurance, Is.False, "Relief ends the red endurance state.");
        }

        [UnityTest] public IEnumerator SquattingOnTheFloorLooksBetweenTheLegsLikeOnTheToilet()
        {
            Place(player.transform.position, player.transform.forward);
            Transit.Ready(player);
            Assert.That(input.TryToilet(), Is.True); Assert.That(player.Seat, Is.Null, "Outside a stall: floor squat.");
            var eyeBefore = world.Camera.Eye.position;
            player.SetPitch(70); yield return null; yield return null;
            Assert.That(world.Camera.Gaze, Is.GreaterThan(.3f), "The bowed head drives the look-down on the floor too.");
            Assert.That(Vector3.Dot(world.Camera.Eye.position - eyeBefore, player.transform.forward), Is.GreaterThan(.05f), "Leans forward over the knees.");
        }

        [UnityTest] public IEnumerator AimedPoopEndsUpInTheBowlAndAFlushEmptiesIt()
        {
            MatchContext.Phase = MatchPhase.Playing; needs.BeginRound(1);
            var toilet = Object.FindFirstObjectByType<Toilet>();
            var facing = Vector3.ProjectOnPlane(toilet.Anchor.forward, Vector3.up).normalized;
            var over = toilet.TargetCenter + facing * NatureCalls.Core.NeedsRules.ButtOffset; over.y = toilet.Anchor.position.y;
            Place(over, facing); // buttocks right over the opening
            Transit.Ready(player);
            Assert.That(input.TryToilet(), Is.True, "First C squats here.");
            Assert.That(input.TryToilet(), Is.True, "Second C poops."); yield return null;
            Assert.That(toilet.BowlStools, Is.EqualTo(1), "The stool is in the bowl.");
            Assert.That(world.Messes.Count(m => m != null && m.gameObject.activeSelf), Is.Zero, "Nothing outside the toilet.");
            Assert.That(toilet.transform.Find("Bowl contents"), Is.Not.Null, "Visible in the bowl.");
            var button = toilet.GetComponentInChildren<ToiletFlushButton>(true) ?? Object.FindObjectsByType<ToiletFlushButton>(FindObjectsSortMode.None).First(b => b.Toilet == toilet);
            int flushes = toilet.FlushCount;
            Assert.That(button.Perform(new InteractionContext(player, 0, false, null)), Is.True);
            Assert.That(toilet.BowlStools, Is.Zero, "A flush empties the bowl.");
            Assert.That(toilet.FlushCount, Is.EqualTo((flushes + 1) & 15), "Counted so every peer plays the flush.");
            Assert.That(Object.FindFirstObjectByType<FlushSwirl>(), Is.Not.Null, "The flush is visible: water swirls and the contents go down.");

            // Regression: squatting, WASD shifts the body back over the toilet and it stays there (it used to be
            // pushed out of the toilet's collider every frame, which felt like WASD being stuck).
            Transit.Ready(player);
            Assert.That(input.TryToilet(), Is.True);
            var start = player.transform.position;
            for (int i = 0; i < 12; i++) input.Shuffle(new Vector2(0, -1), .05f);
            var shifted = player.transform.position;
            Assert.That(Vector3.Distance(shifted, start), Is.GreaterThan(.2f), "WASD moves the squat.");
            input.enabled = true; for (int i = 0; i < 6; i++) yield return null; input.enabled = false;
            Assert.That(Vector3.Distance(player.transform.position, shifted), Is.LessThan(.02f), "It stays where WASD put it.");
        }

        [UnityTest] public IEnumerator ComfortBoostSparkles()
        {
            var sparkle = player.GetComponent<ComfortSparkle>();
            yield return null;
            needs.CompleteToileting(true);
            yield return null;
            Assert.That(sparkle.Bursts, Is.EqualTo(1));
        }

        [Test] public void UnstartedSquatCannotSuppressForcedRelief()
        {
            Sit();
            for (int i = 0; i < 4000 && needs.ReleasedAmount == 0; i++) needs.Advance(.05f);
            Assert.That(needs.ReleasedAmount, Is.EqualTo(NatureCalls.Core.Bowel.Capacity));
            Assert.That(input.IsToileting, Is.False);
        }

        private static System.Collections.Generic.IEqualityComparer<Vector3> Vector3EqualityComparerWithin(float tolerance) => new Vector3Within(tolerance);
        // Batch runs have no window (ScreenCapture writes nothing), so render the player's camera directly.
        private void Capture(string name)
        {
            var dir = System.Environment.GetEnvironmentVariable("NATURECALLS_RUN_PATH");
            if (string.IsNullOrEmpty(dir)) return;
            var camera = world.Camera.Output;
            world.Camera.UpdateTargets();
            var texture = new RenderTexture(960, 540, 24); texture.Create();
            var image = new Texture2D(960, 540, TextureFormat.RGB24, false); var previous = RenderTexture.active;
            try
            {
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = texture });
                RenderTexture.active = texture; image.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); image.Apply();
                File.WriteAllBytes(Path.Combine(dir, name), image.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; texture.Release(); Object.Destroy(texture); Object.Destroy(image); }
        }
        private sealed class Vector3Within : System.Collections.Generic.IEqualityComparer<Vector3>
        {
            private readonly float tolerance; public Vector3Within(float value) => tolerance = value;
            public bool Equals(Vector3 a, Vector3 b) => Vector3.Distance(a, b) <= tolerance;
            public int GetHashCode(Vector3 v) => 0;
        }
    }
}
