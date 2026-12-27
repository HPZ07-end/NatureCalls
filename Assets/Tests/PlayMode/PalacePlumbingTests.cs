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
            yield return Load();var system=Object.FindFirstObjectByType<PlumbingSystem>();system.enabled=false;
            var pipes=Object.FindObjectsByType<PipeNode>(FindObjectsSortMode.None);
            Assert.That(pipes.Count(p=>p.Bath),Is.EqualTo(1));Assert.That(pipes.Count(p=>p.Sink!=null),Is.GreaterThanOrEqualTo(2));
            foreach(var p in pipes){p.ValveOpen=false;p.Water.Volume=0;}
            var bath=pipes.Single(p=>p.Bath);
            bath.Water.Add(10,false);
            system.Step(5);
            Assert.That(bath.Water.Volume, Is.EqualTo(10));
            Assert.That(pipes.Where(p=>p!=bath).All(p=>p.Water.Volume==0), Is.True);
            system.SetAuthority(false);float before=bath.Water.Volume;system.Step(1);Assert.That(bath.Water.Volume,Is.EqualTo(before));
        }
        [UnityTest] public IEnumerator StoredTankFlushSurvivesSupplyFault()
        {
            yield return Load();var t=Object.FindFirstObjectByType<Toilet>();var p=t.Plumbing;
            p.ValveOpen=false;p.FloatRepair.Break();t.Water.Tank=6;t.Water.Pollution=100;
            Assert.That(t.IsBroken,Is.False);Assert.That(t.Flush(.6f),Is.True);Assert.That(t.Water.Tank,Is.EqualTo(3));
            Assert.That(p.FloatFault,Is.True);
        }
        [UnityTest] public IEnumerator MaintenanceEntryAdmitsOnlySwiftAndReturnsSafely()
        {
            yield return Load();var access=Object.FindObjectsByType<PalaceMaintenanceAccess>(FindObjectsSortMode.None).First(a=>a.DwarfOnly);
            var player=Object.FindFirstObjectByType<Playground>().OfflinePlayer;var cc=player.GetComponent<CharacterController>();
            foreach(var type in new[]{PlayerBodyType.Tall,PlayerBodyType.Balanced,PlayerBodyType.Swift})
            {
                player.GetComponent<PlayerAppearance>().SetBodyType(type);cc.enabled=false;player.transform.position=access.Upper.position;cc.enabled=true;Physics.SyncTransforms();
                Assert.That(access.CanInteract(new InteractionContext(player,0,false,null)),Is.EqualTo(type==PlayerBodyType.Swift));
                Assert.That(access.CanTraverse(player),Is.False,"Closed panel blocks traversal.");
            }
            Assert.That(access.Perform(new InteractionContext(player,0,false,null)),Is.True,"First selection opens the panel.");
            Assert.That(access.Open,Is.True);
            Assert.That(access.GetComponentsInChildren<PalaceMaintenanceHandle>().Any(h=>h.CanInteract(new InteractionContext(player,0,false,null))),Is.True,"Open panel retains an outside hand target.");
            Assert.That(access.TraverseGranted(player),Is.True,"Clear lower landing");yield return new WaitForSeconds(1.3f);
            Assert.That(access.GetComponentsInChildren<PalaceMaintenanceHandle>().Any(h=>h.CanInteract(new InteractionContext(player,0,false,null))),Is.True,"An inside hand target permits return.");
            Assert.That(player.IsCrawling,Is.True);Assert.That(cc.height,Is.EqualTo(.5f).Within(.01));
            Assert.That(access.TraverseGranted(player),Is.True,"Clear upper landing");yield return new WaitForSeconds(1.3f);
            Assert.That(player.transform.position.y,Is.GreaterThan(1.7f));Assert.That(access.Open,Is.False,"Panel closes after returning.");
        }
        [UnityTest] public IEnumerator MaintenanceHasOnePanelAndSealedBoundaryAndHiddenGreyboxFloors()
        {
            yield return Load();
            var root=GameObject.Find("Palace").transform;
            var entries=Object.FindObjectsByType<PalaceMaintenanceAccess>(FindObjectsSortMode.None).Where(a=>a.DwarfOnly).ToArray();
            Assert.That(entries.Length,Is.EqualTo(1));Assert.That(entries[0].ManualPanel,Is.True);
            Assert.That(entries[0].ClosedPanel.enabled,Is.True);
            Assert.That(root.GetComponentsInChildren<Renderer>().Where(r=>r.name=="Floor" && r.transform.parent!=null && r.transform.parent.parent==root).All(r=>!r.enabled),Is.True,"Structural grey floors never render over finished floors.");
            foreach(var from in new[]{new Vector3(0,1.1f,20),new Vector3(4,1.1f,23),new Vector3(8.8f,1.1f,23),new Vector3(6,1.1f,26)})
                foreach(var direction in new[]{Vector3.left,Vector3.right,Vector3.forward,Vector3.back,Vector3.up,Vector3.down})
                    Assert.That(Physics.Raycast(from,direction,30,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore),Is.True,"Closed shell: "+from+" / "+direction);
        }
        [UnityTest] public IEnumerator BlockageStaysAtOneToilet()
        {
            yield return Load();
            var t = Object.FindFirstObjectByType<Toilet>();
            t.AddBlockage(100);
            Assert.That(t.Blocked, Is.True);
            Assert.That(t.IsBackflow, Is.False);
            Assert.That(Object.FindObjectsByType<PipeNode>(FindObjectsSortMode.None).All(n => n.Spilled == 0), Is.True);
        }
    }
}
#endif
