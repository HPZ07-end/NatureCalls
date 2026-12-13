using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using System.Collections;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Network;
using NatureCalls.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using PlayerInput = NatureCalls.Input.PlayerInput;
namespace NatureCalls.Tests
{
    public sealed class ToiletingTests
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
            world.StopPractice();
            var manager = Unity.Netcode.NetworkManager.Singleton;
            if (manager != null) { if (manager.IsListening) manager.Shutdown(); Object.Destroy(manager.gameObject); yield return null; }
            yield return SceneManager.UnloadSceneAsync("Playground");
        }
        [UnityTest]
        public IEnumerator FullToiletingAndGaitWorkOnStandardStall()
        {
            var original = Map.MapRules.Current;
            var rules = Object.Instantiate(original);
            rules.BodyControl = Map.BodyControl.Gait;
            rules.Clothing = rules.OverviewCamera = true;
            rules.Toileting = Map.ToiletingMode.Full;
            Map.MapRules.Current = rules;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var settings = InputSystem.settings;
            var mode = settings.updateMode;
            var background = settings.backgroundBehavior;
            var editor = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            void Keys(params Key[] keys)
            {
                InputSystem.Update();
                InputState.Change(keyboard, new KeyboardState(keys));
                keyboard.MakeCurrent();
            }
            try
            {
                input.CaptureMouse = false;
                input.enabled = true;
                yield return null;
                var start = player.transform.position;
                Keys(Key.A);
                yield return new WaitForSeconds(.25f);
                Keys();
                yield return new WaitForSeconds(.3f);
                Assert.That(Vector3.Distance(start, player.transform.position), Is.GreaterThan(.05f));
                var toilet = Object.FindFirstObjectByType<Toilet>();
                var front = toilet.TargetCenter + toilet.SittingRotation * Vector3.forward * .7f;
                front.y = player.transform.position.y;
                var controller = player.GetComponent<CharacterController>();
                controller.enabled = false;
                player.transform.position = front;
                player.LookAt(toilet.TargetCenter);
                controller.enabled = true;
                Physics.SyncTransforms();
                yield return null;
                Keys(Key.C);
                yield return null;
                Keys();
                yield return new WaitForSeconds(.9f);
                Assert.That(toilet.SeatReady, Is.True, $"front={front}, bowl={toilet.TargetCenter}, player={player.transform.position}, in stall={toilet.Contains(player)}");
                player.GetComponent<PlayerAppearance>().LowerPants();
                yield return new WaitForSeconds(.8f);
                Keys(Key.C);
                yield return null;
                Keys();
                Assert.That(input.IsToileting, Is.True);
                yield return new WaitForSeconds(5.2f);
                Assert.That(needs.Unwiped, Is.True);
                var paper = Object.FindFirstObjectByType<PaperRoll>();
                paper.Take(player);
                int uses = paper.RemainingUses;
                int required = needs.PaperRequired;
                InputState.Change(mouse, new MouseState().WithButton(MouseButton.Right));
                mouse.MakeCurrent();
                yield return new WaitForSeconds(required * .8f + .3f);
                Assert.That(needs.Unwiped, Is.False);
                Assert.That(paper.RemainingUses, Is.EqualTo(uses - required));
                Assert.That(toilet.BowlPaper, Is.EqualTo(required));
                var flush = Object.FindObjectsByType<ToiletFlushButton>(FindObjectsSortMode.None).First(b => b.Toilet == toilet);
                Assert.That(flush.Perform(new InteractionContext(player, 0, false, null)), Is.True);
                Assert.That(toilet.BowlPaper, Is.Zero);
                Assert.That(toilet.BowlStools, Is.Zero);
            }
            finally
            {
                input.enabled = false;
                settings.updateMode = mode;
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = editor;
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
                Map.MapRules.Current = original;
                Object.Destroy(rules);
            }
        }

        private void Place(Vector3 position, Vector3 forward)
        {
            player.GetComponent<CharacterController>().enabled = false;
            player.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
        }
        private Toilet Align()
        {
            var toilet = Object.FindFirstObjectByType<Toilet>();
            var alignedPosition = toilet.Anchor.position - toilet.Anchor.forward * .15f;
            Place(alignedPosition, toilet.Anchor.forward);
            Assert.That(input.TryToilet(), Is.True);
            Assert.That(input.Phase, Is.EqualTo(PlayerInput.Stage.Squatting));
            Assert.That(player.Seat, Is.Not.Null);
            player.SetPitch(55); input.RefreshAimPhase(); // looking down aims; a second C would poop
            Assert.That(input.Phase, Is.EqualTo(PlayerInput.Stage.Aiming));
            Assert.That(player.transform.position, Is.EqualTo(alignedPosition), "No anchor snap.");
            return toilet;
        }
        private void Score(float insideSeconds, float duration)
        {
            var delta = input.TargetCenter - input.CurrentLanding;
            if (input.Phase == PlayerInput.Stage.Urinating)
            {
                if (insideSeconds > 0) input.TickAim(insideSeconds, new Vector2(delta.x, delta.z));
                if (insideSeconds < duration) input.TickAim(duration - insideSeconds, new Vector2(5, 5));
                return;
            }
            // Squat: the result is decided where the stool lands at release — opening, rim, or past the bowl.
            var aim = new Vector2(delta.x, delta.z);
            input.TickAim(.01f, insideSeconds >= duration ? aim : insideSeconds > 0 ? aim + new Vector2(input.TargetRadius * 1.3f, 0) : new Vector2(5, 5));
            if (input.Phase == PlayerInput.Stage.Aiming || input.Phase == PlayerInput.Stage.Squatting) input.TryToilet();
        }
        [TestCase(5f, MessKind.None)] [TestCase(2f, MessKind.DirtyToilet)] [TestCase(0f, MessKind.Dropping)]
        public void AlignHoldAndSettleThreeAccuracyBands(float inside, MessKind expected)
        {
            var toilet = Align(); var before = player.transform.position;
            Score(inside, 5);
            Assert.That(input.Phase, Is.EqualTo(PlayerInput.Stage.None));
            Assert.That(player.GetComponent<Posture>().IsSquatting, Is.False);
            Assert.That(player.transform.position, Is.EqualTo(before)); Assert.That(toilet.IsOccupied, Is.False);
            Assert.That(needs.Urgency, Is.Zero); Assert.That(input.Unwiped, Is.True);
            if (expected == MessKind.None) Assert.That(world.Messes.Where(m => m != null), Is.Empty);
            else Assert.That(world.Messes.Where(m => m != null).Select(m => m.Kind), Is.EquivalentTo(new[] { expected }));
            if (expected == MessKind.DirtyToilet)
            {
                PlayerInput.ApplyResult(player, toilet, null, 1, before, PlayerInput.ToiletIndex(toilet));
                Assert.That(needs.Disgust, Is.EqualTo(10));
            }
        }
        [UnityTest] public IEnumerator ToiletingHudShowsPromptTargetAndUnwipedWarning()
        {
            var hud = Object.FindFirstObjectByType<UI.ToiletingHud>();
            Assert.That(hud, Is.Not.Null, "MatchHud carries the toileting HUD.");
            GameObject Find(string name) => hud.GetComponentsInChildren<Transform>(true).First(item => item.name == name).gameObject;
            yield return null;
            Assert.That(Find("ToiletingPanel").activeSelf, Is.False, "Nothing is shown before toileting.");
            Align();
            yield return null;
            Assert.That(Find("ToiletingPanel").activeSelf, Is.True);
            Assert.That(Find("PhaseLabel").GetComponent<UnityEngine.UI.Text>().text, Does.Contain("开拉"));
            Assert.That(Find("AccuracyLabel").activeSelf, Is.False, "Defecation is blind: no live accuracy (GLOSSARY 统一如厕过程).");
            Assert.That(Find("TargetOverlay").activeSelf, Is.False, "No target circle while holding; only the timed look-down marker.");
            Assert.That(Find("LandingMarker").activeSelf, Is.False);
            Score(5, 5);
            yield return null;
            Assert.That(Find("PhaseLabel").GetComponent<UnityEngine.UI.Text>().text, Does.Not.Contain("用力中"), "The toileting prompt hides when the toileting ends.");
            Assert.That(Find("PhaseLabel").GetComponent<UnityEngine.UI.Text>().text, Does.Contain("F  用手擦拭"), "Unwiped without paper, the F wipe prompt is offered.");
            Assert.That(Find("AccuracyLabel").activeSelf, Is.False);
            Assert.That(Find("TargetOverlay").activeSelf, Is.False);
            Assert.That(Find("UnwipedWarning").activeSelf, Is.True, "After defecating the player is warned to wipe.");
        }
        [Test] public void UrinalOccupancyHalvingAndPuddle()
        {
            Assert.That(Object.FindObjectsByType<Urinal>(FindObjectsSortMode.None).Length, Is.EqualTo(3));
            var urinal = Object.FindFirstObjectByType<Urinal>();
            Place(urinal.FrontPosition, Vector3.forward); needs.BeginRound(1);
            Assert.That(input.AcceptsWalking, Is.True, "WASD walks outside toileting (regression: only squatting could move).");
            Assert.That(input.TryUrinate(), Is.True); Assert.That(input.Phase, Is.EqualTo(PlayerInput.Stage.Urinating));
            Assert.That(input.AcceptsWalking, Is.False, "No walking while aiming the stream.");
            Assert.That(input.UrineFlowing, Is.False, "V only aims."); Assert.That(input.TryUrinate(), Is.True); Assert.That(input.UrineFlowing, Is.True, "A second V starts the stream.");
            var other = new GameObject("other").AddComponent<Movement>();
            try { other.transform.position = urinal.FrontPosition; Assert.That(urinal.Occupy(other), Is.False); }
            finally { Object.DestroyImmediate(other.gameObject); }
            Assert.That(player.GetComponent<Posture>().IsSquatting, Is.False);
            Score(0, 3);
            Assert.That(urinal.IsOccupied, Is.False); Assert.That(needs.Urgency, Is.EqualTo(20));
            Assert.That(world.Messes.Count(m => m != null && m.Kind == MessKind.Puddle), Is.EqualTo(1));
        }
        [Test] public void UnwipedCanPickupThenWipeThreeTimesAndConsumeRoll()
        {
            var toilet = Align(); Score(5, 5);
            var paper = Object.FindObjectsByType<PaperRoll>(FindObjectsSortMode.None)
                .First(roll => roll.gameObject.scene == world.gameObject.scene && roll.RemainingUses == NeedsRules.PaperRollUnits);
            Assert.That(paper.RemainingUses, Is.EqualTo(6));
            paper.transform.position = player.transform.position + player.transform.forward * .7f + Vector3.up * .6f; Physics.SyncTransforms();
            TestAim.AimAt(player, paper); input.RefreshFocus();
            var focusInfo = "focus " + (input.Focus?.Target != null ? input.Focus.Target.name : "none") + " posture " + player.GetComponent<Posture>().State + " seat " + (player.Seat != null) + " crawl " + player.IsCrawling + " aiming " + player.Aiming + " pitch " + player.Pitch.ToString("F1");
            Assert.That(input.TryInteract(), Is.True, focusInfo); Assert.That(input.Unwiped, Is.True); Assert.That(needs.Disgust, Is.Zero);
            Assert.That(input.HeldItem, Is.SameAs(paper), focusInfo);
            for (int i = 5; i >= 3; i--)
            {
                if (i != 5) PlayerInput.ApplyResult(player, toilet, null, 1, toilet.TargetCenter, PlayerInput.ToiletIndex(toilet));
                Assert.That(input.TryAction(), Is.True); Assert.That(input.Unwiped, Is.False);
                Assert.That(paper.RemainingUses, Is.EqualTo(i));
            }
            Assert.That(paper.gameObject.activeSelf, Is.True); Assert.That(input.HeldItem, Is.SameAs(paper));
        }
        [UnityTest] public IEnumerator UnwipedDoorAndWalkingOutChargeOnceEach()
        {
            var toilet = Align(); Score(5, 5); var stall = toilet.GetComponentInParent<StallDoor>();
            // Stand far enough inside to look at the door panel (pitch is clamped, so not from right at the hinge).
            Place(stall.DoorColliderPivot.position + stall.transform.forward * .6f, stall.transform.forward);
            TestAim.AimAt(player, stall); Assert.That(input.TryInteract(), Is.True, "E operates the door.");
            Assert.That(needs.Disgust, Is.Zero, "E on the door while unwiped no longer charges disgust (2026-11-24 key scheme)."); Assert.That(input.Unwiped, Is.True);
            Place(world.Spawns[0].position, Vector3.forward);
            yield return null; Assert.That(needs.Disgust, Is.EqualTo(15), "Walking out unwiped charges once."); Assert.That(input.Unwiped, Is.False);
            yield return null; Assert.That(needs.Disgust, Is.EqualTo(15));
        }

        [Test] public void BackflowDefecationBecomesOutsideMessWithoutPaper()
        {
            var toilet = Align();
            var pipe = toilet.ConnectedPipe;
            Assert.That(pipe, Is.Not.Null);
            toilet.SetBackflowShared(true);
            var before = pipe.Accumulation;
            var landing = toilet.TargetCenter + Vector3.forward;
            var beforeDroppingCount = world.Messes.Count(m => m != null && m.Kind == MessKind.Dropping);
            PlayerInput.ApplyResult(player, toilet, null, 1, landing, PlayerInput.ToiletIndex(toilet));
            Assert.That(needs.Unwiped, Is.False);
            Assert.That(needs.Disgust, Is.EqualTo(NeedsRules.OutsideStallDisgust));
            Assert.That(pipe.Accumulation, Is.EqualTo(before));
            var dropping = world.Messes.Where(m => m != null && m.Kind == MessKind.Dropping).ToArray();
            Assert.That(dropping, Has.Length.EqualTo(beforeDroppingCount + 1));
            Assert.That(dropping.Single().transform.position, Is.EqualTo(landing + Vector3.up * .11f));
        }

        [Test] public void PaperShortageKeepsUnwipedState()
        {
            var toilet = Align(); Score(5, 5);
            var paper = Object.FindObjectsByType<PaperRoll>(FindObjectsSortMode.None).First();
            paper.ApplyUses(2); needs.SetPaperRequired(3);
            paper.transform.position = player.transform.position + player.transform.forward * .7f + Vector3.up * .6f; Physics.SyncTransforms();
            TestAim.AimAt(player, paper); input.RefreshFocus(); Assert.That(input.TryInteract(), Is.True);
            Assert.That(input.TryAction(), Is.True);
            Assert.That(paper.RemainingUses, Is.Zero); Assert.That(input.Unwiped, Is.True); Assert.That(needs.PaperRequired, Is.EqualTo(1));
        }

        [Test] public void ThreeDefecationResultsSetPaperRequiredAndConsumeExactUnits()
        {
            var toilet = Object.FindFirstObjectByType<Toilet>();
            var paper = Object.FindObjectsByType<PaperRoll>(FindObjectsSortMode.None)
                .First(roll => roll.gameObject.scene == world.gameObject.scene && roll.RemainingUses == NeedsRules.PaperRollUnits);
            Assert.That(paper.RemainingUses, Is.EqualTo(6));
            paper.transform.position = player.transform.position;
            Assert.That(paper.Pickup(player), Is.True);
            var index = PlayerInput.ToiletIndex(toilet);
            PlayerInput.ApplyResult(player, toilet, null, 1f, toilet.TargetCenter, index);
            Assert.That(needs.PaperRequired, Is.EqualTo(1)); Assert.That(input.TryAction(), Is.True); Assert.That(paper.RemainingUses, Is.EqualTo(5));
            PlayerInput.ApplyResult(player, toilet, null, .5f, toilet.TargetCenter, index);
            Assert.That(needs.PaperRequired, Is.EqualTo(2)); Assert.That(input.TryAction(), Is.True); Assert.That(paper.RemainingUses, Is.EqualTo(3));
            PlayerInput.ApplyResult(player, toilet, null, 0f, toilet.TargetCenter + Vector3.forward, index);
            Assert.That(needs.PaperRequired, Is.EqualTo(3)); Assert.That(input.TryAction(), Is.True); Assert.That(paper.RemainingUses, Is.EqualTo(0));
        }

        [Test] public void HandWipeThenSinkClearsHandsDirty()
        {
            var sink = Object.FindFirstObjectByType<Sink>(); Assert.That(sink, Is.Not.Null);
            needs.MarkUnwiped(Object.FindFirstObjectByType<Toilet>().GetComponentInParent<StallDoor>()); needs.SetPaperRequired(1); needs.WipeByHand();
            Assert.That(needs.HandsDirty, Is.True);
            Place(sink.transform.position - sink.transform.forward * .6f, sink.transform.forward); TestAim.AimAt(player, sink); input.RefreshFocus();
            Assert.That(input.TryInteract(), Is.True); Assert.That(needs.HandsDirty, Is.False);
        }

        [Test] public void BlockedPipeFlushBackflowsAtThatToilet()
        {
            var toilet = Object.FindFirstObjectByType<Toilet>();
            var pipe = toilet.ConnectedPipe; Assert.That(pipe, Is.Not.Null);
            pipe.AddPaper(20); Assert.That(pipe.IsBlocked, Is.True);
            var button = toilet.GetComponentInChildren<ToiletFlushButton>(true); Assert.That(button, Is.Not.Null);
            Place(button.transform.position - button.transform.forward * .6f, button.transform.forward);
            TestAim.AimAt(player, button); input.RefreshFocus();
            Assert.That(input.TryInteract(), Is.True);
            Assert.That(toilet.IsBackflow, Is.True);
            var toiletIndex = PlayerInput.ToiletIndex(toilet);
            Assert.That(world.Messes.Count(m => m != null && m.Kind == MessKind.Backflow && m.ToiletIndex == toiletIndex), Is.EqualTo(1));
        }

        [Test] public void MopClearsBackflowAndToiletCanAddStoolAfterward()
        {
            var toilet = Object.FindFirstObjectByType<Toilet>(); var pipe = toilet.ConnectedPipe; Assert.That(pipe, Is.Not.Null);
            pipe.AddPaper(20); pipe.TriggerBackflow(toilet);
            var toiletIndex = PlayerInput.ToiletIndex(toilet);
            var mess = world.Messes.Single(m => m != null && m.Kind == MessKind.Backflow && m.ToiletIndex == toiletIndex);
            var box = Object.FindFirstObjectByType<Toolbox>(); Place(box.transform.position, Vector3.forward); Assert.That(box.Interact(player), Is.True);
            Place(mess.transform.position - Vector3.forward * .5f, Vector3.forward);
            Assert.That(input.BeginCleaning(mess), Is.True); input.ContinueCleaning(true, NeedsRules.CleaningSeconds);
            Assert.That(toilet.IsBackflow, Is.False); Assert.That(world.Messes.Count(m => m != null && m.Kind == MessKind.Backflow && m.ToiletIndex == toiletIndex), Is.Zero);
            var before = pipe.Accumulation;
            PlayerInput.ApplyResult(player, toilet, null, 1f, toilet.TargetCenter, toiletIndex);
            Assert.That(pipe.Accumulation, Is.EqualTo(before + PlumbingRules.StoolContribution));
            Assert.That(needs.PaperRequired, Is.EqualTo(1));
        }

        [Test] public void SeatedPlayerCanCloseAndLockDoorWhileFlushStaysOutOfFocus()
        {
            var toilet = Object.FindFirstObjectByType<Toilet>(); var stall = toilet.GetComponentInParent<StallDoor>();
            stall.ApplySharedState(StallDoorState.Open);
            Align();
            TestAim.AimAt(player, stall); input.RefreshFocus(); Assert.That(input.Focus, Is.SameAs(stall));
            Assert.That(input.TryInteract(), Is.True); Assert.That(stall.State, Is.EqualTo(StallDoorState.Closed));
            TestAim.AimAt(player, stall); input.RefreshFocus(); Assert.That(input.Focus, Is.SameAs(stall));
            Assert.That(input.TryInteract(), Is.True); Assert.That(stall.State, Is.EqualTo(StallDoorState.Locked));
        }
        [Test] public void ToolboxCapacityThrowPickupAndReturn()
        {
            var box = Object.FindFirstObjectByType<Toolbox>(); Place(box.transform.position + Vector3.back * .6f, Vector3.forward);
            Assert.That(StallDoor.Containing(player), Is.Null, "Toolbox must be in the public area.");
            Assert.That(Object.FindObjectsByType<Mop>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            InteractionRegistry.Unregister(box); // Selection must still work if scene registration is missing.
            TestAim.AimAt(player, box); Assert.That(input.TryInteract(), Is.True); Assert.That(input.HeldItem, Is.SameAs(box.Mop));
            Assert.That(box.Prompt(new InteractionContext(player, 0, false, null)), Is.EqualTo("E  放回拖把"));
            var paper = Object.FindFirstObjectByType<PaperRoll>(); paper.transform.position = player.transform.position;
            Assert.That(paper.Pickup(player), Is.False);
            Assert.That(box.Mop.Throw(player, Vector3.forward), Is.True);
            box.Mop.ApplySharedRest(player.transform.position, Quaternion.identity);
            paper.transform.position += Vector3.right;
            TestAim.LookAtNearest(input); Assert.That(input.TryInteract(), Is.True); Assert.That(input.HeldItem, Is.SameAs(box.Mop), "Nearest dropped item wins.");
            TestAim.LookAtNearest(input); Assert.That(input.TryInteract(), Is.True); Assert.That(box.Mop.Stored, Is.True); Assert.That(input.HeldItem, Is.Null);
        }
        [Test] public void CleaningRequiresContinuousHoldAndRange()
        {
            var box = Object.FindFirstObjectByType<Toolbox>(); Place(box.transform.position, Vector3.forward); box.Interact(player);
            world.Drop(player.transform.position + Vector3.forward * .5f); var mess = world.Messes.Last();
            Assert.That(input.BeginCleaning(mess), Is.True); input.ContinueCleaning(true, 2); input.ContinueCleaning(false, 1);
            Assert.That(world.DroppingCount, Is.EqualTo(1)); Assert.That(input.CleaningProgress, Is.Zero);
            input.BeginCleaning(mess); input.ContinueCleaning(true, 2); Place(player.transform.position + Vector3.right * 3, Vector3.forward); input.ContinueCleaning(true, 1);
            Assert.That(world.DroppingCount, Is.EqualTo(1)); Assert.That(input.CleaningProgress, Is.Zero);
            Place(mess.transform.position - Vector3.forward * .5f, Vector3.forward);
            input.BeginCleaning(mess); input.ContinueCleaning(true, 3);
            Assert.That(world.DroppingCount, Is.Zero); Assert.That(needs.Composure, Is.EqualTo(NeedsRules.ComposureMax - NeedsRules.CleaningDisgust).Within(.001f));
        }
        [UnityTest] public IEnumerator PuddleAddsDisgustOnlyNearby()
        {
            world.AddMess(MessKind.Puddle, player.transform.position);
            player.transform.rotation = Quaternion.LookRotation(Vector3.back);
            float before = needs.Composure;
            yield return new WaitForSeconds(1);
            Assert.That(before - needs.Composure, Is.EqualTo(NeedsRules.PuddleDisgustPerSecond).Within(.02f));
            Place(player.transform.position + Vector3.right * 3, Vector3.forward); before = needs.Composure;
            yield return new WaitForSeconds(.3f); Assert.That(needs.Composure, Is.GreaterThanOrEqualTo(before), "Outside the puddle there is no puddle deduction.");
        }
        [UnityTest] public IEnumerator HostOutsidePeeIsUrineAndASecondVDuringTheGrantStartsTheStream()
        {
            // Regression: online V in the open used the squat request, so the host settled it as a stool on the floor.
            var session = Object.FindFirstObjectByType<Session>(); Assert.That(session.StartDirect(true), Is.True);
            float deadline = Time.time + 5;
            while (session.Manager.LocalClient.PlayerObject == null && Time.time < deadline) yield return null;
            player = session.Manager.LocalClient.PlayerObject.GetComponent<Movement>();
            input = player.GetComponent<PlayerInput>(); input.enabled = false;
            needs = player.GetComponent<PlayerNeeds>(); needs.BeginRound(1); needs.SetVersusState(80, 80);
            Assert.That(StallDoor.Containing(player), Is.Null, "The host spawns in the open.");
            Assert.That(input.TryUrinate(), Is.True, "First V asks the host.");
            Assert.That(input.TryUrinate(), Is.True, "Second V before the grant is remembered.");
            deadline = Time.time + 2;
            while (input.Phase != PlayerInput.Stage.Urinating && Time.time < deadline) yield return null;
            Assert.That(input.Phase, Is.EqualTo(PlayerInput.Stage.Urinating));
            Assert.That(input.UrineFlowing, Is.True, "The remembered second V starts the stream on grant.");
            yield return new WaitForSeconds(NeedsRules.UrinatingSeconds);
            input.TickAim(NeedsRules.UrinatingSeconds, Vector2.zero);
            deadline = Time.time + 2;
            while (needs.Bladder > 60 && Time.time < deadline) yield return null;
            Assert.That(needs.Bladder, Is.LessThan(60), "Settled as urine (outside versus a pee halves the urge).");
            Assert.That(needs.Bowel, Is.GreaterThan(50), "The bowel is untouched.");
            bool stool = false; foreach (var m in Facilities.Current.SharedMesses) stool |= m.Kind == MessKind.Dropping || m.Kind == MessKind.LooseStool;
            Assert.That(stool, Is.False, "No stool on the floor.");
        }
        [UnityTest] public IEnumerator HostValidatesUrinalResultBeforeApplyingIt()
        {
            var session = Object.FindFirstObjectByType<Session>(); Assert.That(session.StartDirect(true), Is.True);
            float deadline = Time.time + 5;
            while (session.Manager.LocalClient.PlayerObject == null && Time.time < deadline) yield return null;
            player = session.Manager.LocalClient.PlayerObject.GetComponent<Movement>();
            input = player.GetComponent<PlayerInput>(); input.enabled = false;
            needs = player.GetComponent<PlayerNeeds>(); needs.BeginRound(1);
            var sync = player.GetComponent<DoorSync>(); var urinal = Object.FindFirstObjectByType<Urinal>();
            Place(urinal.FrontPosition, Vector3.forward);
            Assert.That(input.TryUrinate(), Is.True); yield return null;
            Assert.That(urinal.Occupant, Is.SameAs(player));
            float initial = needs.Urgency;
            sync.GetComponent<ToiletingSync>().ReportResult(0, player.transform.position); yield return null;
            Assert.That(needs.Urgency, Is.EqualTo(initial).Within(1.5f), "Early completion is rejected while aiming urgency continues to tick.");
            yield return new WaitForSeconds(NeedsRules.UrinatingSeconds);
            sync.GetComponent<ToiletingSync>().ReportResult(float.NaN, player.transform.position); yield return null;
            Assert.That(needs.Urgency, Is.EqualTo(initial).Within(10f), "Non-finite accuracy is rejected.");
            sync.GetComponent<ToiletingSync>().ReportResult(0, player.transform.position + Vector3.right * 50); yield return null;
            Assert.That(needs.Urgency, Is.EqualTo(initial).Within(10f), "Remote result position is rejected.");
            Assert.That(input.TryUrinate(), Is.True, "A second V starts the stream.");
            player.LookAt(player.transform.position + player.transform.right * 2f); input.TickAim(3, Vector2.zero); // looking away misses yield return null;
            Assert.That(urinal.IsOccupied, Is.False);
            Assert.That(needs.Urgency, Is.LessThan(initial), "Urination relieves the current urgency after aim-time growth.");
            Assert.That(Facilities.Current.SharedMesses.Count, Is.EqualTo(1));
            Assert.That(Facilities.Current.SharedMesses[0].Kind, Is.EqualTo(MessKind.Puddle));
            float after = needs.Urgency; sync.GetComponent<ToiletingSync>().ReportResult(0, player.transform.position); yield return null;
            Assert.That(needs.Urgency, Is.GreaterThanOrEqualTo(after), "A repeated completion cannot halve twice.");
        }
        [UnityTest] public IEnumerator HostUrinationOnToiletUsesUrineSettlement()
        {
            var session = Object.FindFirstObjectByType<Session>(); Assert.That(session.StartDirect(true), Is.True);
            float deadline = Time.time + 5;
            while (session.Manager.LocalClient.PlayerObject == null && Time.time < deadline) yield return null;
            player = session.Manager.LocalClient.PlayerObject.GetComponent<Movement>(); input = player.GetComponent<PlayerInput>(); input.enabled = false;
            needs = player.GetComponent<PlayerNeeds>(); needs.BeginRound(1);
            var toilet = Object.FindFirstObjectByType<Toilet>(); var stall = toilet.GetComponentInParent<StallDoor>();
            stall.ApplySharedState(StallDoorState.Open);
            Place(toilet.Anchor.position - toilet.Anchor.forward * .2f, toilet.Anchor.forward);
            Assert.That(input.TryUrinate(), Is.True); Assert.That(input.TryUrinate(), Is.True); yield return new WaitForSeconds(NeedsRules.UrinatingSeconds + .1f);
            Assert.That(input.Phase, Is.EqualTo(PlayerInput.Stage.Urinating));
            input.TickAim(NeedsRules.UrinatingSeconds, Vector2.zero); yield return null;
            Assert.That(toilet.IsOccupied, Is.False);
            Assert.That(needs.Bowel, Is.EqualTo(0));
        }
        [UnityTest] public IEnumerator HostPublishesMopMessAndCleaning()
        {
            var session = Object.FindFirstObjectByType<Session>(); Assert.That(session.StartDirect(true), Is.True);
            float deadline = Time.time + 5;
            while (session.Manager.LocalClient.PlayerObject == null && Time.time < deadline) yield return null;
            player = session.Manager.LocalClient.PlayerObject.GetComponent<Movement>();
            input = player.GetComponent<PlayerInput>(); input.enabled = false; needs = player.GetComponent<PlayerNeeds>(); needs.BeginRound(0); needs.VisionSuppressedForTests = true;
            var sync = player.GetComponent<DoorSync>(); var box = Object.FindFirstObjectByType<Toolbox>();
            Place(box.transform.position, Vector3.forward); Assert.That(sync.RequestToolbox(box), Is.True);
            yield return null; Assert.That(Enumerable.Range(0, Facilities.Current.SharedItems.Count).Any(i => Facilities.Current.SharedItems[i].Mode == ItemSnapshot.Carried), Is.True);
            Facilities.Current.AddMess(MessKind.Dropping, player.transform.position + Vector3.forward * .5f);
            yield return null; Assert.That(world.DroppingCount, Is.EqualTo(1));
            var mess = world.Messes.Last(); input.BeginCleaning(mess);
            float end = Time.time + 3.4f;
            while (Time.time < end) { input.ContinueCleaning(true, Time.deltaTime); yield return null; }
            Assert.That(Facilities.Current.SharedMesses[mess.Index].Kind, Is.EqualTo(MessKind.None));
            Assert.That(world.DroppingCount, Is.Zero); Assert.That(needs.Composure, Is.EqualTo(NeedsRules.ComposureMax - NeedsRules.CleaningDisgust).Within(.001f));
            Assert.That(sync.RequestToolbox(box), Is.True); yield return null;
            Assert.That(Enumerable.Range(0, Facilities.Current.SharedItems.Count).Any(i => Facilities.Current.SharedItems[i].Mode == ItemSnapshot.Stored), Is.True);
        }

        [UnityTest] public IEnumerator HostPublishesAndAppliesPipeAccumulation()
        {
            var session = Object.FindFirstObjectByType<Session>(); Assert.That(session.StartDirect(true), Is.True);
            float deadline = Time.time + 5;
            while (session.Manager.LocalClient.PlayerObject == null && Time.time < deadline) yield return null;
            var pipe = Object.FindFirstObjectByType<Pipe>(); Assert.That(pipe, Is.Not.Null);
            pipe.AddPaper(7); var expected = pipe.Accumulation;
            Facilities.Current.PublishShared(); yield return null;
            Assert.That(Facilities.Current.TryGetShared(pipe, 0, out var entry), Is.True);
            Assert.That(entry.State, Is.EqualTo(expected));
            var replica = new GameObject("Pipe shared replica").AddComponent<Pipe>();
            replica.ApplyShared(0, new SharedFacilityValue(entry.State));
            Assert.That(replica.Accumulation, Is.EqualTo(expected));
            Object.Destroy(replica.gameObject);
        }
    }
}
