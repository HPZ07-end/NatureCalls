#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Player;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using PlayerInput=NatureCalls.Input.PlayerInput;

namespace NatureCalls.Tests
{
    public sealed class RepairPointTests
    {
        [UnityTearDown]
        public IEnumerator Unload()
        {
            Match.End();
            var scene=SceneManager.GetSceneByPath(PalaceBuilderPath);
            if(!scene.isLoaded)yield break;
            if(SceneManager.sceneCount==1)SceneManager.CreateScene("Repair test cleanup");
            yield return SceneManager.UnloadSceneAsync(scene);
        }
        private static void Place(Movement player,Vector3 point)
        {
            var controller=player.GetComponent<CharacterController>();controller.enabled=false;
            player.transform.position=point+Vector3.forward*.7f-Vector3.up*Movement.StandingEyeHeight;
            player.LookAt(point);controller.enabled=true;Physics.SyncTransforms();
        }
        [UnityTest]
        public IEnumerator FaucetRequiresToolRunsProgressRestoresWaterAndReportsOnce()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(PalaceBuilderPath,new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player=Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var input=player.GetComponent<PlayerInput>();input.enabled=false;
            var point=Object.FindObjectsByType<RepairPoint>(FindObjectsSortMode.None).First(p=>p.name=="FaucetPoint" && p.AffectedSink.transform.parent.name=="WC");
            Assert.That(point.Break(),Is.True);
            point.enabled=false;point.enabled=true;
            Place(player,point.AimPoint);
            Assert.That(point.State,Is.EqualTo(RepairState.Broken));
            Assert.That(point.FaultVisual.activeSelf,Is.True);
            var context=new InteractionContext(player,0,false,null);
            var sink=point.AffectedSink;
            point.Plumbing.ValveOpen=false;
            Assert.That(sink.Plumbing.InletFault,Is.True);
            Assert.That(sink.IsBroken,Is.False);
            Assert.That(point.Perform(context),Is.False,"No wrench cannot start.");
            var wrench=Object.FindFirstObjectByType<Wrench>();wrench.Take(player);
            int events=0;point.Completed+=_=>events++;
            // Physical fixture selection now opens a text menu. This test verifies the reusable repair contract.
            Assert.That(point.CanInteract(context),Is.True);
            Assert.That(point.Perform(context),Is.True,"Generic repair action; text selection has its own regression.");
            Assert.That(point.State,Is.EqualTo(RepairState.Repairing));
            point.Advance(point.Config.Duration*.4f);Assert.That(point.Progress,Is.EqualTo(.4f).Within(.02f));
            Assert.That(point.Perform(new InteractionContext(player,99,false,null)),Is.False,"Point already reserved.");
            point.Interrupt();Assert.That(point.State,Is.EqualTo(RepairState.Broken));Assert.That(point.Progress,Is.Zero);
            Assert.That(point.Perform(context),Is.True);point.Advance(point.Config.Duration);
            Assert.That(point.State,Is.EqualTo(RepairState.Normal));Assert.That(point.FaultVisual.activeSelf,Is.False);
            Assert.That(sink.IsBroken,Is.False);Assert.That(point.CompletionVisual.activeSelf,Is.True);
            Assert.That(point.CompletionCount,Is.EqualTo(1));Assert.That(events,Is.EqualTo(1));
            point.Advance(100);Assert.That(events,Is.EqualTo(1));
            var manager=GameObject.Find("Palace").GetComponent<RepairManager>();Assert.That(manager.CompletedRepairs,Is.EqualTo(1));
            Assert.That(point.Break(),Is.True);Assert.That(point.Perform(context),Is.True);
            point.ReleaseOwner(0);Assert.That(point.State,Is.EqualTo(RepairState.Broken));
            Assert.That(point.Perform(context),Is.True);wrench.Store(player.transform.position);point.Advance(.1f);
            Assert.That(point.State,Is.EqualTo(RepairState.Broken),"Losing the tool interrupts.");
            wrench.Take(player);Assert.That(point.Perform(context),Is.True);
            Place(player,point.AimPoint+Vector3.up*10);point.Advance(.1f);
            Assert.That(point.State,Is.EqualTo(RepairState.Broken),"Cannot repair from afar.");
            Match.End();
        }
        [UnityTest]
        public IEnumerator IndependentToiletPointsAndReadOnlyPeersUseTheSameConfigs()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(PalaceBuilderPath,new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var points=Object.FindObjectsByType<RepairPoint>(FindObjectsSortMode.None);
            var handle=points.Single(p=>p.name=="FlushHandlePoint");
            // Blockage now belongs to the bowl. The independent pipe repair is the inlet.
            var inlet=handle.Plumbing.InletRepair;
            var tank=points.Single(p=>p.name=="WaterTankPoint");
            Assert.That(inlet,Is.Not.Null);
            Assert.That(handle.Break(),Is.True);Assert.That(inlet.Break(),Is.True);Assert.That(tank.Break(),Is.True);
            Assert.That(handle.Config,Is.Not.SameAs(inlet.Config));
            handle.ApplyShared(0,new SharedFacilityValue((ushort)RepairState.Normal));
            Assert.That(inlet.State,Is.EqualTo(RepairState.Broken));Assert.That(tank.State,Is.EqualTo(RepairState.Broken));
            Assert.That(handle.AffectedToilet.IsBroken,Is.False,"Inlet and drain faults no longer disable sitting or the whole toilet.");
            tank.SetAuthority(false);
            Assert.That(tank.Break(),Is.False);
            tank.ApplyShared(0,new SharedFacilityValue((ushort)RepairState.Repairing,42));
            tank.ApplyShared(1,new SharedFacilityValue(32768));tank.Advance(100);
            Assert.That(tank.State,Is.EqualTo(RepairState.Repairing));Assert.That(tank.Progress,Is.EqualTo(.5f).Within(.001f));
            tank.ApplyShared(0,new SharedFacilityValue((ushort)RepairState.Normal));
            Assert.That(tank.FaultVisual.activeSelf,Is.False);
            Assert.That(points.Any(p=>p.Config.RequiredTool==RepairToolKind.Screwdriver),Is.True);
            Assert.That(points.Any(p=>p.name=="HearthPoint"),Is.True);
            Match.End();
        }
        private const string PalaceBuilderPath="Assets/Scenes/Palace.unity";
    }
}
#endif
