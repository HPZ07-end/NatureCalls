#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Player;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace NatureCalls.Tests
{
    public sealed class PrisonGameplayTests
    {
        const string PathName = "Assets/Scenes/Prison.unity";
        Playground world;
        Prison map;
        Movement player;
        Prison.Cell cell;
        [UnitySetUp] public IEnumerator Load()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(PathName,new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            map = Prison.Current;
            world = map.GetComponent<Playground>();
            player = world.OfflinePlayer;
            player.GetComponent<Input.PlayerInput>().enabled = false;
            player.GetComponent<PlayerAppearance>().SetBodyType(PlayerBodyType.Balanced);
            cell = map.Find(player);
            Assert.AreEqual(Escape.Playing,map.State.Result);
            Assert.AreEqual(7,Object.FindObjectsByType<Toilet>(FindObjectsSortMode.None).Length);
            Assert.IsTrue(map.Rules.PlayerPush);
        }
        [UnityTearDown] public IEnumerator Unload()
        {
            Match.End();
            SceneManager.CreateScene("Prison gameplay cleanup");
            var scene = SceneManager.GetSceneByPath(PathName);
            if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            else if (SceneManager.GetSceneByPath(Match.DressingRoomScenePath).isLoaded)
                yield return SceneManager.UnloadSceneAsync(Match.DressingRoomScenePath);
        }
        void Place(float x,float z,Vector3 direction)
        {
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.SetPositionAndRotation(new Vector3(x,.025f,z),Quaternion.LookRotation(direction));
            controller.enabled = true;
            Physics.SyncTransforms();
        }
        void E() => map.Request(player,true,false);
        void Hold(float duration)
        {
            map.Request(player,false,true);
            map.Advance(duration);
            map.Request(player,false,false);
        }
        int Count(MessKind kind) => world.Messes.Count(m => m && m.Kind == kind);
        void Spoon()
        {
            Place(2.2f,4.65f,Vector3.forward);
            E();
            Assert.IsTrue(cell.Spoon);
        }
        [UnityTest] public IEnumerator PrisonKeepsBodySignalsWithoutVersusCards()
        {
            yield return null;
            Assert.IsNotNull(Object.FindFirstObjectByType<UI.PrisonHud>());
            var shared = Object.FindFirstObjectByType<UI.VersusHud>();
            Assert.IsNotNull(shared);
            Assert.IsTrue(shared.GetComponent<Canvas>().enabled);
            Assert.IsNotNull(shared.transform.Find("Body"));
            Assert.IsNotNull(shared.transform.Find("Endurance pulse"));
            foreach (var name in new[] { "Tidiness", "Role", "Reveal", "End" })
                Assert.IsNull(shared.transform.Find(name), name);
        }

        [UnityTest] public IEnumerator SegmentsAndPainUseDifferentSignals()
        {
            var original = UI.VersusHudFeed.Transit;
            try
            {
                UI.VersusHudFeed.Transit = _ => new BowelState(0xfff0000ffff0ff00UL, 66, 6, false);
                yield return Shot("bowel");
                var gauge = Object.FindFirstObjectByType<UI.IntestineGauge>();
                Assert.Greater(gauge.rectTransform.rect.width, 150);
                var pain = gauge.transform.parent.Find("Pain");
                Assert.IsFalse(pain.gameObject.activeSelf);
                UI.VersusHudFeed.Transit = _ => new BowelState(ulong.MaxValue, 130, 0, true);
                yield return Shot("pain");
                Assert.IsTrue(pain.gameObject.activeSelf);
                Assert.AreEqual(1f,gauge.Fill);
            }
            finally { UI.VersusHudFeed.Transit = original; }
        }

        [UnityTest] public IEnumerator DigAndScatter()
        {
            yield return Shot("hud");
            Spoon();
            Place(3,4.63f,Vector3.right);
            E();
            Assert.IsFalse(cell.Poster.gameObject.activeSelf);
            for (int i=0;i<5;i++) Hold(1.2f);
            Assert.AreEqual(1,Count(MessKind.Rubble));
            player.SetPitch(35);
            yield return Shot("dig");
            for (int i=5;i<40;i++) Hold(1.2f);
            Assert.IsTrue(cell.Wall.Open);
            Assert.IsFalse(cell.Wall.transform.Find("Intact").gameObject.activeSelf);
            Assert.AreEqual(8,Count(MessKind.Rubble));
            E();
            Assert.AreEqual(1,cell.Pocket.Count);
            Place(4.6f,1.95f,Vector3.forward);
            player.GetComponent<Gait>().Tick(1,true,false,.32f);
            map.Advance(.02f);
            Assert.Zero(cell.Pocket.Count);
            Assert.AreEqual(7,Count(MessKind.Rubble));
        }
        [Test] public void CallChecksOnlyInspectedGround()
        {
            Place(cell.Line.position.x,cell.Line.position.z,Vector3.forward);
            world.AddMess(MessKind.Rubble,new Vector3(2.5f,0,4.7f));
            world.AddMess(MessKind.Puddle,new Vector3(0,0,5));
            world.AddMess(MessKind.Dropping,new Vector3(0,0,13.5f));
            world.AddMess(MessKind.Rubble,new Vector3(4.6f,0,1));
            world.AddMess(MessKind.Rubble,new Vector3(4.68f,0,5));
            world.AddMess(MessKind.Backflow,new Vector3(-18,0,10.5f));
            map.Advance(80);
            Assert.AreEqual(11,map.State.Alert);
        }
        [Test] public void CrouchingStepDropsOneStone()
        {
            cell.Pocket.Take(3);
            cell.Pocket.Take(3);
            player.SetCrouching(true);
            var gait = player.GetComponent<Gait>();
            gait.Tick(1,false,false,.32f);
            map.Advance(.02f);
            gait.Tick(1,false,false,.1f);
            map.Advance(.02f);
            Assert.AreEqual(1,cell.Pocket.Count);
            Assert.AreEqual(1,Count(MessKind.Rubble));
        }
        [UnityTest] public IEnumerator Absent()
        {
            Place(0,7,Vector3.forward);
            map.Advance(70);
            Assert.IsTrue(map.State.Calling);
            yield return Shot("roll-call");
            map.Advance(10);
            Assert.AreEqual(20,map.State.Alert);
        }
        [UnityTest] public IEnumerator HoldQReturnsToDressingRoom()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var settings = InputSystem.settings;
            var mode = settings.updateMode;
            var background = settings.backgroundBehavior;
            var editor = settings.editorInputBehaviorInPlayMode;
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;

            try
            {
                InputSystem.Update();
                InputState.Change(keyboard,new KeyboardState(Key.Q));
                keyboard.MakeCurrent();
                Assert.IsTrue(Input.InputReader.ExitHeld);
                var deadline = Time.realtimeSinceStartup + 6;
                while (!SceneManager.GetSceneByPath(Match.DressingRoomScenePath).isLoaded &&
                    Time.realtimeSinceStartup < deadline) yield return null;
                Assert.IsTrue(SceneManager.GetSceneByPath(Match.DressingRoomScenePath).isLoaded);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                settings.updateMode = mode;
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = editor;
            }
        }

        [UnityTest] public IEnumerator SeatRoutes()
        {
            var failures = new System.Collections.Generic.List<string>();
            var input = player.GetComponent<Input.PlayerInput>();

            foreach (var toilet in Object.FindObjectsByType<Toilet>(FindObjectsSortMode.None))
            {
                var front = toilet.SittingRotation * Vector3.forward;
                var start = toilet.TargetCenter + front * .86f;
                Place(start.x,start.z,-front);
                player.LookAt(toilet.TargetCenter);
                player.SetPitch(70);
                yield return new WaitForSeconds(.55f);
                bool entered = input.TryToilet();
                string id = toilet.transform.parent.name + "/" + toilet.name;
                if (!entered) { failures.Add(id+" entry"); continue; }
                float until = Time.time + .85f;
                do
                {
                    yield return null;
                    Assert.Zero(world.Camera.Output.cullingMask & (1 << NatureCalls.Camera.CameraController.LocalBodyLayer),id);
                } while (Time.time < until);
                var pose = player.GetComponent<FurniturePose>();
                var paper = toilet.GetComponentInChildren<PaperRoll>();
                if (pose.Toilet != toilet || !toilet.Contains(player)) failures.Add(id+" occupant");
                if (!paper.CanPickup(player)) failures.Add(id+" paper");
                if (!toilet.Stand(player)) { failures.Add(id+" exit"); break; }
                yield return new WaitForSeconds(.75f);
                Assert.IsTrue(player.GetComponent<CharacterController>().enabled);
                Assert.IsFalse(pose.Active);
            }
            Assert.IsEmpty(failures,string.Join(", ",failures));
        }

        [UnityTest] public IEnumerator Controls()
        {
            var exit = Object.FindObjectsByType<UI.MatchExit>(FindObjectsSortMode.None).Single();
            exit.Hold(true,.5f);
            Assert.AreEqual(.5f,exit.HoldProgress);
            exit.Hold(false,0);
            Assert.AreEqual(0,exit.HoldProgress);
            Assert.AreEqual(1.2f,map.Config.WalkSpeedScale);
            var input = player.GetComponent<Input.PlayerInput>();
            var appearance = player.GetComponent<PlayerAppearance>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            IEnumerator PressKey(Key key = Key.C)
            {
                InputSystem.Update();
                InputState.Change(keyboard,new KeyboardState(key));
                keyboard.MakeCurrent();
                yield return null;
                InputSystem.Update();
                InputState.Change(keyboard,new KeyboardState());
                yield return null;
            }
            var settings = InputSystem.settings;
            var mode = settings.updateMode;
            var background = settings.backgroundBehavior;
            var editor = settings.editorInputBehaviorInPlayMode;
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            void Mouse(Vector2 delta, bool left, bool right)
            {
                InputSystem.Update();
                var state = new MouseState { delta = delta };
                if (left) state = state.WithButton(MouseButton.Left);
                if (right) state = state.WithButton(MouseButton.Right);
                InputState.Change(mouse, state);
                mouse.MakeCurrent();
            }
            try
            {
                input.CaptureMouse = false;
                input.enabled = true;
                yield return null;
                yield return PressKey(Key.Space);
                Assert.IsTrue(player.Airborne, "Space jumps in prison");
                yield return new WaitForSeconds(1f);
                Assert.IsFalse(player.Airborne);
                Mouse(Vector2.zero,true,false); yield return null;
                Assert.IsFalse(input.TryGetHand(true,out _,out _,out _),"left");
                Mouse(Vector2.zero,false,false); yield return null;
                Mouse(Vector2.zero,false,true); yield return null;
                Assert.IsFalse(input.TryGetHand(false,out _,out _,out _),"right");
                Mouse(Vector2.zero,false,false); yield return null;
                Place(3.6f,4.9f,Vector3.forward);
                player.LookAt(cell.Toilet.TargetCenter);
                yield return null;
                yield return new WaitForSeconds(.55f);
                yield return Shot("approach");
                yield return PressKey();
                Assert.AreSame(player,cell.Toilet.Occupant,"sit");
                yield return new WaitForSeconds(.9f);
                Transit.Ready(player);
                var pose = player.GetComponent<FurniturePose>();
                var paper = cell.Toilet.GetComponentInChildren<PaperRoll>();
                yield return Shot("sitting");
                Assert.IsFalse(input.TryToilet(),"clothing");
                Mouse(Vector2.zero,true,true); yield return null;
                Mouse(new Vector2(0,-90),true,true); yield return null;
                Assert.IsTrue(appearance.PantsLowered,"pull");
                Mouse(Vector2.zero,false,false); yield return new WaitForSeconds(.8f);
                Assert.AreEqual(1,appearance.PantsAmount);
                yield return PressKey();
                Assert.IsTrue(input.IsToileting);
                yield return Shot("release");
                yield return new WaitForSeconds(5.1f);
                var needs = player.GetComponent<PlayerNeeds>();
                yield return Shot("after");
                Assert.IsTrue(input.Unwiped);
                Assert.AreEqual(1,cell.Toilet.BowlStools);
                yield return PressKey(Key.E);
                Assert.AreSame(paper,input.HeldItem);
                int uses = paper.RemainingUses;
                int required = needs.PaperRequired;
                InputSystem.Update();
                InputState.Change(keyboard,new KeyboardState(Key.F));
                yield return new WaitForSeconds(4);
                InputSystem.Update();
                InputState.Change(keyboard,new KeyboardState());
                yield return null;
                yield return PressKey(Key.E);
                yield return new WaitForSeconds(.9f);
                Mouse(Vector2.zero,true,true); yield return null;
                Mouse(new Vector2(0,90),true,true); yield return null;
                Mouse(Vector2.zero,false,false); yield return new WaitForSeconds(.8f);
                Assert.IsFalse(appearance.PantsLowered,"raise");
                yield return Shot("stood");
                Assert.IsFalse(input.Unwiped);
                Assert.AreEqual(uses-required,paper.RemainingUses);
                Assert.IsFalse(pose.Active);
                Assert.IsTrue(player.GetComponent<CharacterController>().enabled);
            }
            finally
            {
                input.enabled = false;
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                settings.updateMode = mode;
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = editor;
            }
        }

        [UnityTest] public IEnumerator FullToilet()
        {
            Place(3.6f,4.9f,Vector3.forward);
            var toilet = cell.Toilet;
            player.LookAt(toilet.TargetCenter);
            Assert.IsTrue(toilet.Contains(player));
            Assert.IsTrue(toilet.Sit(player));
            player.GetComponent<PlayerAppearance>().LowerPants();
            yield return new WaitForSeconds(.9f);
            Transit.Reserve(player);
            Assert.IsTrue(Input.PlayerInput.CanBeginToileting(player,toilet));
            var needs = player.GetComponent<PlayerNeeds>();
            Input.PlayerInput.ApplyResult(player,toilet,1,toilet.TargetCenter,false);
            Assert.AreEqual(0,needs.Bowel);
            Assert.AreEqual(1,toilet.BowlStools);
            Assert.AreEqual(0,toilet.Plumbing.Local.Load);
            Assert.IsTrue(needs.Unwiped);
            Assert.AreEqual(7,Object.FindObjectsByType<PaperRoll>(FindObjectsSortMode.None).Length);
        }
        [Test] public void FlushRubble()
        {
            Place(3.3f,4.8f,Vector3.forward);
            Assert.NotNull(cell.Toilet.Plumbing.Local);
            for (int i=1;i<=4;i++)
            {
                cell.Pocket.Take(3);
                E();
                Assert.Zero(cell.Pocket.Count);
                Assert.AreEqual(Mathf.Min(100,i*30),cell.Toilet.Plumbing.Local.Load);
            }
            Assert.IsTrue(cell.Toilet.IsBackflow);
            Assert.AreEqual(1,Count(MessKind.Backflow));
        }
        [Test] public void CartCleansAnotherPlayersLooseDepositButLeavesDryWaste()
        {
            Place(-2.5f,2.42f,Vector3.left);
            E();
            Assert.IsTrue(map.Driving(player));
            var cleaner = StoolOutput.AuthorOf(player);
            var other = new Author(cleaner.Id + 1);
            var portion = new Portion(other, StoolKind.Loose, 9);
            int Add() => world.AddPortion(MessKind.LooseStool, new Vector3(-3,0,2.42f), -1, player, portion);
            int events = 0;
            world.Cleaned += e =>
            {
                Assert.AreEqual(other, e.Portion.Author);
                Assert.AreEqual(cleaner, e.Cleaner);
                events++;
            };
            int dry = Add();
            world.Messes[dry].SetPortion(portion, Mess.Now - Portion.DrySeconds);
            int fresh = Add();
            Hold(1.3f);
            Assert.IsNull(world.Messes[fresh]);
            Hold(10);
            Assert.IsTrue(world.Messes[dry].Dry);
            Assert.AreEqual(1, map.State.Dirt);
            Assert.AreEqual(1, events);
        }

        [Test] public void BrushAndDrain()
        {
            Place(0,5.2f,Vector3.forward);
            world.AddMess(MessKind.Puddle,new Vector3(0,0,5.5f));
            Hold(5);
            Assert.AreEqual(1,Count(MessKind.Puddle));
            Hold(1);
            Assert.Zero(Count(MessKind.Puddle));
            var drain = Object.FindObjectsByType<Drain>(FindObjectsSortMode.None).Single(d => d.transform.parent.name == "Corridor");
            for (int i=0;i<5;i++)
            {
                Place(0,5.15f,Vector3.forward);
                map.Advance(.05f);
                world.AddMess(MessKind.Rubble,new Vector3(0,0,5.58f));
                Place(0,5.27f,Vector3.forward);
                map.Advance(.05f);
                Assert.AreEqual(i==4?1:0,Count(MessKind.Rubble));
            }
            Assert.IsTrue(drain.Pipe.HasDownstreamBlock);
        }
        [Test] public void Cart()
        {
            Place(-2.5f,2.42f,Vector3.left);
            E();
            Assert.IsTrue(map.Driving(player));
            for (int i=0;i<9;i++)
            {
                world.AddMess(MessKind.Puddle,new Vector3(-3,0,2.42f));
                Hold(2);
            }
            Assert.AreEqual(8,map.State.Dirt);
            Assert.AreEqual(1,Count(MessKind.Puddle));
            Assert.AreEqual(1,Count(MessKind.LooseStool));
            Place(0,5.1f,Vector3.forward);
            E();
            Assert.Zero(map.State.Dirt);
        }
        [TestCase(false)]
        [TestCase(true)]
        public void Collision(bool enabled)
        {
            var old = map.Rules;
            var rules = Object.Instantiate(old);
            map.Rules = rules;
            rules.PlayerPush = enabled;
            try
            {
                Place(0,5,Vector3.forward);
                var peer = Object.Instantiate(world.PlayerPrefab,new Vector3(0,.025f,5.65f),Quaternion.identity).GetComponent<Movement>();
                peer.SetControl(true);
                map.Register(peer,1);
                var target = map.Find(peer);
                target.Pocket.Take(3);
                var gait = peer.GetComponent<Gait>();
                gait.State.Impact(95);
                Physics.SyncTransforms();
                map.Push(cell,target,Vector3.forward);
                map.Advance(.01f);
                Assert.AreEqual(enabled,gait.Falling);
                Assert.AreEqual(enabled?1:0,Count(MessKind.Rubble));
                Assert.AreEqual(enabled,peer.transform.position.z>5.65f);
            }
            finally { map.Rules = old; Object.Destroy(rules); }
        }
        [UnityTest] public IEnumerator EscapeThroughMain()
        {
            Spoon();
            Place(-16.85f,10.5f,Vector3.left);
            player.RefreshVentPosture();
            Assert.IsTrue(player.IsCrawling);
            for (int i=0;i<30;i++) Hold(1.2f);
            Assert.IsTrue(map.Main.Open);
            Assert.AreEqual(1,Count(MessKind.Backflow));
            yield return Shot("crawl");
            var gait = new GaitDriver();
            for (int i=0;i<1400 && !map.Ended;i++)
            {
                gait.Move(player,Vector3.left);
                map.Advance(.02f);
            }
            Assert.AreEqual(Escape.Won,map.State.Result,player.transform.position.ToString());
            Assert.AreEqual(1,map.Escaped);
            Assert.IsTrue(Match.Frozen);
        }
        IEnumerator Shot(string name)
        {
            yield return null;
            yield return null;
            const string dir = "Artifacts/PrisonPreview";
            Directory.CreateDirectory(dir);
            var camera = world.Camera.Output;
            Assert.IsNotNull(Object.FindFirstObjectByType<UI.PrisonHud>());
            // Overlay canvases are not part of a camera render; move every root HUD canvas onto the camera
            // so the shot shows what the player sees (prison HUD plus the shared body gauges).
            var moved = new System.Collections.Generic.List<Canvas>();
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                moved.Add(canvas);
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = camera.nearClipPlane + .05f + .001f * (200 - canvas.sortingOrder);
            }
            Canvas.ForceUpdateCanvases();
            var rt = RenderTexture.GetTemporary(1280,720,24);
            var previous = RenderTexture.active;
            var image = new Texture2D(1280,720,TextureFormat.RGB24,false);
            try
            {
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = rt });
                RenderTexture.active = rt;
                image.ReadPixels(new Rect(0,0,1280,720),0,0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(dir,"gameplay-"+name+".png"),image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                Object.Destroy(image);
                foreach (var canvas in moved) if (canvas) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
        }
    }
}
#endif
