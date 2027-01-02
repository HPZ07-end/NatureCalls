#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.IO;
using NatureCalls.Archive;
using NatureCalls.Map;
using NatureCalls.Facility;
using NatureCalls.Player;
using NatureCalls.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using NUnit.Framework;

namespace NatureCalls.Tests
{
    public sealed class TutorialPlayTests
    {
        static IEnumerator Shot(string label,float delay=.22f)
        {
            yield return new WaitForSecondsRealtime(delay);
            string path=System.Environment.GetEnvironmentVariable("NATURECALLS_RUN_PATH");
            if(!Application.isBatchMode && !string.IsNullOrEmpty(path))ScreenCapture.CaptureScreenshot(Path.Combine(path,"tutorial-"+label+".png"));
            yield return null;yield return null;
        }
        [UnitySetUp] public IEnumerator Setup()
        {
            Match.End();ArchiveSaveService.Sandbox(new ArchiveProgress());
            ArchiveSaveService.Data.Grant("Stamp",false);
            yield return SceneManager.LoadSceneAsync(Match.DressingRoomScenePath);
            yield return null;
            var view=Object.FindFirstObjectByType<ArchiveController>();
            var actor=Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var rack=Object.FindFirstObjectByType<ToiletRollInteraction>();
            Assert.IsTrue(view.Open(rack,actor));
        }
        [UnityTearDown] public IEnumerator End()
        {
            if(TutorialJourney.Current)Object.Destroy(TutorialJourney.Current.gameObject);
            yield return null;
            var session=Network.Session.Instance;
            if(session && !session.Active)Object.Destroy(session.gameObject);
            Match.End();
            if(!SceneManager.GetSceneByName("Tutorial cleanup").isLoaded)SceneManager.CreateScene("Tutorial cleanup");
            var scene=SceneManager.GetActiveScene();
            if(scene.name!="Tutorial cleanup")yield return SceneManager.UnloadSceneAsync(scene);
            ArchiveSaveService.Sandbox(null);
        }
        static IEnumerator Wait(System.Func<bool> ready)
        {
            float end=Time.realtimeSinceStartup+18;
            while(Time.realtimeSinceStartup<end){if(ready())yield break;yield return null;}
            Assert.IsTrue(ready(),TutorialDirector.Active?TutorialDirector.Active.Hint:"loading");
        }
        static IEnumerator Enter(int chapter,int index=0)
        {
            var view=ArchiveController.Active;
            var l=Lesson.Book[chapter][index];
            view.ResumeLesson(l);
            yield return Shot("page-"+l.id,.6f);
            if(l.id=="key")yield return AnnalsScreenChecks.Capture("paper-");
            Assert.IsTrue(TutorialJourney.Offline);
            view.EnterLesson();
            Assert.IsTrue(TutorialJourney.Busy);
            if(index==0)yield return Shot("cross-"+l.id,.65f);
            yield return Wait(()=>!TutorialJourney.Busy && TutorialDirector.Active);
            yield return Shot("world-"+l.id);
            Assert.IsNull(Object.FindFirstObjectByType<ArchiveTracker>());
            Assert.IsTrue(Object.FindFirstObjectByType<Playground>().OfflinePlayer.Controlled);
            Controls.CaptureMouse=false;
            var t=TutorialDirector.Active;
            Debug.Log($"LESSON {l.id} {t.Hint} {t.Goal} spawn={t.GetComponent<Playground>().OfflinePlayer.transform.position}");
            Assert.IsNotEmpty(t.Hint);
            StringAssert.DoesNotContain("F2",t.Hint);
        }
        static IEnumerator Returned(int chapter)
        {
            yield return Wait(()=>!TutorialJourney.Current);
            yield return null; // Unity destroys the journey GameObject at the end of the frame.
            Assert.IsTrue(ArchiveController.Reading);
            Assert.IsNull(TutorialDirector.Active);
            Assert.IsNull(Object.FindFirstObjectByType<TutorialJourney>());
            Assert.AreEqual(chapter,ArchiveController.Active.Section);
            Assert.AreEqual(1,ArchiveSaveService.Data.entries.Count);
            Assert.IsEmpty(ArchiveSaveService.Data.history);
        }
        static TutorialDirector T=>TutorialDirector.Active;
        static Playground World=>T.GetComponent<Playground>();
        static Movement Player=>World.OfflinePlayer;
        static Input.PlayerInput Controls=>Player.GetComponent<Input.PlayerInput>();
        static InteractionContext Context=>new(Player,0,false,null,false,Player.ActiveHand);
        static void Move(Vector3 point,Vector3 aim)
        {
            var p=Player;p.SetControl(false);p.transform.position=point;p.SetControl(true);
            p.LookAt(aim);Physics.SyncTransforms();
        }
        static IEnumerator Goal(int step,int part=0)
        {
            yield return Wait(()=>T && T.Step==step && T.Part==part);
            yield return null;
        }
        static IEnumerator Stamp(string id,int ch)
        {
            yield return Wait(()=>Lesson.Book[ch][0].Progress.Finished);
            yield return Shot(id+"-result");
            yield return Wait(()=>TutorialJourney.Busy);
            if(!Application.isBatchMode){yield return Wait(()=>ArchiveController.Reading);yield return Shot(id+"-return",.44f);}
            yield return Returned(ch);
            yield return Shot(id+"-stamp");
        }
        [UnityTest] public IEnumerator ResumeAndRebuild()
        {
            yield return Enter(0);
            var walk=T.Goal.Value;Move(walk,walk+Vector3.forward);
            yield return Goal(1);
            TutorialJourney.Current.Back();
            yield return Returned(0);
            Assert.False(Lesson.Book[0][0].Progress.Finished);
            yield return Enter(0);
            yield return Goal(1);
            var old=T;
            TutorialJourney.Current.Retry(1);
            yield return Wait(()=>!TutorialJourney.Busy && T!=old && T && T.Step==1 && T.Goal.HasValue);
            Assert.False(Controls.HeldItem);
            TutorialJourney.Current.Back();
            yield return Returned(0);
        }
        [UnityTest] public IEnumerator Film()
        {
            string root=System.Environment.GetEnvironmentVariable("NATURECALLS_RUN_PATH");
            if(Application.isBatchMode || string.IsNullOrEmpty(root))Assert.Ignore("Requires rendered Game View");
            var view=ArchiveController.Active;
            view.ResumeLesson(Lesson.Book[3][0]);
            yield return new WaitForSecondsRealtime(.7f);
            var dir=Directory.CreateDirectory(Path.Combine(root,"film")).FullName;
            int n=0;float start=Time.realtimeSinceStartup,last=start;
            bool entered=false;
            using var output=new StreamWriter(Path.Combine(dir,"frames.txt"));
            while(Time.realtimeSinceStartup-start<7)
            {
                yield return new WaitForEndOfFrame();
                float now=Time.realtimeSinceStartup;
                if(now-last<.067f)continue;
                if(n>0)output.WriteLine("duration "+(now-last).ToString("F4",System.Globalization.CultureInfo.InvariantCulture));
                last=now;
                var shot=ScreenCapture.CaptureScreenshotAsTexture();
                string name=$"f-{n++:D4}.jpg";
                File.WriteAllBytes(Path.Combine(dir,name),shot.EncodeToJPG(80));Object.Destroy(shot);
                output.WriteLine("file "+name);
                if(!entered && now-start>2){view.EnterLesson();entered=true;}
            }
            yield return Wait(()=>T && !TutorialJourney.Busy);
            TutorialJourney.Current.Back();
            yield return Returned(3);
        }
        [UnityTest] public IEnumerator Foundation()
        {
            yield return Enter(0);
            Controls.CaptureMouse=false;
            var walk=T.Goal.Value;Move(walk,walk+Vector3.forward);
            yield return Goal(1);
            var mop=Object.FindObjectsByType<Mop>(FindObjectsSortMode.None).OrderBy(x=>(x.AimPoint-T.Goal.Value).sqrMagnitude).First();
            Assert.True(mop.Pickup(Player),mop.name);
            yield return Goal(1,1);
            yield return Shot("hands");
            Assert.True(Controls.ToggleActiveHand());yield return Goal(1,2);
            Assert.True(Controls.ToggleActiveHand());yield return Goal(1,3);
            mop.ReleaseAt(walk+Vector3.right,Quaternion.identity);
            yield return Goal(2);
            yield return Shot("transit",2.8f);
            yield return Goal(3);
            var seat=Object.FindObjectsByType<Toilet>(FindObjectsSortMode.None).OrderBy(x=>(x.TargetCenter-T.Goal.Value).sqrMagnitude).First();
            Move(walk,seat.TargetCenter);
            yield return null;
            yield return new WaitForSecondsRealtime(.45f);
            Player.LookAt(seat.TargetCenter);
            if(!seat.CanSit(Player))
            {
                var delta=seat.SittingPosition-Player.transform.position;delta.y=0;
                foreach(var hit in Physics.CapsuleCastAll(Player.transform.position+Vector3.up*.3f,Player.transform.position+Vector3.up*1.5f,.25f,delta.normalized,delta.magnitude))
                    Debug.Log("TRIAL obstruction "+hit.transform.name+" "+hit.transform.position);
            }
            Assert.True(Controls.TryToilet(),"sit "+seat.name+Player.transform.position+" can="+seat.CanSit(Player)+" air="+Player.Airborne+" clear="+FurniturePose.ClearRoute(Player,seat.SittingPosition,seat.transform)+" gait="+Player.GaitFalling+" target="+seat.TargetCenter);
            yield return Wait(()=>seat.SeatReady && Input.PlayerInput.CanBeginToileting(Player,seat));
            Assert.True(Controls.TryToilet(),"release");
            yield return Goal(3,2);
            var roll=Controls.WipePaper(seat);
            Assert.IsNotNull(roll);
            Assert.True(roll.Pickup(Player));
            yield return Goal(3,3);
            Assert.True(Input.PlayerInput.CanAutoWipe(Player));
            var settings=UnityEngine.InputSystem.InputSystem.settings;
            var routing=settings.editorInputBehaviorInPlayMode;
            var background=settings.backgroundBehavior;
            settings.editorInputBehaviorInPlayMode=UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior=UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            try
            {
                keyboard.MakeCurrent();
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.F));
                yield return Goal(3,4);
            }
            finally
            {
                UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);
                settings.editorInputBehaviorInPlayMode=routing;
                settings.backgroundBehavior=background;
            }
            Assert.True(seat.Stand(Player));
            yield return Goal(3,5);
            roll.ReleaseAt(walk+Vector3.left,Quaternion.identity);
            Assert.True(seat.Flush(.3f));
            yield return Goal(4);
            Assert.True(mop.Pickup(Player));
            yield return Goal(4,1);
            yield return Shot("sweep");
            var stain=World.Messes.Last(m=>m && m.Portion.Present);
            Player.LookAt(stain.transform.position);
            Assert.True(World.Clean(stain.Index,Player),"floor "+stain.transform.position);
            yield return Stamp("call",0);
        }
        [UnityTest] public IEnumerator Bell()
        {
            yield return Enter(1);
            var view=Object.FindFirstObjectByType<PalaceTaskView>();
            view.SelectRow(1);
            yield return Goal(1);
            var tasks=PalaceTaskManager.Current;
            foreach(var step in tasks.GetDefinition("BA-03").Steps)
            {
                if(!string.IsNullOrEmpty(step.ToolId))tasks.Supply("BA-03",step.ToolId).Take(Player);
                var target=(PalaceTaskObject)tasks.GetObject(step.ObjectId);
                var pos=target.transform.position;pos.y=target.GetComponentInParent<PalaceTaskStation>().FloorY;
                Move(pos,target.AimPoint);
                Assert.True(target.TryRule(step.RuleId,Context),step.RuleId);
            }
            tasks.Refresh();
            yield return Goal(2);
            var reward=Controls.LastReward;
            yield return Shot("reward");
            Assert.True(reward.Pickup(Player));
            yield return Goal(3);
            yield return Shot("bell",3);
            yield return Wait(()=>Player.GetComponent<Spray>().Phase==SprayPhase.Spraying);
            yield return Shot("spray",1);
            yield return Goal(4);
            reward.ReleaseAt(Player.transform.position+Vector3.right,Quaternion.identity);
            var mop=Object.FindObjectsByType<Mop>(FindObjectsSortMode.None).OrderBy(x=>(x.AimPoint-T.Goal.Value).sqrMagnitude).First();
            mop.Take(Player);yield return Goal(4,1);
            var stain=World.Messes.First(m=>m && (m.transform.position-T.Goal.Value).sqrMagnitude<.001f);
            Player.LookAt(stain.transform.position);
            Assert.True(World.Clean(stain.Index,Player));
            yield return Stamp("court",1);
        }
        [UnityTest] public IEnumerator PrisonDay()
        {
            yield return Enter(2);
            var jail=Prison.Current;
            yield return Goal(1);
            var line=jail.Line(0).position;
            Move(new Vector3(line.x,.025f,line.z),Vector3.forward);
            yield return Shot("check");
            yield return Goal(2);
            var pit=jail.Pits[0];
            Move(new Vector3(-1.5f,.025f,13.3f),pit.TargetCenter);
            Player.SetPitch(70);
            Assert.IsTrue(pit.IsOccupied,"peer");
            Assert.True(pit.GetComponent<PrisonSqueeze>().Perform(Context));
            yield return Goal(2,1);
            Assert.True(pit.Stand(Player));
            yield return Goal(3);
            var stain=World.Messes.Last(x=>x && x.Dry);
            Move(new Vector3(0,.025f,5.3f),stain.transform.position);
            yield return Shot("labor");
            Assert.True(World.Clean(stain.Index,Player));
            yield return Goal(4);
            Move(new Vector3(-1.5f,.025f,13.3f),pit.TargetCenter);
            Player.SetPitch(70);
            Assert.True(Controls.TryToilet());
            yield return Goal(4,1);
            yield return Wait(()=>Input.PlayerInput.CanBeginToileting(Player,pit));
            Assert.True(Controls.TryToilet());
            yield return Stamp("life",2);
        }
        [UnityTest] public IEnumerator Station()
        {
            yield return Enter(3);
            var pilot=Player.GetComponent<SpacePracticeNeeds>();
            var p=Player.transform.position;
            Player.MoveZeroGravity(Vector2.up,0,.25f);
            yield return Goal(0,1);
            Player.MoveZeroGravity(Vector2.zero,1,.3f);
            yield return Goal(0,2);
            Player.MoveZeroGravity(Vector2.zero,-1,.3f);
            yield return Goal(0,3);
            var rail=Object.FindObjectsByType<SpaceHandrail>(FindObjectsSortMode.None).OrderBy(x=>(x.AimPoint-T.Goal.Value).sqrMagnitude).First();
            Move(rail.AimPoint+Vector3.forward*.5f-Vector3.up,rail.AimPoint);
            Assert.True(rail.Perform(Context));
            yield return Goal(0,4);
            var flight=Player.GetComponent<SpaceHandrailFlight>();flight.ChargeFor(.9f);
            yield return null;flight.Launch();
            yield return Shot("flight");
            yield return Goal(1);
            Move(Player.transform.position+T.Goal.Value-Player.ViewOrigin,T.Goal.Value+Vector3.forward);
            yield return Goal(1,1);
            Assert.True(pilot.Urinate());
            yield return Goal(1,2);
            Assert.True(pilot.Relieve());
            yield return Goal(1,3);
            var power=SpacePowerConsole.Current;
            Move(Player.transform.position+power.AimPoint-Vector3.forward-Player.ViewOrigin,power.AimPoint);
            Assert.True(power.Perform(Context));
            yield return Wait(()=>power.Opened);
            Assert.True(power.Select(Player,SpaceDevice.A));
            Assert.True(power.Select(Player,SpaceDevice.Oxygen));
            power.Close();
            var station=Object.FindFirstObjectByType<SpaceOxygenStation>();
            Move(station.AimPoint+Vector3.back-Vector3.up,station.AimPoint);
            Assert.True(station.Perform(Context));Assert.True(station.Perform(Context));
            yield return Shot("oxygen");
            yield return Goal(2);
            Move(p,p+Vector3.forward);
            var vacuum=Object.FindFirstObjectByType<SpaceVacuum>();
            vacuum.PickupContainer.SetOpen(true);
            vacuum.Take(Player);
            yield return Goal(2,1);
            bool Remove()
            {
                var part=Object.FindObjectsByType<SpaceWasteBounce>(FindObjectsSortMode.None).First(x=>x.AirWeight>0);
                return part.GetComponentInParent<SpaceWaste>().SuctionPiece(part.transform,Player);
            }
            Assert.True(Remove());
            yield return Goal(2,2);vacuum.ReleaseAt(p,Quaternion.identity);
            Object.FindFirstObjectByType<SpaceBrush>().Take(Player);
            yield return Goal(2,3);
            yield return Shot("brush");
            yield return Wait(Remove);
            yield return Goal(3);
            var shelter=GameObject.Find("Emergency shelter");shelter.GetComponent<Door>().SetOpen(false);
            Move(shelter.transform.position+Vector3.up*.1f,shelter.transform.position+Vector3.forward);
            yield return Shot("shelter");
            yield return Stamp("orbit",3);
        }
        [UnityTest] public IEnumerator PagesAndExit([Values(0,1,2,3)] int chapter)
        {
            yield return Enter(chapter);
            if(chapter==3)yield return AnnalsScreenChecks.Capture("hud-");
            TutorialJourney.Current.Back();
            yield return Returned(chapter);
            Assert.False(Lesson.Book[chapter][0].Progress.Finished);
        }
        static IEnumerator RepairSink(Item wrench)
        {
            var settings=UnityEngine.InputSystem.InputSystem.settings;
            var routing=settings.editorInputBehaviorInPlayMode;
            var background=settings.backgroundBehavior;
            settings.editorInputBehaviorInPlayMode=UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior=UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            IEnumerator Press(UnityEngine.InputSystem.Key key)
            {
                Player.LookAt(T.Goal.Value);
                yield return null;
                yield return null;
                Controls.RefreshFocus();
                Debug.Log($"PIPE {key} feet={Player.transform.position} eye={Player.ViewOrigin} goal={T.Goal} focus={Controls.Focus} prompt={Controls.FocusPrompt} held={Controls.HeldItem}");
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(key));
                yield return null;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState());
                yield return null;
                yield return null;
            }
            try
            {
                keyboard.MakeCurrent();
                yield return Press(UnityEngine.InputSystem.Key.E);
                Assert.AreSame(wrench,Controls.HeldItem,T.Hint);
                yield return Goal(1);
                var valve=T.Highlight as PipeControl;
                Assert.IsTrue(valve && valve.Action==PipeAction.Valve,T.Hint);
                var pipe=valve.Pipe;
                var fault=pipe.InletRepair;
                Assert.IsTrue(pipe.Supplied && fault.State==RepairState.Broken);
                yield return Press(UnityEngine.InputSystem.Key.E);
                Assert.IsTrue(pipe.Repairer!=0 || !pipe.Supplied,T.Hint);
                yield return Wait(()=>!pipe.Supplied);
                yield return null;
                Assert.AreSame(fault,T.Highlight);
                yield return Press(UnityEngine.InputSystem.Key.F);
                Assert.IsTrue(pipe.Repairer!=0 || fault.State==RepairState.Repairing,T.Hint);
                yield return Wait(()=>fault.State==RepairState.Normal);
                Assert.AreEqual(1,fault.CompletionCount);
            }
            finally
            {
                UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);
                settings.editorInputBehaviorInPlayMode=routing;
                settings.backgroundBehavior=background;
            }
        }
        [UnityTest] public IEnumerator Exercises([Values(1,2,3)] int chapter)
        {
            for(int i=1;i<Lesson.Book[chapter].Length;i++)
            {
                yield return Enter(chapter,i);
                string id=Lesson.Book[chapter][i].id;
                if(id=="aed")
                {
                    var patient=Object.FindObjectsByType<SpacePracticeNeeds>(FindObjectsSortMode.None).Single(x=>x.LocalPatient);
                    Object.FindFirstObjectByType<SpaceAED>().Take(Player);
                    yield return Goal(1);
                    Player.LookAt(patient.transform.position+Vector3.up);
                    yield return null;
                    yield return null;
                    Assert.That(Object.FindFirstObjectByType<UI.HandBar>().Actions, Does.Contain("E use"));
                    var outline = Object.FindFirstObjectByType<UI.Crosshair>().Outline;
                    Assert.AreEqual(Color.white, outline.Color);
                    Assert.IsNotEmpty(outline.Renderers);
                    Assert.IsTrue(outline.Renderers.All(r => r.transform.IsChildOf(patient.transform)));
                    Assert.True(Controls.TryInteract(),"approach");
                    yield return Goal(2);
                    var panel=Controls.Rescue;Assert.NotNull(panel);
                    yield return Shot("pads");
                    for(int k=0;k<2;k++)
                    {
                        panel.Drag(SpaceRescuePanel.Pad(k).center,true,false);
                        panel.Drag(SpaceRescuePanel.Socket(k).center,false,true);
                    }
                    Assert.True(panel.Ready);
                    panel.Drag(SpaceRescuePanel.Confirm.center,true,false);
                    panel.Drag(SpaceRescuePanel.Confirm.center,false,true);
                    Assert.False(patient.Incapacitated);
                    yield return null;yield return null;
                    panel.Drag(SpaceRescuePanel.Confirm.center,true,false);
                    panel.Drag(SpaceRescuePanel.Confirm.center,false,true);
                }
                else if(id=="patch")
                {
                    var wall=Object.FindObjectsByType<SpaceWallRepair>(FindObjectsSortMode.None).Single(x=>x.Leaking);
                    wall.Hammer.Take(Player);Controls.ToggleActiveHand();wall.Plate.Take(Player);
                    yield return Goal(1);
                    Move(wall.AimPoint-Vector3.up,wall.AimPoint+Vector3.forward);
                    Assert.True(wall.AlignPlate(Context));
                    yield return Goal(2);
                    Assert.True(wall.Leaking);
                    Controls.ToggleActiveHand();
                    Assert.True(wall.Perform(Context));
                }
                else if(id=="short")
                {
                    var post=Prison.Current.Post.position;
                    Move(post,post+Vector3.forward);yield return Goal(1);
                    Prison.Current.Mop.Take(Player);yield return Goal(2);
                    Move(new Vector3(0,.025f,4.4f),T.Goal.Value);
                    Assert.True(World.Clean(World.Messes.Last(x=>x && x.Portion.Present).Index,Player));
                }
                else if(id=="death")
                {
                    var map=Prison.Current;var pot=map.Pot;
                    Assert.True(map.Caught(Player,pot.transform.position,new Core.Portion(StoolOutput.AuthorOf(Player),Core.StoolKind.Soft,30)));
                    yield return Goal(1);pot.Take(Player);
                    yield return Goal(2);Assert.True(pot.Perform(Context));
                    yield return Goal(3);pot.ApplySharedRest(Player.transform.position,Quaternion.identity);
                    Assert.True(map.Pull(Player));
                    yield return Goal(4);
                    for(int k=0;k<30&&!map.Day.TunnelOpen;k++)map.Dig(0);
                    yield return Goal(4,1);
                    Assert.True(map.Name(0,1));
                }
                else if(id=="pipe")yield return RepairSink((Item)T.Highlight);
                else
                {
                    var tool=Object.FindObjectsByType<Item>(FindObjectsSortMode.None).OrderBy(x=>(x.AimPoint-T.Goal.Value).sqrMagnitude).First();
                    Assert.True(tool.Pickup(Player),id+" "+tool.name);
                    yield return Goal(1);
                    if(id=="drink")Assert.True(((PalaceItem)tool).Use(Player,null,false));
                    if(id=="key")
                    {
                        var door=Object.FindObjectsByType<Door>(FindObjectsSortMode.None).OrderBy(x=>(x.AimPoint-T.Goal.Value).sqrMagnitude).First();
                        Move(door.transform.position,door.AimPoint);
                        Assert.True(((PalaceItem)tool).Use(Player,door,false));
                        yield return Goal(2);
                        Assert.True(((PalaceItem)tool).Use(Player,door,true));
                    }
                    if(id=="clog")
                    {
                        var toilet=Object.FindObjectsByType<Toilet>(FindObjectsSortMode.None).OrderBy(t=>(t.TargetCenter-T.Goal.Value).sqrMagnitude).First();
                        var point=toilet.transform.position+toilet.SittingRotation*Vector3.forward*.57f;
                        point.y=Player.transform.position.y;Move(point,toilet.TargetCenter);
                        Assert.True(toilet.Plunge(Player),toilet.WaterPrompt);
                        for(int k=0;k<12&&toilet.Blocked;k++)
                        {
                            toilet.Plunge(Player);yield return new WaitForSeconds(.33f);
                        }
                        Assert.False(toilet.Blocked);
                    }
                }
                yield return Wait(()=>Lesson.Book[chapter][i].Progress.Finished);
                TutorialJourney.Current.Back();
                yield return Returned(chapter);
            }
        }
    }
}
#endif
