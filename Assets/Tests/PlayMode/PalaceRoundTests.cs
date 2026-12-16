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
                var arms = appearance.Arms as SkinnedMeshRenderer;
                Assert.That(arms, Is.Not.Null, type.ToString());
                Assert.That(arms.transform.IsChildOf(appearance.ActiveAnimator.transform), Is.True, type.ToString());
                Assert.That(Enumerable.Range(0, arms.sharedMesh.subMeshCount).Any(i => arms.sharedMesh.GetIndexCount(i) > 0), Is.True);
                Assert.That(world.Camera.Output.cullingMask & (1 << arms.gameObject.layer), Is.Not.Zero);
            }
        }

        private static IEnumerator WaitForOverview(float seconds)
        {
            // Match the bounded real-time step used for camera damping.
            while (seconds > 0)
            {
                yield return null;
                seconds -= Mathf.Min(Time.unscaledDeltaTime, .05f);
            }
        }

        [UnityTest]
        public IEnumerator PalaceLookDownKeepsHeadingAndSettlesWithoutCameraSway()
        {
            var rig = world.Camera;
            Place(new Vector3(0, 1.84f, 12), new Vector3(0, 3.49f, 20));
            player.SetPitch(0);
            yield return new WaitForSeconds(.3f);
            var steadyEye = rig.Eye.position;
            yield return new WaitForSeconds(.15f);
            Assert.That(Vector3.Distance(steadyEye, rig.Eye.position), Is.LessThan(.001f));
            var previous = rig.Eye.position;
            var previousRotation = rig.Eye.rotation;
            for (int i = 0; i <= 75; i++)
            {
                player.SetPitch(i);
                player.transform.Rotate(Vector3.up, .4f);
                yield return null;
                var eyeForward = Vector3.ProjectOnPlane(rig.Eye.forward, Vector3.up).normalized;
                Assert.That(Vector3.Dot(eyeForward, player.transform.forward), Is.GreaterThan(.999f), "Looking down must keep the player's horizontal heading.");
                Assert.That(Mathf.Abs(Vector3.Dot(rig.Eye.right, Vector3.up)), Is.LessThan(.001f), "The horizon stays level.");
                Assert.That(Vector3.Distance(previous, rig.Eye.position), Is.LessThan(.24f), "The overview transition cannot jump across the player.");
                Assert.That(Quaternion.Angle(previousRotation, rig.Eye.rotation), Is.LessThan(2f));
                previous = rig.Eye.position;
                previousRotation = rig.Eye.rotation;
            }
            yield return WaitForOverview(.85f);
            var settled = rig.Eye.position;
            yield return new WaitForSeconds(.15f);
            Assert.That(Vector3.Distance(settled, rig.Eye.position), Is.LessThan(.005f));
            Assert.That(rig.Output.cullingMask & (1 << NatureCalls.Camera.CameraController.LocalBodyLayer), Is.Not.Zero);
            Capture("stable-full-body");
            for (int i = 0; i < 20; i++)
            {
                player.SetPitch(i % 2 == 0 ? 39.8f : 40.2f);
                yield return null;
                Assert.That(Vector3.Dot(Vector3.ProjectOnPlane(rig.Eye.forward, Vector3.up).normalized,
                    player.transform.forward), Is.GreaterThan(.999f));
            }
            player.SetPitch(0);
            yield return WaitForOverview(.85f);
            Assert.That(Vector3.Distance(rig.Eye.position, player.transform.position + Vector3.up * rig.EyeHeight), Is.LessThan(.005f));
        }

        [UnityTest]
        public IEnumerator PalaceLooksDownAtFullBodyAndRaisesTrousersForEveryRig()
        {
            var appearance = player.GetComponent<PlayerAppearance>();
            Place(new Vector3(0, 1.84f, 12), new Vector3(0, 2.5f, 15));
            foreach (var type in new[] { PlayerBodyType.Swift, PlayerBodyType.Balanced, PlayerBodyType.Tall })
            {
                appearance.SetBodyType(type);
                player.SetPitch(75);
                yield return new WaitForSeconds(.4f);
                Assert.That(world.Camera.Output.cullingMask & (1 << NatureCalls.Camera.CameraController.LocalBodyLayer), Is.Not.Zero);
                appearance.SetPants(true);
                yield return new WaitForSeconds(.75f);
                Assert.That(appearance.PantsAmount, Is.EqualTo(1));
                var legs = appearance.Legs as SkinnedMeshRenderer;
                var pants = appearance.Trousers as SkinnedMeshRenderer;
                Assert.That(legs, Is.Not.Null);
                Assert.That(legs.sharedMesh.GetIndexCount(0), Is.GreaterThan(0), "Bare legs are part of the actual character mesh.");
                Assert.That(legs.sharedMesh.GetIndexCount(1), Is.GreaterThan(0), "Underwear fully covers the upper leg region.");
                var bounds = appearance.OutfitRenderer.bounds;
                foreach (var corner in new[] { bounds.min, bounds.max, bounds.center })
                {
                    var screen = world.Camera.Output.WorldToViewportPoint(corner);
                    Assert.That(screen.z, Is.GreaterThan(0));
                    Assert.That(screen.x, Is.InRange(0, 1));
                    Assert.That(screen.y, Is.InRange(0, 1));
                }
                Capture("body-trousers-off-" + type);
                player.GetComponent<Posture>().Set(PostureState.Squatting);
                yield return new WaitForSeconds(.4f);
                Assert.That(appearance.CrouchAmount, Is.EqualTo(1));
                Capture("body-crouch-" + type);
                appearance.SetPants(false);
                yield return new WaitForSeconds(.75f);
                Assert.That(appearance.PantsAmount, Is.Zero);
                Capture("body-trousers-on-" + type);
                player.GetComponent<Posture>().Set(PostureState.Standing);
                yield return new WaitForSeconds(.4f);
                Assert.That(appearance.CrouchAmount, Is.Zero);
            }
        }

        [UnityTest]
        public IEnumerator PalaceWasdKeyboardWalksInFourDirectionsAndFallRecovers()
        {
            var input=player.GetComponent<PlayerInput>();var keyboard=InputSystem.AddDevice<Keyboard>();
            var settings=InputSystem.settings;var mode=settings.updateMode;var background=settings.backgroundBehavior;var editor=settings.editorInputBehaviorInPlayMode;var capture=Time.captureDeltaTime;
            settings.updateMode=InputSettings.UpdateMode.ProcessEventsManually;settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;Time.captureDeltaTime=.01f;
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.transform.position=new Vector3(0,30,0);floor.transform.localScale=new Vector3(50,.2f,50);
            void Keys(params Key[] keys){InputSystem.Update();InputState.Change(keyboard,new KeyboardState(keys));keyboard.MakeCurrent();}
            IEnumerator Frames(int count){for(int i=0;i<count;i++)yield return null;}
            IEnumerator Hold(Key key,int hold,int settle){Keys(key);yield return Frames(hold);Keys();yield return Frames(settle);}
            try
            {
                Place(new Vector3(0,30.1f,0),new Vector3(0,31,10));input.CaptureMouse=false;input.enabled=true;Keys();yield return Frames(6);
                var gait=player.GetComponent<Gait>();
                // W forward (+z), D right (+x), A left (-x), S backward (-z); all relative to facing.
                var start=player.transform.position;
                yield return Hold(Key.W,80,40);
                var zAfterW=player.transform.position.z-start.z;
                Assert.That(zAfterW,Is.GreaterThan(1.2f),"W walks forward.");Assert.That(Mathf.Abs(player.transform.position.x-start.x),Is.LessThan(.05f),"W keeps the lane.");
                Assert.That(gait.Falling,Is.False);Assert.That(gait.Balance,Is.LessThan(1f),"Automatic alternating steps keep balance.");
                start=player.transform.position;
                yield return Hold(Key.D,80,40);
                Assert.That(player.transform.position.x-start.x,Is.GreaterThan(1.2f),"D strafes right.");Assert.That(Mathf.Abs(player.transform.position.z-start.z),Is.LessThan(.05f),"D keeps the lane.");
                start=player.transform.position;
                yield return Hold(Key.A,80,40);
                Assert.That(player.transform.position.x-start.x,Is.LessThan(-1.2f),"A strafes left.");Assert.That(Mathf.Abs(player.transform.position.z-start.z),Is.LessThan(.05f),"A keeps the lane.");
                start=player.transform.position;
                yield return Hold(Key.S,80,40);
                float back=start.z-player.transform.position.z;
                Assert.That(back,Is.GreaterThan(.8f),"S walks backward.");Assert.That(back,Is.LessThan(zAfterW),"Backward strides stay shorter than forward.");
                // Falling blocks WASD; recovery waits for standing clearance.
                gait.State.Impact(100);yield return Frames(3);
                Assert.That(gait.Falling,Is.True);
                var at=player.transform.position;Keys(Key.W);yield return Frames(30);Assert.That(Vector3.ProjectOnPlane(player.transform.position-at,Vector3.up).magnitude,Is.LessThan(.002f),"A fall blocks movement.");
                Keys();yield return Frames(200);Assert.That(gait.Falling,Is.False);Assert.That(gait.Balance,Is.Zero);
            }
            finally { input.enabled=false;Time.captureDeltaTime=capture;settings.updateMode=mode;settings.backgroundBehavior=background;settings.editorInputBehaviorInPlayMode=editor;InputSystem.RemoveDevice(keyboard);Object.Destroy(floor); }
        }

        [UnityTest]
        public IEnumerator PalaceWasdStrideCadenceAndLanding()
        {
            var input = player.GetComponent<PlayerInput>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var settings = InputSystem.settings;
            var updateMode = settings.updateMode;
            var background = settings.backgroundBehavior;
            var editorInput = settings.editorInputBehaviorInPlayMode;
            var captureDeltaTime = Time.captureDeltaTime;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            Time.captureDeltaTime = .01f;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetPositionAndRotation(new Vector3(0, 30, 0), Quaternion.identity);
            floor.transform.localScale = new Vector3(40, .2f, 40);
            GameObject wall = null;
            input.CaptureMouse = false;
            input.enabled = true;

            void Keys(params Key[] keys)
            {
                InputSystem.Update();
                InputState.Change(keyboard, new KeyboardState(keys));
                keyboard.MakeCurrent();
            }
            IEnumerator Frames(int count)
            {
                for (int i = 0; i < count; i++) yield return null;
            }
            IEnumerator Hold(Key key, int hold, int rest)
            {
                Keys(key);
                yield return Frames(hold);
                var releasedAt = player.transform.position;
                Keys();
                yield return null;
                Assert.That(Vector3.Distance(player.transform.position, releasedAt), Is.LessThan(.002f), "Release stops capsule movement on the next input update.");
                yield return Frames(rest - 1);
                Assert.That(Vector3.Distance(player.transform.position, releasedAt), Is.LessThan(.002f), "The landing foot does not advance the body or replay input.");
            }

            try
            {
                Place(new Vector3(0, 30.1f, 0), new Vector3(0, 31, 10));
                yield return Frames(6);
                var appearance = player.GetComponent<PlayerAppearance>();
                var legs = new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot }
                    .Select(foot => PlayerAppearance.FindBone(appearance.ActiveAnimator, foot))
                    .OrderBy(foot => foot.position.x).ToArray();
                var ankle = legs[0].position.y;
                var support = legs[1].position;
                float origin = player.transform.position.z;
                Keys(Key.W);
                yield return Frames(3);
                Assert.That(player.transform.position.z, Is.GreaterThan(origin), "Held W starts walking immediately.");
                yield return Frames(3);
                Assert.That(player.transform.position.z, Is.GreaterThan(origin + .02f), $"Held W advances the body. Airborne={player.Airborne}");
                Assert.That(legs[0].position.y, Is.GreaterThan(ankle + .022f), "The left foot lifts first.");
                Assert.That(Vector3.Distance(legs[1].position, support), Is.LessThan(.045f), "The other foot supports the step.");
                var firstRelease = player.transform.position;
                Keys();
                yield return null;
                Assert.That(Vector3.Distance(player.transform.position, firstRelease), Is.LessThan(.002f));
                yield return Frames(14);
                Assert.That(legs[0].position.y, Is.EqualTo(ankle).Within(.025f), "The swing foot returns to the floor.");
                yield return Frames(10);

                // Holding W keeps alternating feet automatically and walks smoothly without pausing between steps.
                origin = player.transform.position.z;
                float leftLift = 0, rightLift = 0, minStep = float.MaxValue, previousZ = player.transform.position.z;
                Keys(Key.W);
                for (int i = 0; i < 120; i++)
                {
                    yield return null;
                    float nowZ = player.transform.position.z;
                    minStep = Mathf.Min(minStep, nowZ - previousZ);
                    previousZ = nowZ;
                    leftLift = Mathf.Max(leftLift, legs[0].position.y - ankle);
                    rightLift = Mathf.Max(rightLift, legs[1].position.y - ankle);
                }
                Keys();
                yield return Frames(40);
                Assert.That(leftLift, Is.GreaterThan(.022f), "The left foot lifts while holding W.");
                Assert.That(rightLift, Is.GreaterThan(.022f), "The right foot takes its turn while holding W.");
                Assert.That(minStep, Is.GreaterThan(.004f), "Held W advances every frame without pausing at foot changes.");
                float oneSecond = player.transform.position.z - origin;
                Assert.That(oneSecond, Is.InRange(1.6f, 2.3f), "Held W settles into a steady walking pace.");
                Assert.That(player.GetComponent<Gait>().Balance, Is.LessThan(1f), "Steady steps keep balance.");

                // A short tap covers a short distance; a longer hold walks farther without a per-step stop.
                origin = player.transform.position.z;
                yield return Hold(Key.W, 6, 24);
                float tap = player.transform.position.z - origin;
                origin = player.transform.position.z;
                yield return Hold(Key.W, 26, 20);
                float full = player.transform.position.z - origin;
                Assert.That(tap, Is.EqualTo(.070f).Within(.03f), "A 60 ms tap takes a short stride.");
                Assert.That(full, Is.EqualTo(.444f).Within(.07f), "A held key keeps walking smoothly.");
                Assert.That(full, Is.GreaterThan(tap + .1f));

                // S walks backward at the reduced backward speed.
                origin = player.transform.position.z;
                yield return Hold(Key.S, 26, 20);
                float backward = origin - player.transform.position.z;
                Assert.That(backward, Is.EqualTo(.354f).Within(.06f), "Backward walking is about 75% of forward speed.");

                // Direction changes apply immediately, mid-step.
                origin = player.transform.position.z;
                Keys(Key.W);
                yield return Frames(8);
                Keys(Key.S);
                yield return Frames(40);
                Keys();
                yield return Frames(20);
                Assert.That(player.transform.position.z, Is.LessThan(origin - .02f), "Holding S mid-step turns the walk around immediately.");

                // D strafes sideways; W keeps walking forward after a strafe.
                origin = player.transform.position.x;
                yield return Hold(Key.D, 26, 20);
                Assert.That(player.transform.position.x - origin, Is.EqualTo(.444f).Within(.07f), "D strafes right smoothly.");
                origin = player.transform.position.z;
                yield return Hold(Key.W, 26, 20);
                Assert.That(player.transform.position.z - origin, Is.EqualTo(.444f).Within(.07f), "W keeps walking forward after a strafe.");

                // Planned strides cannot bypass a wall collider.
                var feet = player.transform.position;
                wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.transform.position = feet + Vector3.up + Vector3.forward * .55f;
                wall.transform.localScale = new Vector3(3, 2, .10f);
                Physics.SyncTransforms();
                Keys(Key.W);
                yield return Frames(80);
                Keys();
                yield return Frames(40);
                Assert.That(player.transform.position.z - feet.z, Is.LessThan(.5f), "Walking cannot bypass the wall collider.");

                Keys(Key.LeftCtrl);
                yield return Frames(6);
                Assert.That(player.GetComponent<Posture>().IsSquatting, Is.True, "Left Ctrl crouches after the last landing.");
                Keys();
                yield return Frames(4);
                Assert.That(player.GetComponent<Posture>().State, Is.EqualTo(PostureState.Standing));
                Debug.Log(System.FormattableString.Invariant(
                    $"PALACE_WASD_MEASURED|tap={tap:F3}|full={full:F3}|backward={backward:F3}|oneSecond={oneSecond:F3}"));
            }
            finally
            {
                input.enabled = false;
                InputSystem.RemoveDevice(keyboard);
                settings.updateMode = updateMode;
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = editorInput;
                Time.captureDeltaTime = captureDeltaTime;
                Object.Destroy(floor);
                if (wall != null) Object.Destroy(wall);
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
            // Use the same 100 Hz gait clock as the stride tests. A slow render must not stretch a 60 ms press.
            var originalStep = Time.captureDeltaTime;
            Time.captureDeltaTime = .01f;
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
                SendKeys(Key.Space, Key.LeftShift);
                yield return null;
                yield return null;
                Assert.That(keyboard.spaceKey.isPressed && keyboard.leftShiftKey.isPressed, Is.True, "Virtual device received the keys.");
                Assert.That(input.HoldingUrine && input.HoldingBowel, Is.True,
                    $"Palace={NatureCalls.Map.MapRules.Current.Gait} controlled={player.Controlled} space={input.HoldingUrine} shift={input.HoldingBowel}");
                Assert.That((player.transform.position - origin).sqrMagnitude, Is.LessThan(.005f));
                Assert.That(player.Airborne, Is.False);
                Assert.That(needs.Bladder, Is.EqualTo(bladder).Within(.05f));
                Assert.That(needs.Bowel, Is.EqualTo(bowel).Within(.05f));

                SendKeys(Key.W, Key.Space, Key.LeftShift);
                yield return new WaitForSeconds(.06f);
                SendKeys();
                yield return new WaitForSeconds(.30f);
                var afterLeft = player.transform.position;
                Assert.That(Vector3.Dot(afterLeft - origin, player.transform.forward), Is.GreaterThan(.04f));
                SendKeys(Key.W);
                yield return new WaitForSeconds(.09f);
                var pressedAt = player.transform.position;
                SendKeys();
                yield return null;
                Assert.That(Vector3.Distance(player.transform.position, pressedAt), Is.LessThan(.005f), "Release stops movement on the next update.");
                Assert.That(Vector3.Dot(pressedAt - afterLeft, player.transform.forward), Is.GreaterThan(.04f), "The second press walks before releasing.");
                SendKeys(Key.W);
                yield return new WaitForSeconds(.16f);
                CaptureWalkingPose("walking-foot-lift");
                yield return new WaitForSeconds(.10f);
                SendKeys();
                yield return new WaitForSeconds(.06f);
                CaptureWalkingPose("walking-foot-landing");
                yield return new WaitForSeconds(.08f);
                float shortStep = Vector3.Dot(afterLeft - origin, player.transform.forward);
                float longStep = Vector3.Dot(player.transform.position - afterLeft, player.transform.forward);
                Time.captureDeltaTime = originalStep;
                Assert.That(longStep, Is.GreaterThan(shortStep + .1f));
                Assert.That(input.HoldingUrine || input.HoldingBowel, Is.False);
                SendKeys(Key.LeftCtrl, Key.C, Key.V, Key.E, Key.F, Key.R);
                yield return new WaitForSeconds(.12f);
                Assert.That(keyboard.leftCtrlKey.isPressed, Is.True, "The virtual Ctrl key reached the game.");
                Assert.That(player.GetComponent<Posture>().IsSquatting, Is.True, $"Airborne={player.Airborne} at {player.transform.position}.");
                Assert.That(input.Phase, Is.EqualTo(PlayerInput.Stage.None));
                SendKeys();
                yield return new WaitForSeconds(.05f);
                Assert.That(player.GetComponent<Posture>().State, Is.EqualTo(PostureState.Standing));
                Assert.That(needs.Bladder, Is.GreaterThan(bladder));
                Assert.That(needs.Bowel, Is.GreaterThan(bowel));

                var appearance = player.GetComponent<PlayerAppearance>();
                Place(new Vector3(0, 1.84f, 12f), new Vector3(0, 2.4f, 15f));
                yield return new WaitForSeconds(.2f);
                Assert.That(appearance.Arms, Is.Not.Null, "The controlled rig exposes its own skinned arms.");
                Assert.That(world.Camera.Output.cullingMask & (1 << appearance.Arms.gameObject.layer), Is.Not.Zero);
                input.TryGetHand(false, out var restRight, out _, out _);
                SendMouse(new MouseState().WithButton(MouseButton.Right));
                yield return null;
                SendMouse(new MouseState { delta = new Vector2(22f, 72f) }.WithButton(MouseButton.Right));
                yield return null;
                input.TryGetHand(false, out var lifted, out _, out _);
                Assert.That(lifted.y, Is.GreaterThan(restRight.y + .12f));
                Assert.That(Vector3.Dot(lifted - restRight, player.transform.right), Is.GreaterThan(.035f));
                SendMouse(new MouseState { delta = new Vector2(-18f, -32f) }.WithButton(MouseButton.Right));
                yield return null;
                input.TryGetHand(false, out var lowered, out _, out _);
                Assert.That(lowered.y, Is.LessThan(lifted.y - .04f));
                Assert.That(Vector3.Dot(lowered - lifted, player.transform.forward), Is.LessThan(-.025f));
                SendMouse(new MouseState { delta = new Vector2(-240f, 166f) }.WithButton(MouseButton.Right));
                yield return null;
                input.TryGetHand(false, out var reachedAcross, out _, out _);
                Assert.That(Vector3.Dot(reachedAcross - player.transform.position, player.transform.right), Is.GreaterThan(.06f));
                yield return null;
                Capture("first-person-hand");
                SendMouse(new MouseState());
                yield return new WaitForSeconds(.55f);
                input.TryGetHand(false, out var afterFall, out _, out _);
                Assert.That(afterFall.y, Is.EqualTo(restRight.y).Within(.06f));
                Assert.That(Vector3.Dot(afterFall - player.transform.position, player.transform.right), Is.GreaterThan(.065f));

                SendMouse(new MouseState().WithButton(MouseButton.Right));
                yield return null;
                SendMouse(new MouseState { delta = new Vector2(0, 125f) }.WithButton(MouseButton.Right));
                yield return null;
                input.TryGetHand(false, out var doorContact, out _, out _);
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
                Assert.That(door.IsOpen, Is.False, "Reaching selects the door without operating it.");
                Assert.That(input.HandTarget(false), Is.SameAs(door));
                Assert.That(input.HandPrompt(false), Does.Contain("短点"));
                SendMouse(new MouseState());
                yield return null;
                Assert.That(door.IsOpen, Is.False, "Ending a drag does not confirm the action.");
                SendMouse(new MouseState().WithButton(MouseButton.Right));
                yield return null;
                SendMouse(new MouseState());
                yield return new WaitForSeconds(.36f);
                Assert.That(door.IsOpen, Is.True);
                Assert.That(Quaternion.Angle(door.Leaf.localRotation, Quaternion.Euler(0, door.OpenAngle, 0)), Is.LessThan(1f));
                Object.Destroy(doorRoot);
                yield return new WaitForSeconds(.55f);

                var waterToilet = Object.FindFirstObjectByType<Toilet>();
                doorRoot = GameObject.CreatePrimitive(PrimitiveType.Cube);
                doorRoot.name = "Reachable flush test control";
                doorRoot.transform.position = doorContact + player.transform.forward * .055f;
                doorRoot.transform.localScale = Vector3.one * .14f;
                var flushControl = doorRoot.AddComponent<ToiletFlushButton>();
                flushControl.SnapOnStart = false;
                flushControl.SetToilet(waterToilet);
                waterToilet.Water.Tank = 6;
                waterToilet.Water.Pollution = 100;
                Physics.SyncTransforms();
                SendMouse(new MouseState().WithButton(MouseButton.Right));
                yield return null;
                SendMouse(new MouseState { delta = new Vector2(0, 125f) }.WithButton(MouseButton.Right));
                yield return null;
                Assert.That(input.HandTarget(false), Is.SameAs(flushControl));
                SendMouse(new MouseState());
                yield return null;
                Assert.That(waterToilet.Water.Pollution, Is.EqualTo(100), "Reaching does not flush.");
                SendMouse(new MouseState().WithButton(MouseButton.Right));
                yield return new WaitForSeconds(.6f);
                Assert.That(waterToilet.Water.Pollution, Is.EqualTo(100), "Charging waits for release.");
                SendMouse(new MouseState());
                yield return null;
                Assert.That(waterToilet.Water.Pollution, Is.Zero);
                Assert.That(waterToilet.Water.Load, Is.EqualTo(50));
                Assert.That(waterToilet.Water.Tank, Is.InRange(2.9f, 3.2f));
                Object.Destroy(doorRoot);
                yield return new WaitForSeconds(.55f);

                var roll = Object.FindFirstObjectByType<PaperRoll>();
                Assert.That(roll, Is.Not.Null);
                var forward = player.transform.forward;
                SendMouse(new MouseState().WithButton(MouseButton.Right));
                yield return null;
                SendMouse(new MouseState { delta = new Vector2(0, 100f) }.WithButton(MouseButton.Right));
                yield return null;
                input.TryGetHand(false, out var paperContact, out _, out _);
                SendMouse(new MouseState());
                yield return new WaitForSeconds(.55f);
                var paperPosition = paperContact + forward * .045f;
                float pitch = player.Pitch;
                roll.ApplySharedRest(paperPosition, Quaternion.identity);
                rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rail.name = "Handrail";
                input.TryGetHand(true, out var left, out _, out _);
                rail.transform.position = left;
                rail.transform.localScale = Vector3.one * .08f;
                rail.GetComponent<Collider>().isTrigger = true;
                Physics.SyncTransforms();
                SendMouse(new MouseState().WithButton(MouseButton.Left));
                yield return null;
                SendMouse(new MouseState());
                yield return null;
                Assert.That(input.TryGetHand(true, out _, out _, out var braced) && braced, Is.True);
                SendMouse(new MouseState().WithButton(MouseButton.Right));
                yield return null;
                SendMouse(new MouseState { delta = new Vector2(0, 100f) }.WithButton(MouseButton.Right));
                yield return null;
                input.TryGetHand(false, out var paperHand, out _, out _);
                Assert.That(roll.PickedUpBy, Is.Null, "A reachable item waits for confirmation.");
                Assert.That(input.HandTarget(false), Is.SameAs(roll), $"Hand {paperHand}, paper {paperPosition}.");
                SendMouse(new MouseState());
                yield return null;
                SendMouse(new MouseState().WithButton(MouseButton.Right));
                yield return null;
                SendMouse(new MouseState());
                yield return null;
                Assert.That(player.Pitch, Is.EqualTo(pitch).Within(.1f));
                Assert.That(input.TryGetHand(false, out _, out _, out var gripping) && gripping, Is.True);
                Assert.That(roll.PickedUpBy, Is.EqualTo(player));

                SendMouse(new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
                yield return null;
                SendMouse(new MouseState { delta = new Vector2(0, -80f) }.WithButton(MouseButton.Left).WithButton(MouseButton.Right));
                yield return null;
                Assert.That(appearance.PantsLowered, Is.True);
                SendMouse(new MouseState());
                yield return null;
                Assert.That(roll.PickedUpBy, Is.EqualTo(player), "The two-button gesture does not release held items.");
                Assert.That(appearance.Legs, Is.Not.Null);
                SendMouse(new MouseState().WithButton(MouseButton.Left).WithButton(MouseButton.Right));
                yield return null;
                SendMouse(new MouseState { delta = new Vector2(0, 80f) }.WithButton(MouseButton.Left).WithButton(MouseButton.Right));
                yield return null;
                Assert.That(appearance.PantsLowered, Is.False);
                SendMouse(new MouseState());
                yield return null;

                needs.MarkUnwiped(null);
                needs.SetPaperRequired(1);
                appearance.SetPants(true);
                yield return new WaitForSeconds(.7f);
                int paperBefore = roll.RemainingUses;
                SendMouse(new MouseState().WithButton(MouseButton.Right));
                yield return new WaitForSeconds(.4f);
                SendMouse(new MouseState());yield return null;
                Assert.That(needs.Unwiped,Is.True,"A partial hold does not consume paper.");
                Assert.That(roll.RemainingUses,Is.EqualTo(paperBefore));
                SendMouse(new MouseState().WithButton(MouseButton.Right));
                yield return new WaitForSeconds(.85f);
                SendMouse(new MouseState());yield return null;
                Assert.That(needs.Unwiped, Is.False);
                Assert.That(roll.RemainingUses, Is.EqualTo(paperBefore - 1));
                Assert.That(roll.PickedUpBy, Is.EqualTo(player));
                Assert.That(input.TryGetHand(true, out _, out _, out braced) && braced, Is.True);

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
                var launch = roll.transform.position;
                yield return new WaitForSeconds(.1f);
                Assert.That(Vector3.Dot(roll.transform.position - launch, forward), Is.GreaterThan(.08f), "The released item travels through the scene.");
                Assert.That(roll.GetComponent<Rigidbody>().linearVelocity.y, Is.LessThan(velocity.y - .5f), "Gravity curves the throw after release.");
            }
            finally
            {
                Time.captureDeltaTime = originalStep;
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
        public IEnumerator PalaceHeldToolsConfirmRepairWaterAndCleaningWithoutDropping()
        {
            var input = player.GetComponent<PlayerInput>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var settings = InputSystem.settings;
            var updateMode = settings.updateMode;
            var background = settings.backgroundBehavior;
            var editorInput = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0, 30, 0);
            floor.transform.localScale = new Vector3(12, .2f, 12);
            var fixture = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fixture.transform.localScale = Vector3.one * .14f;
            fixture.SetActive(false);
            GameObject tapObject = null, repairObject = null;
            input.CaptureMouse = false;
            input.enabled = true;

            void Mouse(bool down, Vector2 delta = default)
            {
                InputSystem.Update();
                var state = new MouseState { delta = delta };
                if (down) state = state.WithButton(MouseButton.Right);
                InputState.Change(mouse, state);
                mouse.MakeCurrent();
            }
            IEnumerator Reach()
            {
                Mouse(true); yield return null;
                for (int i = 0; i < 25; i++) { Mouse(true, new Vector2(0, 5)); yield return null; }
                Mouse(false); yield return null;
            }
            IEnumerator Confirm(IInteractable target)
            {
                Assert.That(input.HandTarget(false), Is.SameAs(target), input.HandPrompt(false));
                Mouse(true); yield return null;
                Mouse(false); yield return null;
            }
            try
            {
                Place(new Vector3(0, 30.1f, 0), new Vector3(0, 31, 10));
                yield return new WaitForSeconds(.2f);
                yield return Reach();
                input.TryGetHand(false, out var contact, out _, out _);
                yield return new WaitForSeconds(.55f);

                var bucket = Object.FindFirstObjectByType<Bucket>();
                bucket.Take(player);
                yield return null;
                var sink = fixture.AddComponent<Sink>();
                fixture.transform.position = contact + player.transform.forward * .04f;
                fixture.SetActive(true);
                tapObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tapObject.transform.SetPositionAndRotation(fixture.transform.position, Quaternion.identity);
                tapObject.transform.localScale = Vector3.one * .14f;
                fixture.SetActive(false);
                var tap = tapObject.AddComponent<FixtureSwitch>();
                tap.Shape = tapObject.GetComponent<Collider>(); tap.Sink = sink; tap.Label = "水龙头";
                sink.SupplySwitch = tap;
                yield return Reach();
                Assert.That(tap.IsOn, Is.False, "Holding a bucket does not operate the faucet during a drag.");
                yield return Confirm(tap);
                Assert.That(tap.IsOn, Is.True);
                Assert.That(bucket.PickedUpBy, Is.SameAs(player), "Facility confirmation must not drop the held tool.");

                tapObject.transform.position += Vector3.right * 5;
                fixture.SetActive(true); Physics.SyncTransforms();
                yield return null;
                Assert.That(input.HandTarget(false),Is.SameAs(sink));
                Mouse(true); yield return new WaitForSeconds(.4f); Mouse(false); yield return null;
                Assert.That(bucket.WaterLitres, Is.GreaterThan(.1f));
                float partialWater=bucket.WaterLitres;
                Mouse(true); yield return new WaitForSeconds(.4f); Mouse(false); yield return null;
                Assert.That(bucket.WaterLitres, Is.GreaterThan(partialWater), "A partial bucket retains its water and continues filling.");
                fixture.SetActive(false);
                bucket.SetFilled(true);
                yield return new WaitForSeconds(.55f);
                Mouse(true); yield return null;
                Mouse(true, new Vector2(0, -95)); yield return null;
                Mouse(false); yield return null;
                Assert.That(input.HandPrompt(false), Does.Contain("倒水"));
                Mouse(true); yield return null;
                Mouse(false); yield return null;
                Assert.That(bucket.WaterLitres, Is.EqualTo(2).Within(.01f), "One litre is poured; the remainder stays in the bucket.");
                Assert.That(bucket.PickedUpBy, Is.SameAs(player));
                foreach (var puddle in Object.FindObjectsByType<Mess>(FindObjectsSortMode.None)) world.RemoveMess(puddle.Index);
                bucket.SetFilled(true);
                Assert.That(bucket.PourAt(player, player.transform.position + Vector3.forward * 4), Is.False, "Out-of-reach surface requests are rejected.");
                Assert.That(bucket.HasWater, Is.True);
                bucket.ApplySharedRest(new Vector3(5, 31, 5), Quaternion.identity);
                yield return new WaitForSeconds(.55f);

                var wrench = Object.FindFirstObjectByType<Wrench>();
                wrench.Take(player); yield return null;
                repairObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
                repairObject.transform.position = contact + player.transform.forward * .04f;
                repairObject.transform.localScale = Vector3.one * .14f;
                var repair = repairObject.AddComponent<RepairPoint>();
                repair.Config = Object.FindObjectsByType<RepairPoint>(FindObjectsSortMode.None).First(p => p.Config != null && p.Config.RequiredTool == RepairToolKind.Wrench).Config;
                repair.HitArea = repairObject.GetComponent<Collider>();
                Assert.That(repair.Break(), Is.True);
                yield return Reach();
                Assert.That(repair.State, Is.EqualTo(RepairState.Broken));
                yield return Confirm(repair);
                Assert.That(repair.State, Is.EqualTo(RepairState.Repairing));
                Assert.That(wrench.PickedUpBy, Is.SameAs(player));
                repair.Advance(repair.Config.Duration);
                Assert.That(repair.State, Is.EqualTo(RepairState.Normal));
                repairObject.SetActive(false);
                wrench.ApplySharedRest(new Vector3(5, 31, 4), Quaternion.identity);
                yield return new WaitForSeconds(.55f);

                var mop = Object.FindFirstObjectByType<Mop>();
                Assert.That(mop, Is.Not.Null, "Palace supplies a usable mop.");
                mop.Take(player); yield return null;
                int index = world.AddMess(MessKind.Dropping, new Vector3(contact.x, 30.1f, .30f));
                var mess = Object.FindObjectsByType<Mess>(FindObjectsSortMode.None).Single(m => m.Index == index);
                // Cleaning targets use the existing pooled Mess, which intentionally has no collider.
                Mouse(true); yield return null;
                Mouse(true, new Vector2(0, -95)); yield return null;
                Mouse(false); yield return null;
                Assert.That(input.HandPrompt(false), Does.Contain("清洁"));
                Mouse(true); yield return new WaitForSeconds(.3f);
                Assert.That(input.CleaningProgress, Is.GreaterThan(.01f));
                Mouse(false); yield return null;
                Assert.That(input.Phase, Is.EqualTo(PlayerInput.Stage.None));
                Assert.That(mess.gameObject.activeSelf, Is.True, "Release interrupts cleaning without removing the mess.");
                Mouse(true); yield return new WaitForSeconds(NeedsRules.CleaningSeconds + .3f);
                Assert.That(mess.gameObject.activeSelf, Is.False);
                Assert.That(mop.PickedUpBy, Is.SameAs(player));
                Mouse(false); yield return null;
            }
            finally
            {
                input.enabled = false;
                InputSystem.RemoveDevice(mouse);
                settings.updateMode = updateMode;
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = editorInput;
                Object.Destroy(floor); Object.Destroy(fixture);
                if (tapObject != null) Object.Destroy(tapObject);
                if (repairObject != null) Object.Destroy(repairObject);
            }
        }

        [UnityTest]
        public IEnumerator PalaceReliefRequiresPantsAndBodyAlignmentAndFinishesOnItsTimer()
        {
            var input = player.GetComponent<PlayerInput>();
            var needs = player.GetComponent<PlayerNeeds>();
            var appearance = player.GetComponent<PlayerAppearance>();
            var toilet = Object.FindFirstObjectByType<Toilet>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var settings = InputSystem.settings;
            var mode = settings.updateMode;
            var background = settings.backgroundBehavior;
            var editor = settings.editorInputBehaviorInPlayMode;
            float splash = NatureCalls.Input.ToiletingFx.ButtSplashChance;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            NatureCalls.Input.ToiletingFx.ButtSplashChance = 0;
            input.CaptureMouse = false;
            void Keys(params Key[] keys) { InputSystem.Update(); InputState.Change(keyboard, new KeyboardState(keys)); keyboard.MakeCurrent(); }
            void Mouse(bool down, Vector2 delta = default)
            {
                InputSystem.Update(); var state = new MouseState { delta = delta };
                if (down) state = state.WithButton(MouseButton.Right);
                InputState.Change(mouse, state); mouse.MakeCurrent();
            }
            IEnumerator WipeCycle()
            {
                Mouse(true);yield return new WaitForSeconds(.25f);
                Assert.That(input.WipeProgress,Is.InRange(.15f,.7f));
                Assert.That(input.HandPrompt(false),Does.Contain("自动擦拭"));
                input.TryGetHand(false,out var wipePoint,out _,out _);
                var visibleHand=Item.FindCarriedBy(player).GetComponent<HeldItemVisual>().Visual.transform.parent;
                Assert.That(Vector3.Distance(visibleHand.position,wipePoint),Is.LessThan(.16f));
                yield return new WaitForSeconds(.6f);
                Mouse(false);yield return null;
            }
            var aligned = toilet.TargetCenter + Vector3.forward * NeedsRules.ButtOffset;
            aligned.y = 1.84f;
            try
            {
                var front=toilet.TargetCenter+toilet.SittingRotation*Vector3.forward*.8f;front.y=1.84f;
                Place(front,toilet.TargetCenter);
                Assert.That(input.TryToilet(),Is.True,"The first C seats a clothed player.");
                Assert.That(input.IsToileting,Is.False);
                Assert.That(player.GetComponent<Posture>().State,Is.EqualTo(PostureState.Seated));
                Assert.That(input.TryToilet(),Is.False,"A second C during the entrance animation does not start relief.");
                yield return new WaitForSeconds(.85f);
                Assert.That(input.TryToilet(),Is.False,"Seated bowel relief still requires pants lowered.");
                input.enabled=true;
                void Both(Vector2 delta)
                {
                    InputSystem.Update();InputState.Change(mouse,new MouseState{delta=delta}.WithButton(MouseButton.Left).WithButton(MouseButton.Right));mouse.MakeCurrent();
                }
                Both(Vector2.zero);yield return null;Both(new Vector2(0,-85));yield return null;Mouse(false);
                yield return new WaitForSeconds(.75f);
                Assert.That(appearance.PantsLowered,Is.True,"The seated player can lower pants with the actual dual-button gesture.");
                Both(Vector2.zero);yield return null;Both(new Vector2(0,85));yield return null;Mouse(false);
                Assert.That(appearance.PantsLowered,Is.True,"Pants cannot be raised until standing.");
                needs.SetVersusState(60,80);
                input.enabled=true;
                Keys(Key.LeftCtrl, Key.C);
                yield return null;
                Assert.That(input.IsToileting, Is.True, "The second C starts seated relief without Ctrl being required.");
                Assert.That(input.HoldingBowel, Is.False, "Ctrl only crouches; it does not hold bowel relief.");
                Keys(Key.LeftCtrl, Key.LeftShift);
                Assert.That(input.IsToileting, Is.True);
                Assert.That(toilet.Occupant, Is.SameAs(player));
                Assert.That(input.HoldingBowel, Is.False, "Starting defecation releases bowel holding even if Shift remains pressed.");
                Assert.That(input.TryToilet(), Is.False, "A second C must not settle early.");
                yield return new WaitForSeconds(1);
                Assert.That(input.IsToileting, Is.True);
                Assert.That(toilet.BowlStools, Is.Zero);
                player.SetPitch(70); yield return null;
                Capture("palace-defecating");
                yield return new WaitForSeconds(4.2f);
                Assert.That(input.IsToileting, Is.False);
                Assert.That(toilet.Occupant, Is.SameAs(player),"Completion keeps the seat reserved.");
                Assert.That(player.GetComponent<Posture>().State,Is.EqualTo(PostureState.Seated));
                Assert.That(toilet.BowlStools, Is.EqualTo(1));
                Assert.That(needs.Bowel, Is.LessThan(2));
                Assert.That(needs.Bladder, Is.GreaterThanOrEqualTo(60));
                Assert.That(needs.PaperRequired, Is.EqualTo(2));
                Assert.That(needs.Unwiped, Is.True);
                input.enabled = false;
                var paper = Object.FindFirstObjectByType<PaperRoll>();
                Assert.That(paper.RemainingUses, Is.EqualTo(12));
                input.enabled = true; Keys(Key.LeftCtrl); yield return null;
                Mouse(true);yield return null;Mouse(true,new Vector2(0,100));yield return null;
                input.TryGetHand(false,out var paperContact,out _,out _);
                Mouse(false);yield return new WaitForSeconds(.55f);
                paper.ApplySharedRest(paperContact+player.transform.forward*.045f,Quaternion.identity);Physics.SyncTransforms();
                Mouse(true);yield return null;Mouse(true,new Vector2(0,100));yield return null;
                Assert.That(input.HandTarget(false),Is.SameAs(paper));
                Mouse(false);yield return null;Mouse(true);yield return null;Mouse(false);yield return null;
                Assert.That(paper.PickedUpBy,Is.SameAs(player),"A seated player reaches and confirms the paper with the mouse.");
                yield return WipeCycle();
                Assert.That(paper.RemainingUses, Is.EqualTo(11));
                Assert.That(needs.PaperRequired, Is.EqualTo(1));
                Assert.That(needs.Unwiped, Is.True);
                yield return WipeCycle();
                Assert.That(paper.RemainingUses, Is.EqualTo(10));
                Assert.That(needs.Unwiped, Is.False);
                Assert.That(toilet.BowlPaper, Is.EqualTo(2), $"Wiping stays near the used fixture. Player={player.transform.position}, toilet={toilet.TargetCenter}, contains={toilet.Contains(player)}");
                Capture("palace-wiped-paper-in-bowl");
                needs.SetVersusState(75,55);player.SetPitch(0);
                Keys(Key.V);yield return null;Keys();
                Assert.That(input.UrineFlowing,Is.True,"Seated V does not require aiming a standing stream.");
                yield return new WaitForSeconds(3.2f);
                Assert.That(toilet.BowlUrine,Is.True);Assert.That(toilet.Occupant,Is.SameAs(player));
                Keys();
                InputSystem.Update();InputState.Change(mouse,new MouseState().WithButton(MouseButton.Left));mouse.MakeCurrent();yield return null;
                Mouse(false);yield return null;
                Assert.That(player.GetComponent<FurniturePose>().Leaving,Is.True,"An empty hand short-click exits the toilet.");
                Assert.That(toilet.IsOccupied,Is.True,"The seat stays reserved until standing finishes.");
                yield return new WaitForSeconds(.8f);
                Assert.That(player.GetComponent<Posture>().State,Is.EqualTo(PostureState.Standing));
                Assert.That(toilet.IsOccupied,Is.False);
                appearance.SetPants(false);
                yield return new WaitForSeconds(.7f);
                Assert.That(appearance.PantsAmount, Is.Zero);
                toilet.Flush();
                Assert.That(toilet.BowlStools, Is.Zero);
                Assert.That(toilet.BowlPaper, Is.Zero);
                paper.ApplySharedRest(aligned + Vector3.right * 2, Quaternion.identity);
                input.enabled = false;
                appearance.SetPants(true);
                yield return new WaitForSeconds(.7f);

                // The same authority result distinguishes rim, floor and splash cleanup requirements.
                PlayerInput.ApplyResult(player, toilet, false, 1, aligned, true);
                Assert.That(needs.PaperRequired, Is.EqualTo(3));
                PlayerInput.ApplyResult(player, toilet, false, .5f, aligned, false);
                Assert.That(needs.PaperRequired, Is.EqualTo(4));
                Assert.That(world.IsDirty(PlayerInput.ToiletIndex(toilet)), Is.True);
                PlayerInput.ApplyResult(player, toilet, false, 0, aligned + Vector3.right, false);
                Assert.That(needs.PaperRequired, Is.EqualTo(4));
                Capture("palace-rim-and-floor-mess");

                Place(aligned, toilet.TargetCenter);
                needs.SetVersusState(75, 55);
                input.enabled = true;
                Keys(Key.LeftCtrl); yield return null;
                Place(aligned, toilet.TargetCenter);
                float urinePitch = player.Pitch;
                player.SetPitch(0);
                Assert.That(PlayerInput.CanBeginToileting(player, toilet, true), Is.False);
                Assert.That(PlayerInput.CanBeginToileting(player, toilet, true, urinePitch), Is.True, "The authority can validate transmitted pitch without a remote camera.");
                Assert.That(PlayerInput.CanBeginToileting(player, toilet, true, float.NaN), Is.False);
                Assert.That(PlayerInput.CanBeginToileting(player, toilet, true, 180), Is.False);
                player.SetPitch(urinePitch);
                Keys(Key.LeftCtrl, Key.Space, Key.V);
                yield return null;
                Keys(Key.LeftCtrl, Key.Space);
                Assert.That(input.UrineFlowing, Is.True);
                Assert.That(input.HoldingUrine, Is.False);
                yield return new WaitForSeconds(3.2f);
                Assert.That(input.IsToileting, Is.False);
                Assert.That(toilet.BowlUrine, Is.True);
                Assert.That(needs.Bladder, Is.LessThan(2));
                Assert.That(needs.Bowel, Is.GreaterThanOrEqualTo(55));
            }
            finally
            {
                input.enabled = false;
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
                settings.updateMode = mode; settings.backgroundBehavior = background; settings.editorInputBehaviorInPlayMode = editor;
                NatureCalls.Input.ToiletingFx.ButtSplashChance = splash;
            }
        }

        [UnityTest]
        public IEnumerator PalaceHeldPaperSurvivesEscapeAndBothHandsRemainControllable()
        {
            var input=player.GetComponent<PlayerInput>();var appearance=player.GetComponent<PlayerAppearance>();
            var needs=player.GetComponent<PlayerNeeds>();var toilet=Object.FindFirstObjectByType<Toilet>();
            var paper=Object.FindFirstObjectByType<PaperRoll>();
            var mouse=InputSystem.AddDevice<Mouse>();var keyboard=InputSystem.AddDevice<Keyboard>();
            var settings=InputSystem.settings;var mode=settings.updateMode;var background=settings.backgroundBehavior;var editor=settings.editorInputBehaviorInPlayMode;
            settings.updateMode=InputSettings.UpdateMode.ProcessEventsManually;settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            void Keys(params Key[] keys){InputSystem.Update();InputState.Change(keyboard,new KeyboardState(keys));keyboard.MakeCurrent();}
            void Mouse(bool down,bool left,Vector2 delta=default){InputSystem.Update();var state=new MouseState{delta=delta};if(down)state=state.WithButton(left?MouseButton.Left:MouseButton.Right);InputState.Change(mouse,state);mouse.MakeCurrent();}
            try
            {
                var front=toilet.TargetCenter+toilet.SittingRotation*Vector3.forward*.8f;front.y=1.84f;Place(front,toilet.TargetCenter);
                Assert.That(toilet.Sit(player),Is.True);yield return new WaitForSeconds(.85f);
                appearance.SetPants(true);yield return new WaitForSeconds(.75f);
                foreach(bool left in new[]{false,true})
                {
                    input.enabled=false;input.CaptureMouse=false;input.enabled=true;Keys();Mouse(false,left);yield return null;
                    int required=left?4:2;
                    needs.MarkUnwiped(null);needs.SetPaperRequired(required);paper.ApplyUses(12);
                    Mouse(true,left);yield return null;Mouse(true,left,new Vector2(0,100));yield return null;
                    input.TryGetHand(left,out var contact,out _,out _);Mouse(false,left);yield return new WaitForSeconds(.55f);
                    paper.ApplySharedRest(contact+player.transform.forward*.045f,Quaternion.identity);Physics.SyncTransforms();
                    Mouse(true,left);yield return null;Mouse(true,left,new Vector2(0,100));yield return null;
                    Assert.That(input.HandTarget(left),Is.SameAs(paper));
                    Mouse(false,left);yield return null;Mouse(true,left);yield return null;Mouse(false,left);yield return new WaitForSeconds(.08f);
                    Assert.That(paper.PickedUpBy,Is.SameAs(player));
                    var holdingBone=paper.GetComponent<HeldItemVisual>().Visual.transform.parent;
                    var freeBone=new[]{PlayerAppearance.FindBone(appearance.ActiveAnimator,HumanBodyBones.LeftHand),PlayerAppearance.FindBone(appearance.ActiveAnimator,HumanBodyBones.RightHand)}.Single(b=>b!=holdingBone);
                    input.CaptureMouse=true;Keys(Key.Escape);yield return new WaitForSeconds(.1f);
                    Assert.That(paper.PickedUpBy,Is.SameAs(player),"Escape must not drop the held paper.");
                    var visual=paper.GetComponent<HeldItemVisual>().Visual;
                    Assert.That(visual.GetComponentsInChildren<Renderer>().All(r=>r.gameObject.layer==0),Is.True,"Escape must keep Palace paper visible instead of switching to the hidden legacy held-item layer.");
                    Assert.That(visual.transform.parent,Is.SameAs(holdingBone),"Escape must not bind the item to another arm.");
                    input.CaptureMouse=false;Keys();Mouse(false,left);yield return null;
                    Mouse(true,!left,new Vector2(0,70));yield return null;Mouse(true,!left);yield return new WaitForSeconds(.08f);
                    input.TryGetHand(!left,out var high,out _,out _);
                    Mouse(true,!left,new Vector2(0,-100));yield return null;Mouse(true,!left);yield return new WaitForSeconds(.08f);
                    input.TryGetHand(!left,out var low,out _,out _);
                    Assert.That(low.y,Is.LessThan(high.y-.06f),"The free hand can lower after Escape.");
                    Assert.That(Vector3.Distance(freeBone.position,low),Is.LessThan(.16f),"The visible free arm must not be overridden by the legacy held-item animation.");
                    Mouse(false,!left);yield return null;
                    Mouse(true,left);yield return new WaitForSeconds(.08f);Mouse(false,left);yield return null;
                    Assert.That(paper.PickedUpBy,Is.SameAs(player),"An unwiped short click never drops paper.");
                    Mouse(true,left);yield return new WaitForSeconds(.4f);
                    input.CaptureMouse=true;Keys(Key.Escape);yield return new WaitForSeconds(.1f);
                    input.CaptureMouse=false;Keys();Mouse(false,left);yield return null;
                    Assert.That(paper.RemainingUses,Is.EqualTo(12),"An interrupted partial hold consumes nothing.");
                    Mouse(true,left);yield return new WaitForSeconds(.5f);
                    Assert.That(paper.RemainingUses,Is.EqualTo(12),"Partial time is not carried into a fresh press.");
                    yield return new WaitForSeconds(.36f);
                    Assert.That(paper.RemainingUses,Is.EqualTo(11));Assert.That(needs.PaperRequired,Is.EqualTo(required-1));
                    yield return new WaitForSeconds((required-1)*.8f+.05f);
                    Assert.That(needs.Unwiped,Is.False);Assert.That(paper.RemainingUses,Is.EqualTo(12-required));
                    yield return new WaitForSeconds(.9f);
                    Assert.That(paper.RemainingUses,Is.EqualTo(12-required),"Continuing to hold after clean never wastes paper.");
                    Mouse(false,left);yield return null;Assert.That(paper.PickedUpBy,Is.SameAs(player));
                    Mouse(true,left);yield return null;Mouse(false,left);yield return null;
                    Assert.That(paper.PickedUpBy,Is.Null,"A fresh short click can put down paper once clean.");
                    if(left)
                    {
                        paper.ApplyUses(1);paper.Take(player);needs.MarkUnwiped(null);needs.SetPaperRequired(4);
                        Mouse(true,left);yield return new WaitForSeconds(1.7f);
                        Assert.That(paper.RemainingUses,Is.Zero);Assert.That(needs.PaperRequired,Is.EqualTo(3));
                        Assert.That(needs.Unwiped,Is.True,"Running out of paper does not award a clean state.");
                        yield return new WaitForSeconds(.9f);
                        Assert.That(needs.PaperRequired,Is.EqualTo(3),"Holding after exhaustion stops without completing more wipes.");
                        Mouse(false,left);yield return null;
                    }
                    if(paper.RemainingUses>0)paper.ApplySharedRest(front+Vector3.right*2,Quaternion.identity);
                }
            }
            finally
            {
                input.enabled=false;InputSystem.RemoveDevice(mouse);InputSystem.RemoveDevice(keyboard);
                settings.updateMode=mode;settings.backgroundBehavior=background;settings.editorInputBehaviorInPlayMode=editor;
            }
        }

        [UnityTest]
        public IEnumerator ToiletSeatsFitAllBodiesAndRejectBlockedRoutesAndConcurrentSitters()
        {
            var toilet=Object.FindFirstObjectByType<Toilet>();var appearance=player.GetComponent<PlayerAppearance>();
            var other=new GameObject("Competing sitter");var competing=other.AddComponent<Movement>();
            GameObject blocker=null;
            try
            {
                foreach(var body in new[]{PlayerBodyType.Swift,PlayerBodyType.Balanced,PlayerBodyType.Tall})
                {
                    appearance.SetBodyType(body);yield return null;
                    var front=toilet.TargetCenter+toilet.SittingRotation*Vector3.forward*.85f;front.y=1.84f;
                    Place(front,toilet.TargetCenter);
                    blocker=GameObject.CreatePrimitive(PrimitiveType.Cube);
                    blocker.transform.position=Vector3.Lerp(front,new Vector3(toilet.TargetCenter.x,front.y,toilet.TargetCenter.z),.5f)+Vector3.up*1.05f;
                    blocker.transform.localScale=new Vector3(.25f,1.2f,.25f);Physics.SyncTransforms();
                    Assert.That(toilet.Sit(player),Is.False,"A wall blocks the approach.");
                    Object.Destroy(blocker);yield return null;
                    Assert.That(toilet.Sit(player),Is.True,body.ToString());
                    Assert.That(toilet.Sit(competing),Is.False,"A reserved toilet cannot accept another player.");
                    yield return new WaitForSeconds(.85f);
                    var hips=PlayerAppearance.FindBone(appearance.ActiveAnimator,HumanBodyBones.Hips);
                    Assert.That(Vector3.Distance(hips.position,toilet.SittingPosition),Is.LessThan(.06f));
                    Assert.That(player.GetComponent<Posture>().State,Is.EqualTo(PostureState.Seated));
                    Assert.That(PlayerAppearance.FindBone(appearance.ActiveAnimator,HumanBodyBones.LeftFoot).position.y,Is.GreaterThan(1.77f),"Feet do not pierce the floor.");
                    CaptureWalkingPose("toilet-seated-"+body);
                    blocker=GameObject.CreatePrimitive(PrimitiveType.Cube);blocker.transform.position=front+Vector3.up*.9f;blocker.transform.localScale=new Vector3(4,1.8f,4);Physics.SyncTransforms();
                    Assert.That(toilet.Stand(player),Is.False,"All exit spaces are blocked.");
                    Assert.That(player.GetComponent<FurniturePose>().ExitPrompt,Does.Contain("受阻"));
                    Object.Destroy(blocker);yield return null;
                    Assert.That(toilet.Stand(player),Is.True);yield return new WaitForSeconds(.8f);
                    Assert.That(toilet.Occupant,Is.Null);Assert.That(player.GetComponent<CharacterController>().enabled,Is.True);
                }
            }
            finally{Object.Destroy(other);if(blocker!=null)Object.Destroy(blocker);}
        }

        [UnityTest]
        public IEnumerator PalaceWaterConservesTransfersAndSeparatesUncloggingFromCleaning()
        {
            var input=player.GetComponent<PlayerInput>();
            var plumbing=Object.FindFirstObjectByType<PlumbingSystem>();
            var bucket=Object.FindFirstObjectByType<Bucket>();
            var sink=Object.FindObjectsByType<Sink>(FindObjectsSortMode.None).First(s=>!s.IsBroken);
            var toilet=Object.FindFirstObjectByType<Toilet>();
            // 堵塞值归马桶的局部管所有（统一堵塞模型），测试也写那一份状态。
            void BlockToilet(float load){var local=toilet.Plumbing.Local;plumbing.Network.AddLoad(local,load-local.Load);toilet.Water.Load=local.Load;}
            bucket.Take(player);bucket.SetFilled(false);
            if(sink.SupplySwitch!=null)sink.SupplySwitch.ApplyShared(0,new SharedFacilityValue(1));
            var p=sink.transform.position+sink.transform.forward*.6f;p.y=1.84f;Place(p,sink.AimPoint);
            var context=new InteractionContext(player,0,false,null);
            Assert.That(WaterAction.CanHold(sink,new InteractionContext(player,0,false,null,true)),Is.False,"Busy players cannot continue water actions.");
            WaterAction.Advance(sink,context,0);for(int i=0;i<150;i++){Object.FindFirstObjectByType<PlumbingSystem>().Step(.01f);WaterAction.Advance(sink,context,.01f);}
            Assert.That(bucket.WaterLitres,Is.EqualTo(1.5f).Within(.01f));
            p=toilet.transform.position+toilet.transform.forward*.55f;p.y=1.84f;Place(p,toilet.TargetCenter);
            Assert.That(toilet.Perform(context),Is.True,"A short selection opens the tank cover.");
            toilet.Water.Tank=5.25f;
            float total=toilet.Water.Tank+bucket.WaterLitres;
            toilet.FillFrom(bucket,3);
            Assert.That(toilet.Water.Tank,Is.EqualTo(6));Assert.That(bucket.WaterLitres,Is.EqualTo(.75f).Within(.01f));
            Assert.That(toilet.Water.Tank+bucket.WaterLitres,Is.EqualTo(total).Within(.001f));
            Assert.That(toilet.Water.Load,Is.Zero,"Refilling does not unclog.");
            toilet.Water.Tank=6;toilet.Water.Pollution=100;BlockToilet(100);
            yield return null;
            var rotation=world.Camera.Output.transform.rotation;
            Assert.That(toilet.Flush(1),Is.True);
            Assert.That(toilet.Water.Load,Is.EqualTo(40));Assert.That(toilet.Water.Pollution,Is.Zero);
            yield return new WaitForSeconds(.2f);
            Assert.That(Quaternion.Angle(world.Camera.Output.transform.rotation,rotation),Is.LessThan(.01f),"Room movement does not rotate the player's camera.");
            var mess=Object.FindObjectsByType<Mess>(FindObjectsSortMode.None).First(m=>m.Kind==MessKind.Backflow);
            var point=mess.transform.position-Vector3.up*.11f;
            p=point+Vector3.forward*.55f;p.y=1.84f;Place(p,point);
            bucket.SetFilled(true);
            Assert.That(bucket.PourAt(player,point),Is.True,"The selected spill can be prewashed.");
            Assert.That(bucket.WaterLitres,Is.EqualTo(2));Assert.That(mess.Rinsed,Is.True);Assert.That(mess.gameObject.activeSelf,Is.True);
            bucket.ApplySharedRest(p+Vector3.right*2,Quaternion.identity);
            var mop=Object.FindFirstObjectByType<Mop>();mop.Take(player);
            Assert.That(input.BeginCleaning(mess),Is.True);
            input.ContinueCleaning(true,3.9f);Assert.That(mess.gameObject.activeSelf,Is.True);
            input.ContinueCleaning(true,.2f);Assert.That(mess.gameObject.activeSelf,Is.False);
            Assert.That(toilet.Water.Load,Is.EqualTo(40),"Mopping does not unclog the toilet.");
            mop.ApplySharedRest(p+Vector3.right*2,Quaternion.identity);
            var plunger=Object.FindFirstObjectByType<Plunger>();plunger.Take(player);
            p=toilet.transform.position+toilet.transform.forward*.6f;p.y=1.84f;Place(p,toilet.TargetCenter);
            BlockToilet(100);toilet.Water.Pollution=50;
            for(int i=0;i<4;i++){Assert.That(toilet.Plunge(player),Is.True);yield return new WaitForSeconds(.7f);}
            Assert.That(toilet.Water.Load,Is.Zero);Assert.That(toilet.Water.Pollution,Is.EqualTo(50),"Unclogging does not flush the contents.");
            Capture("water-and-unclogging");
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
            // This test jumps the clock after teleporting to a repair point. Keep observer
            // movement out of the wear test; it has its own dedicated regression below.
            round.SuspicionPerMeter = 0;
            var point=Object.FindObjectsByType<RepairPoint>(FindObjectsSortMode.None).First(p=>p.AffectedSink!=null);
            if(point.Plumbing!=null)point.Plumbing.ValveOpen=false;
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
        private void CaptureWalkingPose(string name)
        {
            var camera = world.Camera.Output;
            var eye = camera.transform.position;
            var view = camera.transform.rotation;
            int mask = camera.cullingMask;
            float oldField=camera.fieldOfView;
            var feet = player.transform.position;
            var offset = name.StartsWith("toilet-seated-") ? player.transform.forward*.9f+Vector3.up*1.35f : player.transform.right * 2.5f - player.transform.forward * .85f + Vector3.up * .8f;
            try
            {
                if(name.StartsWith("toilet-seated-"))camera.fieldOfView=75;
                camera.transform.SetPositionAndRotation(feet + offset, Quaternion.LookRotation(Vector3.up * .72f - offset));
                camera.cullingMask |= 1 << NatureCalls.Camera.CameraController.LocalBodyLayer;
                Capture(name);
            }
            finally
            {
                camera.transform.SetPositionAndRotation(eye, view);
                camera.cullingMask = mask;
                camera.fieldOfView=oldField;
            }
        }
    }
}
#endif
