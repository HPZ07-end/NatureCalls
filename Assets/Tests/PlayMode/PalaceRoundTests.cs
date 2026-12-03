#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Network;
using NatureCalls.Player;
using NatureCalls.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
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
            Assert.That(MatchContext.Versus,Is.False);Assert.That(Object.FindFirstObjectByType<VersusHud>(),Is.Null);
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
