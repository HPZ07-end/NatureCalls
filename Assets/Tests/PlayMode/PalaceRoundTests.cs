#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Network;
using NatureCalls.Player;
using NatureCalls.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using PlayerInput=NatureCalls.Input.PlayerInput;

namespace NatureCalls.Tests
{
    public sealed class PalaceRoundTests
    {
        private PalaceRound round;private Playground world;private Movement player;
        [UnitySetUp]
        public IEnumerator Load()
        {
            Match.End();yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Palace.unity",new LoadSceneParameters(LoadSceneMode.Single));yield return null;
            round=PalaceRound.Current;world=Object.FindFirstObjectByType<Playground>();player=world.OfflinePlayer;player.GetComponent<PlayerInput>().enabled=false;
            Directory.CreateDirectory("Artifacts/PalaceRuntime");
        }
        [UnityTearDown]
        public IEnumerator Unload()
        {
            Match.End();var scene=SceneManager.GetSceneByPath("Assets/Scenes/Palace.unity");if(!scene.isLoaded)yield break;
            if(SceneManager.sceneCount==1)SceneManager.CreateScene("Runtime test cleanup");yield return SceneManager.UnloadSceneAsync(scene);
        }
        private void Place(Vector3 feet,Vector3 look)
        {
            var controller=player.GetComponent<CharacterController>();controller.enabled=false;player.transform.position=feet;player.LookAt(look);controller.enabled=true;Physics.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator PalaceFirstPersonArmsFollowEachCharacterRig()
        {
            var appearance = player.GetComponent<PlayerAppearance>();
            foreach (var type in new[] { PlayerBodyType.Swift, PlayerBodyType.Balanced, PlayerBodyType.Tall })
            {
                appearance.SetBodyType(type);
                yield return null;
                yield return null;
                var arms = appearance.PalaceArms as SkinnedMeshRenderer;
                Assert.That(arms, Is.Not.Null, type.ToString());
                Assert.That(arms.transform.IsChildOf(appearance.ActiveAnimator.transform), Is.True, type.ToString());
                Assert.That(Enumerable.Range(0, arms.sharedMesh.subMeshCount).Any(i => arms.sharedMesh.GetIndexCount(i) > 0), Is.True);
                Assert.That(world.Camera.Output.cullingMask & (1 << arms.gameObject.layer), Is.Not.Zero);
            }
        }

        [UnityTest]
        public IEnumerator PalaceKeyboardAndMouseUseStepsAndSeparateDragFromGrab()
        {
            var input = player.GetComponent<PlayerInput>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var settings = InputSystem.settings;
            var background = settings.backgroundBehavior;
            var editorInput = settings.editorInputBehaviorInPlayMode;
            var updateMode = settings.updateMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            keyboard.MakeCurrent();
            mouse.MakeCurrent();
            input.CaptureMouse = false;
            input.enabled = true;
            GameObject rail = null;
            GameObject doorRoot = null;
            void SendKeys(params Key[] keys)
            {
                InputSystem.Update();
                InputState.Change(keyboard, new KeyboardState(keys));
                keyboard.MakeCurrent();
            }
            void SendMouse(MouseState state)
            {
                InputSystem.Update();
                InputState.Change(mouse, state);
                mouse.MakeCurrent();
            }
            try
            {
                yield return null;
                var origin = player.transform.position;
                var needs = player.GetComponent<PlayerNeeds>();
                var bladder = needs.Bladder;
                var bowel = needs.Bowel;
                SendKeys(Key.W, Key.Space, Key.LeftShift);
                yield return null;
                yield return null;
                Assert.That(keyboard.spaceKey.isPressed && keyboard.leftShiftKey.isPressed, Is.True, "Virtual device received the keys.");
                Assert.That(input.HoldingUrine && input.HoldingBowel, Is.True,
                    $"Palace={input.PalaceTrial} controlled={player.Controlled} space={input.HoldingUrine} shift={input.HoldingBowel}");
                Assert.That((player.transform.position - origin).sqrMagnitude, Is.LessThan(.005f));
                Assert.That(player.Airborne, Is.False);
                Assert.That(needs.Bladder, Is.EqualTo(bladder).Within(.05f));
                Assert.That(needs.Bowel, Is.EqualTo(bowel).Within(.05f));

                SendKeys(Key.A, Key.Space, Key.LeftShift);
                yield return new WaitForSeconds(.06f);
                SendKeys();
                yield return new WaitForSeconds(.07f);
                var afterLeft = player.transform.position;
                Assert.That(Vector3.Dot(afterLeft - origin, player.transform.forward), Is.GreaterThan(.04f));
                SendKeys(Key.A);
                yield return new WaitForSeconds(.09f);
                SendKeys();
                yield return null;
                Assert.That((player.transform.position - afterLeft).sqrMagnitude, Is.LessThan(.005f));
                SendKeys(Key.D);
                yield return new WaitForSeconds(.2f);
                SendKeys();
                yield return null;
                float shortStep = Vector3.Dot(afterLeft - origin, player.transform.forward);
                float longStep = Vector3.Dot(player.transform.position - afterLeft, player.transform.forward);
                Assert.That(longStep, Is.GreaterThan(shortStep + .1f));
                Assert.That(input.HoldingUrine || input.HoldingBowel, Is.False);
                SendKeys(Key.S, Key.C, Key.V, Key.E, Key.F, Key.R);
                yield return null;
                Assert.That(player.GetComponent<Posture>().IsSquatting, Is.True);
                Assert.That(input.Phase, Is.EqualTo(PlayerInput.Stage.None));
                SendKeys();
                yield return null;
                Assert.That(player.GetComponent<Posture>().State, Is.EqualTo(PostureState.Standing));
                Assert.That(needs.Bladder, Is.GreaterThan(bladder));
                Assert.That(needs.Bowel, Is.GreaterThan(bowel));

                var appearance = player.GetComponent<PlayerAppearance>();
                Place(new Vector3(0, 1.84f, 12f), new Vector3(0, 2.4f, 15f));
                yield return new WaitForSeconds(.2f);
                Assert.That(appearance.PalaceArms, Is.Not.Null, "The controlled rig exposes its own skinned arms.");
                Assert.That(world.Camera.Output.cullingMask & (1 << appearance.PalaceArms.gameObject.layer), Is.Not.Zero);
                input.TryGetPalaceHand(false, out var restRight, out _, out _);
                SendMouse(new MouseState().WithButton(MouseButton.Right));
                yield return null;
                SendMouse(new MouseState { delta = new Vector2(22f, 72f) }.WithButton(MouseButton.Right));
                yield return null;
                input.TryGetPalaceHand(false, out var lifted, out _, out _);
                Assert.That(lifted.y, Is.GreaterThan(restRight.y + .12f));
                Assert.That(Vector3.Dot(lifted - restRight, player.transform.right), Is.GreaterThan(.035f));
                SendMouse(new MouseState { delta = new Vector2(-18f, -32f) }.WithButton(MouseButton.Right));
                yield return null;
                input.TryGetPalaceHand(false, out var lowered, out _, out _);
                Assert.That(lowered.y, Is.LessThan(lifted.y - .04f));
                Assert.That(Vector3.Dot(lowered - lifted, player.transform.forward), Is.LessThan(-.025f));
                SendMouse(new MouseState { delta = new Vector2(-240f, 166f) }.WithButton(MouseButton.Right));
                yield return null;
                input.TryGetPalaceHand(false, out var reachedAcross, out _, out _);
                Assert.That(Vector3.Dot(reachedAcross - player.transform.position, player.transform.right), Is.GreaterThan(.06f));
                yield return null;
                Capture("first-person-hand");
                SendMouse(new MouseState());
                yield return new WaitForSeconds(.55f);
                input.TryGetPalaceHand(false, out var afterFall, out _, out _);
                Assert.That(afterFall.y, Is.EqualTo(restRight.y).Within(.06f));
                Assert.That(Vector3.Dot(afterFall - player.transform.position, player.transform.right), Is.GreaterThan(.065f));

                SendMouse(new MouseState().WithButton(MouseButton.Right));
                yield return null;
                SendMouse(new MouseState { delta = new Vector2(0, 125f) }.WithButton(MouseButton.Right));
                yield return null;
                input.TryGetPalaceHand(false, out var doorContact, out _, out _);
                SendMouse(new MouseState());
                yield return new WaitForSeconds(.55f);
                doorRoot = new GameObject("Door touch fixture");
                doorRoot.SetActive(false);
                doorRoot.transform.SetPositionAndRotation(
                    doorContact + player.transform.forward * .055f, player.transform.rotation);
                var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                panel.transform.SetParent(doorRoot.transform, false);
                panel.transform.localScale = new Vector3(.35f, .4f, .10f);
                var door = doorRoot.AddComponent<Door>();
                door.Leaf = panel.transform;
                door.Panel = panel.GetComponent<BoxCollider>();
                doorRoot.SetActive(true);
                Physics.SyncTransforms();
                SendKeys(Key.E);
                yield return null;
                Assert.That(door.IsOpen, Is.False);
                SendKeys();
                SendMouse(new MouseState().WithButton(MouseButton.Right));
                yield return null;
                SendMouse(new MouseState { delta = new Vector2(0, 125f) }.WithButton(MouseButton.Right));
                yield return null;
                Assert.That(door.IsOpen, Is.True, "Dragging a hand onto the door operates it before release.");
                SendMouse(new MouseState());
                yield return new WaitForSeconds(.36f);
                Assert.That(Quaternion.Angle(door.Leaf.localRotation, Quaternion.Euler(0, door.OpenAngle, 0)), Is.LessThan(1f));
                Object.Destroy(doorRoot);
                yield return new WaitForSeconds(.55f);

                var roll = Object.FindFirstObjectByType<PaperRoll>();
                Assert.That(roll, Is.Not.Null);
                var forward = player.transform.forward;
                SendMouse(new MouseState().WithButton(MouseButton.Right));
                yield return null;
                SendMouse(new MouseState { delta = new Vector2(0, 100f) }.WithButton(MouseButton.Right));
                yield return null;
                input.TryGetPalaceHand(false, out var paperContact, out _, out _);
                SendMouse(new MouseState());
                yield return new WaitForSeconds(.55f);
                var paperPosition = paperContact + forward * .045f;
                float pitch = player.Pitch;
                roll.ApplySharedRest(paperPosition, Quaternion.identity);
                rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rail.name = "Handrail";
                input.TryGetPalaceHand(true, out var left, out _, out _);
                rail.transform.position = left;
                rail.transform.localScale = Vector3.one * .08f;
                rail.GetComponent<Collider>().isTrigger = true;
                Physics.SyncTransforms();
                SendMouse(new MouseState().WithButton(MouseButton.Left));
                yield return null;
                SendMouse(new MouseState());
                yield return null;
                Assert.That(input.TryGetPalaceHand(true, out _, out _, out var braced) && braced, Is.True);
                SendMouse(new MouseState().WithButton(MouseButton.Right));
                yield return null;
                SendMouse(new MouseState { delta = new Vector2(0, 100f) }.WithButton(MouseButton.Right));
                yield return null;
                input.TryGetPalaceHand(false, out var paperHand, out _, out _);
                Assert.That(roll.PickedUpBy, Is.EqualTo(player),
                    $"The hand picks up on contact during the drag, at {paperHand}. Paper was set at {paperPosition}.");
                SendMouse(new MouseState());
                yield return null;
                Assert.That(player.Pitch, Is.EqualTo(pitch).Within(.1f));
                Assert.That(input.TryGetPalaceHand(false, out _, out _, out var gripping) && gripping, Is.True);
                Assert.That(roll.PickedUpBy, Is.EqualTo(player));

                SendMouse(new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
                yield return null;
                SendMouse(new MouseState { delta = new Vector2(0, -80f) }.WithButton(MouseButton.Left).WithButton(MouseButton.Right));
                yield return null;
                Assert.That(appearance.PalacePantsLowered, Is.True);
                SendMouse(new MouseState());
                yield return null;
                Assert.That(roll.PickedUpBy, Is.EqualTo(player), "The two-button gesture does not release held items.");
                Assert.That(appearance.Body.Find("Left lowered trouser leg"), Is.Not.Null);

                needs.MarkUnwiped(null);
                needs.SetPaperRequired(1);
                int paperBefore = roll.RemainingUses;
                SendMouse(new MouseState().WithButton(MouseButton.Right));
                yield return null;
                SendMouse(new MouseState { delta = new Vector2(0, -100f) }.WithButton(MouseButton.Right));
                yield return null;
                SendMouse(new MouseState { delta = new Vector2(-55f, 0) }.WithButton(MouseButton.Right));
                yield return null;
                SendMouse(new MouseState());
                yield return null;
                Assert.That(needs.Unwiped, Is.False);
                Assert.That(roll.RemainingUses, Is.EqualTo(paperBefore - 1));
                Assert.That(roll.PickedUpBy, Is.EqualTo(player));
                Assert.That(input.TryGetPalaceHand(true, out _, out _, out braced) && braced, Is.True);

                SendMouse(new MouseState().WithButton(MouseButton.Right));
                yield return null;
                SendMouse(new MouseState { delta = new Vector2(0, -58f) }.WithButton(MouseButton.Right));
                yield return null;
                SendMouse(new MouseState { delta = new Vector2(0, 85f) }.WithButton(MouseButton.Right));
                yield return null;
                SendMouse(new MouseState());
                yield return null;
                Assert.That(roll.IsPickedUp, Is.False, "Releasing at the end of a forward flick throws the paper.");
                var velocity = roll.GetComponent<Rigidbody>().linearVelocity;
                Assert.That(Vector3.Dot(velocity, forward), Is.GreaterThan(1f));
            }
            finally
            {
                input.enabled = false;
                if (rail != null) Object.Destroy(rail);
                if (doorRoot != null) Object.Destroy(doorRoot);
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = editorInput;
                settings.updateMode = updateMode;
            }
        }

        [UnityTest]
        public IEnumerator TenMinutesRandomInitialFaultsAndNoLegacyEvents()
        {
            Assert.That(round.Phase,Is.EqualTo(PalaceRoundPhase.Playing));Assert.That(round.Remaining,Is.InRange(598,600));
            Assert.That(Match.Mode,Is.EqualTo(MatchMode.Offline));Assert.That(Match.OfflineRemaining,Is.InRange(598,600));
            Assert.That(round.PlannedVisits,Is.GreaterThan(10));
            float lastEnd=0;
            for(int i=0;i<round.PlannedVisits;i++)
            {
                Assert.That(round.ObserverStarts[i]-lastEnd,Is.InRange(25,40));
                Assert.That(round.ObserverDurations[i],Is.InRange(6,10));
                lastEnd=round.ObserverStarts[i]+round.ObserverDurations[i];
            }
            Assert.That(round.ObserverStarts.Distinct().Count(),Is.EqualTo(round.PlannedVisits));
            Assert.That(MatchContext.Versus, Is.False);
            var bodyHud = Object.FindFirstObjectByType<VersusHud>();
            Assert.That(bodyHud, Is.Not.Null);
            Assert.That(bodyHud.GetComponentInChildren<IntestineGauge>(), Is.Not.Null);
            Assert.That(bodyHud.transform.Find("Timer"), Is.Null, "Palace only reuses the body gauges.");
            var bladderFill = bodyHud.transform.Find("Body/Bladder/Urine").GetComponent<UnityEngine.UI.Image>();
            var previousFill = bladderFill.fillAmount;
            player.GetComponent<PlayerNeeds>().SetVersusState(85, 55);
            yield return null;
            yield return null;
            Assert.That(bladderFill.fillAmount, Is.GreaterThan(previousFill));
            Assert.That(Object.FindObjectsByType<RepairPoint>(FindObjectsSortMode.None).All(p=>p.State==RepairState.Normal),Is.True);
            round.Advance(570);yield return null;
            Assert.That(Object.FindObjectsByType<RepairPoint>(FindObjectsSortMode.None).All(p=>p.State==RepairState.Broken),Is.True);
            Assert.That(round.VisitsStarted,Is.EqualTo(round.ObserverStarts.Count(t=>t<=round.Elapsed)));Assert.That(round.Phase,Is.EqualTo(PalaceRoundPhase.Playing));
            Assert.That(MatchDirector.EventSerial,Is.Zero,"Old random events are not part of Palace.");
            Assert.That(round.Collapse,Is.Zero,"A maintenance fault is not a player-created mess.");
            var view=Object.FindFirstObjectByType<PalaceRoundView>();Assert.That(view.PlayerMarkers,Is.EqualTo(1));Assert.That(view.FaultMarkers,Is.GreaterThan(0));Capture("map-faults");
            round.Advance(40);yield return null;
            Assert.That(round.Elapsed,Is.EqualTo(600));Assert.That(round.Phase,Is.EqualTo(PalaceRoundPhase.Succeeded));Assert.That(view.ResultVisible,Is.True);Capture("success");
        }
        [UnityTest]
        public IEnumerator RepairedFixturesFailFromCountAndFrequencyInsteadOfAnotherTimer()
        {
            var point=Object.FindObjectsByType<RepairPoint>(FindObjectsSortMode.None).First(p=>p.AffectedSink!=null);
            Assert.That(point.Break(),Is.True);var wrench=Object.FindFirstObjectByType<Wrench>();wrench.Take(player);
            var feet=point.AffectedSink.transform.position+point.AffectedSink.transform.forward*.85f;feet.y=1.84f;Place(feet,point.AimPoint);
            Assert.That(point.Perform(new InteractionContext(player,0,false,null)),Is.True);point.Advance(point.Config.Duration);
            Assert.That(point.State,Is.EqualTo(RepairState.Normal));round.Advance(570);
            Assert.That(point.State,Is.EqualTo(RepairState.Normal),"An idle repaired object is not given another random fault.");
            var tap=Object.FindObjectsByType<FixtureSwitch>(FindObjectsSortMode.None).Single(s=>s.Repair==point && s.Sink!=null);
            int count=0;while(point.State==RepairState.Normal && count++<20)Assert.That(tap.Perform(new InteractionContext(player,0,false,null)),Is.True);
            Assert.That(point.State,Is.EqualTo(RepairState.Broken));Assert.That(count,Is.LessThanOrEqualTo(round.WearLimit));yield return null;
        }
        [UnityTest]
        public IEnumerator GiantEyeFadesInMovementRaisesSuspicionAndFailureStopsActions()
        {
            round.Advance(round.ObserverStarts[0]+1-round.Elapsed);Assert.That(round.EyeAlpha,Is.InRange(.1f,.9f));
            round.Advance(1);Assert.That(round.EyeAlpha,Is.EqualTo(1));Assert.That(round.Suspicion,Is.Zero);
            player.Look(new Vector2(80,0));round.Advance(.1f);Assert.That(round.Suspicion,Is.Zero,"Looking without travelling does not raise suspicion.");
            var eye=round.transform.Cast<Transform>().First(t=>t.name=="Observer eye");
            Place(new Vector3(eye.position.x,.04f,eye.position.z-2),eye.position);yield return null;yield return null;Capture("observer-eye");
            float before=round.Suspicion;player.Move(Vector2.up,.05f);round.Advance(.05f);Assert.That(round.Suspicion,Is.GreaterThan(before),"Actual XZ movement is observed by the authoritative round.");
            round.RecordTravel(.5f);Assert.That(round.Suspicion,Is.GreaterThan(0));round.RecordTravel(1000);yield return null;
            Assert.That(round.Phase,Is.EqualTo(PalaceRoundPhase.Failed));Assert.That(round.FailureReason,Is.EqualTo(1));
            Assert.That(Object.FindFirstObjectByType<PalaceRoundView>().ResultVisible,Is.True);Assert.That(player.GetComponent<PlayerInput>().TryInteract(),Is.False);Capture("suspicion-failure");
        }
        [UnityTest]
        public IEnumerator PlayerMessRaisesCollapseAndClientsCannotSimulateTheRound()
        {
            world.AddMess(Core.MessKind.Puddle,player.transform.position,-1,player);Assert.That(round.Collapse,Is.GreaterThan(0));
            float clock=round.Elapsed,collapse=round.Collapse;round.SetAuthority(false);round.RecordMess();round.RecordTravel(1000);round.Advance(1000);
            Assert.That(round.Elapsed,Is.EqualTo(clock));Assert.That(round.Collapse,Is.EqualTo(collapse));
            round.ApplyShared(2,new SharedFacilityValue(1234));Assert.That(round.Suspicion,Is.EqualTo(12.34f).Within(.001f));
            round.SetAuthority(true);for(int i=0;i<30;i++)round.RecordMess();yield return null;
            Assert.That(round.Collapse,Is.EqualTo(100));Assert.That(round.Phase,Is.EqualTo(PalaceRoundPhase.Failed));Assert.That(round.FailureReason,Is.EqualTo(2));Capture("collapse-failure");
        }
        private void Capture(string name)
        {
            Canvas.ForceUpdateCanvases();var target=RenderTexture.GetTemporary(1280,720,24);var camera=world.Camera.Output;var previous=camera.targetTexture;var active=RenderTexture.active;
            camera.targetTexture=target;camera.Render();RenderTexture.active=target;var image=new Texture2D(1280,720,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes("Artifacts/PalaceRuntime/"+name+".png",image.EncodeToPNG());
            camera.targetTexture=previous;RenderTexture.active=active;RenderTexture.ReleaseTemporary(target);Object.Destroy(image);
        }
    }
}
#endif
