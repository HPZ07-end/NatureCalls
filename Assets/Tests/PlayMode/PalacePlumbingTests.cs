#if UNITY_EDITOR
using System.Collections;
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
namespace NatureCalls.Tests
{
    public sealed class PalacePlumbingTests
    {
        [UnityTearDown] public IEnumerator Cleanup(){Match.End();yield return null;}
        private IEnumerator Load()
        {
            Match.End();yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Palace.unity",new LoadSceneParameters(LoadSceneMode.Single));yield return null;
            Object.FindFirstObjectByType<Playground>().OfflinePlayer.GetComponent<NatureCalls.Input.PlayerInput>().enabled=false;
        }
        [UnityTest] public IEnumerator SharedNetworkConservesWaterAndIsolatesFailures()
        {
            yield return Load();var system=Object.FindFirstObjectByType<PalacePlumbing>();system.enabled=false;
            var pipes=Object.FindObjectsByType<PalacePipe>(FindObjectsSortMode.None);
            Assert.That(pipes.Count(p=>p.Bath),Is.EqualTo(1));Assert.That(pipes.Count(p=>p.Sink!=null),Is.GreaterThanOrEqualTo(2));
            foreach(var p in pipes){p.ValveOpen=false;p.Water.Volume=0;}
            var bath=pipes.Single(p=>p.Bath);bath.Water.Add(20,true);bath.DrainOpen=true;
            for(int i=0;i<100;i++)system.Step(.05f);
            float accounted=pipes.Sum(p=>p.Water.Volume+p.Spilled)+system.DischargedLitres;
            Assert.That(accounted,Is.EqualTo(20).Within(.001));
            bath.Water.Load=100;bath.Water.Add(2,false);system.Step(.05f);Assert.That(bath.Water.Volume,Is.EqualTo(12).Within(.001));
            bath.Water.Clear();Assert.That(bath.Water.Volume,Is.EqualTo(12).Within(.001));
            bath.Parent.Water.Load=100;Assert.That(bath.HasDownstreamBlock,Is.True);
            Assert.That(pipes.First(p=>p.Sink!=null && p.Parent!=bath.Parent).HasDownstreamBlock,Is.False);
            system.SetAuthority(false);float before=bath.Water.Volume;system.Step(1);Assert.That(bath.Water.Volume,Is.EqualTo(before));
        }
        [UnityTest] public IEnumerator StoredTankFlushSurvivesSupplyFaultAndDoesNotClearMain()
        {
            yield return Load();var t=Object.FindFirstObjectByType<Toilet>();var p=t.Plumbing;
            p.ValveOpen=false;p.FloatRepair.Break();p.Parent.Parent.Water.Load=100;t.Water.Tank=6;t.Water.Pollution=100;
            Assert.That(t.IsBroken,Is.False);Assert.That(t.PalaceFlush(.6f),Is.True);Assert.That(t.Water.Tank,Is.EqualTo(3));
            Assert.That(p.Parent.Parent.Water.Load,Is.EqualTo(100));Assert.That(p.FloatFault,Is.True);
        }
        [UnityTest] public IEnumerator MaintenanceEntryAdmitsOnlySwiftAndReturnsSafely()
        {
            yield return Load();var access=Object.FindObjectsByType<PalaceMaintenanceAccess>(FindObjectsSortMode.None).First(a=>a.DwarfOnly);
            var player=Object.FindFirstObjectByType<Playground>().OfflinePlayer;var cc=player.GetComponent<CharacterController>();
            foreach(var type in new[]{PlayerBodyType.Tall,PlayerBodyType.Balanced,PlayerBodyType.Swift})
            {
                player.GetComponent<PlayerAppearance>().SetBodyType(type);cc.enabled=false;player.transform.position=access.Upper.position;cc.enabled=true;Physics.SyncTransforms();
                Assert.That(access.CanTraverse(player),Is.EqualTo(type==PlayerBodyType.Swift));
            }
            Assert.That(access.TraverseGranted(player),Is.True,"Clear lower landing");yield return new WaitForSeconds(1.3f);
            Assert.That(player.IsCrawling,Is.True);Assert.That(cc.height,Is.EqualTo(.5f).Within(.01));
            Assert.That(access.TraverseGranted(player),Is.True,"Clear upper landing");yield return new WaitForSeconds(1.3f);
            Assert.That(player.transform.position.y,Is.GreaterThan(1.7f));
        }
        [UnityTest] public IEnumerator SharedRepairHasSingleWorkerAndPreservesIsolationAndStoredWater()
        {
            yield return Load();var p=Object.FindObjectsByType<PalacePipe>(FindObjectsSortMode.None).First(p=>p.Level==1);
            var port=p.GetComponentsInChildren<PalacePipeControl>().First(c=>c.Action==PalacePipeAction.Clear && !c.Internal);
            var player=Object.FindFirstObjectByType<Playground>().OfflinePlayer;var cc=player.GetComponent<CharacterController>();
            cc.enabled=false;player.transform.position=port.AimPoint+Vector3.back*.5f-Vector3.up*.65f;cc.enabled=true;Physics.SyncTransforms();
            Object.FindFirstObjectByType<Plunger>().Take(player);p.ValveOpen=false;p.CoverOpen=true;p.Water.Load=100;p.Water.Add(4,true);
            var c=new InteractionContext(player,0,false,null);
            Assert.That(port.Perform(c),Is.True);Assert.That(port.Perform(new InteractionContext(player,1,false,null)),Is.False);
            p.Advance(2);Assert.That(p.Progress,Is.GreaterThan(0));p.ReleaseOwner(0);Assert.That(p.Progress,Is.Zero);
            Assert.That(p.ValveOpen,Is.False);Assert.That(p.CoverOpen,Is.True);
            Assert.That(port.Perform(c),Is.True);p.Advance(20);Assert.That(p.Water.Load,Is.Zero);Assert.That(p.Water.Volume,Is.EqualTo(4));
        }
    }
}
#endif
