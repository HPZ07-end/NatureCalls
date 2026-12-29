#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NatureCalls.Archive;
using NatureCalls.Map;
using NatureCalls.Facility;
using NatureCalls.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEditor.SceneManagement;

namespace NatureCalls.Tests
{
    public sealed class ArchivePlayTests
    {
        static IEnumerator Shot(string label,float delay=.38f)
        {
            yield return new WaitForSecondsRealtime(delay);
            var path=System.Environment.GetEnvironmentVariable("NATURECALLS_RUN_PATH");
            if(!string.IsNullOrEmpty(path)) ScreenCapture.CaptureScreenshot(Path.Combine(path,label+".png"));
            yield return null;yield return null;
        }
        [UnitySetUp] public IEnumerator Start()
        {
            Match.End();
            ArchiveSaveService.Sandbox(new ArchiveProgress());
            yield return null;
        }
        [UnityTearDown] public IEnumerator End()
        {
            var session=Network.Session.Instance;
            if(session)
            {
                if(session.Active)
                {
                    var leaving=session.LeaveAsync();
                    yield return new WaitUntil(()=>leaving.IsCompleted);
                }
                Object.Destroy(session.gameObject);
                yield return null;
            }
            Match.End();
            if (!SceneManager.GetSceneByName("Annals cleanup").isLoaded) SceneManager.CreateScene("Annals cleanup");
            foreach(var path in new[]{Match.DressingRoomScenePath,"Assets/Scenes/Prison.unity","Assets/Scenes/Palace.unity",MapCatalog.SpaceScene})
                if(SceneManager.GetSceneByPath(path).isLoaded)yield return SceneManager.UnloadSceneAsync(path);
            ArchiveSaveService.Sandbox(null);
        }
        [UnityTest] public IEnumerator AllCompartmentsReadAndRestore()
        {
            yield return SceneManager.LoadSceneAsync(Match.DressingRoomScenePath,LoadSceneMode.Single);
            yield return null;
            var world=Object.FindFirstObjectByType<Playground>();
            var actor=world.OfflinePlayer;
            var input=actor.GetComponent<Input.PlayerInput>();
            input.CaptureMouse=false;
            var racks=Object.FindObjectsByType<ToiletRollInteraction>(FindObjectsSortMode.None).OrderBy(r=>r.transform.position.x).ToArray();
            Assert.AreEqual(4,racks.Length);
            var ctx=new InteractionContext(actor,0,false,null);
            yield return Shot("01-room");
            for(int i=0;i<20;i++)
            {
                var rack=racks[i%4];
                var position=LobbySpawnPoint.ForSlot(i%4).transform.position;
                actor.SetControl(false);
                actor.transform.position=position+Vector3.forward*.72f+Vector3.left*.43f;
                actor.SetControl(true);
                yield return null;
                actor.LookAt(rack.AimPoint);
                Physics.SyncTransforms();
                input.RefreshFocus();
                Assert.AreSame(rack,input.Focus,"slot "+i+" · "+input.FocusPrompt);
                Assert.IsNull(rack.GetComponentInChildren<Item>());
                if(i==0)
                {
                    // Keep the camera pointed at the rack through the full water dwell period,
                    // even when a physical mouse moves over the Editor during Game View capture.
                    for(float t=0;t<.4f;t+=Time.unscaledDeltaTime)
                    {
                        actor.LookAt(rack.AimPoint);
                        input.RefreshFocus();
                        yield return null;
                    }
                    actor.LookAt(rack.AimPoint);
                    input.RefreshFocus();
                    Assert.AreSame(rack,input.Focus);
                    yield return Shot("02-prompt",0);
                    Assert.False(Object.FindFirstObjectByType<UI.ToiletLobby>().Focused);
                }
                var fov=world.Camera.Output.fieldOfView;
                Assert.True(rack.Perform(ctx));
                Assert.False(actor.Controlled);
                var view=ArchiveController.Active;
                Assert.False(rack.Perform(ctx));
                if(i==0)
                {
                    yield return Shot("03-index",1);
                    yield return AnnalsScreenChecks.Capture();
                    view.Chapter(1);
                    yield return Shot("04-winding",.31f);
                    yield return Shot("05-royal",.9f);
                    Assert.AreEqual(1,view.Section);
                    view.SelectPage(1,0);yield return Shot("05-guide",.9f);
                    view.SelectPage(1,1);yield return Shot("05-tasks",.9f);
                    view.SelectPage(1,2);yield return Shot("05-items",.9f);
                    view.Inspect("Stamp");
                    yield return null;
                    Assert.IsNull(ArchiveSaveService.Data.Get("Stamp"));
                    foreach(string key in new[]{"Turtle","Stamp","SpaceVacuum"})
                    {
                        ArchiveSaveService.Data.Grant(key,false);
                        view.Inspect(key); yield return Shot("06-"+key);
                        Assert.AreEqual(0,ArchiveSaveService.Data.Get(key).uses);
                        var preview=view.Preview;
                        float yaw=preview.Yaw;
                        preview.Turn(new Vector2(20,200));preview.Magnify(3);
                        Assert.AreNotEqual(yaw,preview.Yaw);
                        Assert.AreEqual(1.3f,preview.Zoom,.001f);
                        Assert.AreEqual(80,preview.Pitch);
                        preview.Reset();
                        Assert.AreEqual(1,preview.Zoom);
                    }
                    foreach(string key in new[]{"inmate","schedule","chart","sim","career","KI-07","tool.cloth","body","seat","BA-03","bells","Sprayer","sentence","alarm"})
                    {view.Inspect(key);yield return Shot("07-"+key);}
                    view.Chapter(4);yield return Shot("08-history",.9f);
                    view.SelectPage(4,1);yield return Shot("08-medals",.9f);
                }
                else if(i<4) yield return new WaitForSecondsRealtime(.79f);
                else yield return null;
                view.Close();
                yield return new WaitForSecondsRealtime(.65f);
                Assert.False(ArchiveController.Reading);
                Assert.True(actor.Controlled);
                Assert.True(world.Camera.Brain.enabled);
                Assert.That(world.Camera.Output.fieldOfView,Is.EqualTo(fov).Within(2));
                Assert.IsNull(GameObject.Find("Annals studio"));
            }
            Assert.True(racks[3].Perform(ctx));
            yield return SceneManager.LoadSceneAsync("Assets/Scenes/Prison.unity");
            Assert.False(ArchiveController.Reading);
        }
        [TestCase(1280,720),TestCase(1600,900),TestCase(1920,1080),TestCase(2560,1440),TestCase(1920,1200),TestCase(2520,1080)]
        public void PaperAndTabsFit(int w,int h)
        {
            float k=ArchiveController.Fit(w,h);
            Assert.LessOrEqual(1600*k,w+.01f);
            Assert.LessOrEqual(900*k,h+.01f);
            Assert.GreaterOrEqual(18*k,14);
        }

        [UnityTest] public IEnumerator RoomChangeClosesReader([Values(false,true)] bool leave)
        {
            yield return SceneManager.LoadSceneAsync(Match.DressingRoomScenePath);
            yield return null;
            var world=Object.FindFirstObjectByType<Playground>();
            var lobby=Object.FindFirstObjectByType<UI.LobbyController>();
            lobby.ServerRoomSource=()=>System.Threading.Tasks.Task.FromResult<(int[],string)>((new int[0],null));
            lobby.OpenCompartmentPanel();
            yield return new WaitForSecondsRealtime(1);
            lobby.PreferLan=true;lobby.CreateRoom();
            yield return null;yield return null;
            var room=Network.LobbyRoom.Current;
            Assert.IsNotNull(room);
            Assert.True(room.ServerAddMemberForTests(101,1,ready:true));
            room.SetReady(true);
            yield return null;
            lobby.CloseLobby();
            yield return new WaitForSecondsRealtime(.9f);
            var actor=world.Camera.Target;
            var rack=LobbySpawnPoint.ForSlot(0).transform.parent.GetComponentInChildren<ToiletRollInteraction>();
            actor.LookAt(rack.AimPoint);
            Assert.True(rack.Perform(new InteractionContext(actor,0,true,null)));
            yield return new WaitForSecondsRealtime(.8f);
            Assert.True(ArchiveController.Reading);
            Assert.False(TutorialJourney.Offline);
            ArchiveController.Active.ResumeLesson(Lesson.Book[0][0]);
            yield return null;
            ArchiveController.Active.EnterLesson();
            Assert.IsNull(TutorialJourney.Current);
            Assert.True(ArchiveController.Reading);
            if(leave)lobby.LeaveRoom();else room.RequestStart();
            yield return new WaitForSecondsRealtime(1);
            Assert.False(ArchiveController.Reading);
            if(!leave)
            {
                Assert.AreEqual(Network.LobbyPhase.Meeting,room.Phase.Value);
                Assert.True(world.Camera.Brain.enabled);
                Assert.True(actor.Controlled);
            }
            else
            {
                Assert.IsTrue(Network.LobbyRoom.Current==null);
                Assert.IsNotNull(world.Camera.Target);
            }
        }

        [UnityTest] public IEnumerator WheelAndEscapeBelongToPaper()
        {
            yield return SceneManager.LoadSceneAsync(Match.DressingRoomScenePath);
            yield return null;
            var actor=Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var input=actor.GetComponent<Input.PlayerInput>();input.CaptureMouse=false;
            var settings=InputSystem.settings;
            var before=settings.editorInputBehaviorInPlayMode;
            var background=settings.backgroundBehavior;
            settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard=InputSystem.AddDevice<Keyboard>();
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                var rack=LobbySpawnPoint.ForSlot(0).transform.parent.GetComponentInChildren<ToiletRollInteraction>();
                actor.LookAt(rack.AimPoint);
                yield return null;
                input.RefreshFocus();
                Assert.AreSame(rack,input.Focus);
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.E));
                yield return null;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                yield return new WaitForSecondsRealtime(.8f);
                var view=ArchiveController.Active;
                Assert.IsNotNull(view);
                float zoom=input.CameraZoom;
                float last=view.Position;
                for(int i=0;i<10;i++)
                {
                    InputSystem.QueueStateEvent(mouse,new MouseState{scroll=Vector2.down*120});
                    yield return null;
                    Assert.GreaterOrEqual(view.Position,last);
                    last=view.Position;
                }
                Assert.Greater(last,0);
                Assert.AreEqual(zoom,input.CameraZoom);
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Escape));
                yield return null;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                yield return new WaitForSecondsRealtime(.8f);
                Assert.False(ArchiveController.Reading);
                Assert.True(actor.Controlled);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);InputSystem.RemoveDevice(mouse);
                settings.editorInputBehaviorInPlayMode=before;
                settings.backgroundBehavior=background;
            }
        }

        [UnityTest] public IEnumerator PalaceGrantsAreNotPickups()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Palace.unity",new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var actor=Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            actor.GetComponent<Input.PlayerInput>().enabled=false;
            var save=ArchiveSaveService.Data;
            var turtle=PalaceItem.Grant(actor,2);
            Assert.NotNull(turtle);
            Assert.IsNull(save.Get("Turtle"));
            Assert.False(turtle.Use(actor,null,false));
            Assert.True(turtle.Pickup(actor));
            Assert.False(turtle.Pickup(actor));
            Assert.AreEqual(1,save.Get("Turtle").pickups);
            Assert.True(turtle.Use(actor,null,false));
            Assert.False(turtle.Use(actor,null,false));
            Assert.AreEqual(1,save.Get("Turtle").uses);
            Assert.IsNull(save.Get("medal4"));
            ArchiveTracker.Local(actor,"task:BA-01");
            ArchiveTracker.Local(actor,"task:BA-01");
            Assert.AreEqual(1,save.Get("BA-01").uses);
        }

        [UnityTest] public IEnumerator ProductionOnlyCreditsCompletedBatch()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(MapCatalog.SpaceScene,new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var round=Object.FindFirstObjectByType<SpacePracticeRound>();
            var save=ArchiveSaveService.Data;
            round.Advance(80);
            round.AddCollectedUrine(20);
            Assert.False(round.StartOxygenProduction());
            Assert.IsNull(round.RoutePower(SpaceDevice.A, SpaceDevice.Oxygen));
            Assert.True(round.StartOxygenProduction());
            Assert.False(round.StartOxygenProduction());
            Assert.IsNull(save.Get("oxygen"));
            round.Advance(3.1f);
            Assert.AreEqual(1,save.Get("oxygen").uses);
            Assert.AreEqual(4,save.Sum("SpaceMapV2Prototype",false).oxygen,.01);
            Assert.NotNull(save.Get("medal8"));
            Assert.IsNull(save.Get("medal10"));
        }

        [UnityTest] public IEnumerator PrisonRecordAndResult()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Prison.unity",new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var map=Prison.Current;
            var save=ArchiveSaveService.Data;
            Assert.AreEqual(1,save.Get("Lifer")?.pickups);
            yield return Shot("09-notification",.7f);
            map.Practise(Core.Rank.Detained);
            map.Practise(Core.Rank.Condemned);
            Assert.NotNull(save.Get("medal6"));
            map.Advance(491);
            yield return Shot("10-settlement",.6f);
            Assert.AreEqual(1,save.Sum("Prison",false).finishes);
            Assert.AreEqual(0,save.Sum("Prison",true).starts);
            Assert.IsNull(save.Get("medal0"));
        }
    }
}
#endif
