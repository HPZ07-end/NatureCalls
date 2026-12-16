#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NatureCalls.Map;
using NatureCalls.Player;
using NatureCalls.Facility;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.Tests
{
    public sealed class PalaceTests
    {
        [UnityTearDown]
        public IEnumerator Unload()
        {
            Match.End();
            var scene=SceneManager.GetSceneByPath("Assets/Scenes/Palace.unity");
            if(!scene.isLoaded)yield break;
            if(SceneManager.sceneCount==1)SceneManager.CreateScene("Palace test cleanup");
            yield return SceneManager.UnloadSceneAsync(scene);
        }
        [UnityTest]
        public IEnumerator PalaceDoorsCanBeTargetedOpenedAndClosedFromBothSides()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Palace.unity",new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var input = player.GetComponent<PlayerInput>();
            input.enabled = false;
            var controller = player.GetComponent<CharacterController>();
            var doors = Object.FindObjectsByType<Door>(FindObjectsSortMode.None);
            Assert.That(doors.Length,Is.GreaterThan(2));
            Assert.That(GameObject.Find("Palace").GetComponentsInChildren<Transform>()
                .Where(t=>t.name=="Door").All(t=>t.GetComponentInParent<Door>()!=null),Is.True,
                "Every visible Palace door must have an interaction.");
            foreach (var door in doors)
            {
                foreach (int side in new[]{-1,1})
                {
                    foreach (bool open in new[]{false,true,false})
                    {
                        door.SetOpen(open);
                        var target = door.Panel.bounds.center;
                        target.y = door.transform.position.y + Movement.StandingEyeHeight;
                        var normal = door.Leaf.forward * side;
                        controller.enabled = false;
                        player.transform.position = target + normal*.65f - Vector3.up*Movement.StandingEyeHeight;
                        player.LookAt(target);
                        controller.enabled = true;
                        Physics.SyncTransforms();
                        Assert.That(InteractionRegistry.Resolve(new InteractionContext(player,0,false,null),player.ViewRay),
                            Is.SameAs(door),door.name+" crosshair, open="+open+", side="+side);
                        Assert.That(input.TryInteract(),Is.True,door.name);
                        Assert.That(door.IsOpen,Is.EqualTo(!open));
                        Assert.That(door.Panel.enabled,Is.True,"Open leaf stays aimable and collision follows the hinge.");
                        door.ApplyShared(0,new SharedFacilityValue((ushort)(open?1:0)));
                        Assert.That(door.IsOpen,Is.EqualTo(open),"Peer snapshot restores the door pose.");
                    }
                }
                controller.enabled = false;
                player.transform.position = door.transform.position + Vector3.up*10;
                controller.enabled = true;
                Assert.That(door.Perform(new InteractionContext(player,0,false,null)),Is.False,"Out of reach must be rejected.");
                door.SetOpen(door.InitiallyOpen);
            }
            Match.End();
        }

        [UnityTest]
        public IEnumerator PalaceTwinCurvedStairsConnectFoyerAndGallery()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Palace.unity",new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var world=Object.FindFirstObjectByType<Playground>();
            var player=world.OfflinePlayer;
            player.GetComponent<PlayerInput>().enabled=false;
            var controller=player.GetComponent<CharacterController>();
            var stairs=GameObject.Find("Palace").transform.Find("Entrance stairs");
            Assert.That(stairs.childCount,Is.EqualTo(2));
            foreach(float x in new[]{-3f,3f})
            {
                var flight=stairs.Find(x<0?"West stair":"East stair");
                Assert.That(flight.Cast<Transform>().Count(t=>t.name.StartsWith("Step ")),Is.EqualTo(12));
                controller.enabled=false;player.transform.SetPositionAndRotation(new Vector3(x,.04f,1.2f),Quaternion.identity);controller.enabled=true;
                Walk(player,new Vector3(x+Mathf.Sign(x)*1.32f,1.05f,3.8f));
                Walk(player,new Vector3(x,1.8f,5.9f));
                Walk(player,new Vector3(x,1.8f,8));
                float roomX=x<0?-13:14;
                Walk(player,new Vector3(roomX,1.8f,8));
                Assert.That(Physics.Raycast(player.ViewOrigin,Vector3.up,14),Is.True,"Rooms above stairs keep their ceilings.");
                Walk(player,new Vector3(x,1.8f,8));
                Walk(player,new Vector3(x,1.8f,5.9f));
                Walk(player,new Vector3(x+Mathf.Sign(x)*1.32f,1.05f,3.8f));
                Walk(player,new Vector3(x,0,1.2f));
            }
            Match.End();
        }

        private static void Walk(Movement player,Vector3 target)
        {
            for(int i=0;i<600;i++)
            {
                var delta=Vector3.ProjectOnPlane(target-player.transform.position,Vector3.up);
                if(delta.magnitude<.06f)break;
                var local=player.transform.InverseTransformDirection(Vector3.ClampMagnitude(delta*8,1));
                player.Move(new Vector2(local.x,local.z),.02f);
            }
            for(int i=0;i<20;i++)player.Move(Vector2.zero,.02f);
            Assert.That(Vector3.Distance(Vector3.ProjectOnPlane(player.transform.position-target,Vector3.up),Vector3.zero),Is.LessThan(.1f),"Blocked walking to "+target);
            Assert.That(player.transform.position.y,Is.EqualTo(target.y).Within(.12f),"Stair height at "+target);
        }

        [UnityTest]
        public IEnumerator PalaceHasCoveredZonesAndThePlayerCanWalkBothRoutes()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Palace.unity",new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var root=GameObject.Find("Palace").transform;
            var world=Object.FindFirstObjectByType<Playground>();
            Assert.That(world.Spawns.Length,Is.EqualTo(4));
            Assert.That(world.OfflinePlayer,Is.Not.Null);
            var roofs=root.GetComponentsInChildren<Transform>().Where(t=>t.name=="Ceiling").ToArray();
            Assert.That(roofs.Length,Is.EqualTo(33));
            foreach(var roof in roofs)
            {
                Assert.That(roof.GetComponent<Renderer>().enabled,Is.True);
                var floor=roof.parent.Find("Floor").GetComponent<Collider>().bounds;
                var crown=roof.GetComponent<Collider>().bounds.min.y;
                Assert.That(crown-floor.max.y,Is.GreaterThan(5.3f));
                var vault=root.Find("Palace art/"+roof.parent.name+"/Vault").GetComponentInChildren<MeshCollider>();
                var p=new Vector3(roof.position.x+.12f,floor.max.y+2,roof.position.z);
                Assert.That(vault.Raycast(new Ray(p,Vector3.up),out var center,14),Is.True,roof.parent.name);
                var side=p+Vector3.forward*(roof.GetComponent<Collider>().bounds.extents.z*.965f);
                Assert.That(vault.Raycast(new Ray(side,Vector3.up),out var edge,14),Is.True,roof.parent.name);
                Assert.That(center.point.y-edge.point.y,Is.GreaterThan(.2f),$"{roof.parent.name} center {center.point}, edge {edge.point}");
                Assert.That(Physics.Raycast(p,Vector3.down,3),Is.True,roof.parent.name);
                if(roof.parent.name=="Ballroom")Assert.That(center.point.y-floor.max.y,Is.EqualTo(13.5f).Within(.1f));
            }
            var player=world.OfflinePlayer;
            player.GetComponent<PlayerInput>().enabled=false;
            player.enabled=false;
            var controller=player.GetComponent<CharacterController>();
            foreach(var spawn in world.Spawns)
            {
                Assert.That(Physics.Raycast(spawn.position+Vector3.up,Vector3.down,1.2f),Is.True);
                Assert.That(Physics.CheckCapsule(spawn.position+Vector3.up*.35f,spawn.position+Vector3.up*1.5f,.29f),Is.False);
            }
            Assert.That(root.GetComponentsInChildren<LineRenderer>(true).Where(line=>line.GetComponentInParent<RepairPoint>()==null && line.GetComponentInParent<FixtureSwitch>()==null),Is.Empty,"Only facility effects may use lines; route markings must not appear.");
            Assert.That(root.Find("Audience patrol route"),Is.Null);
            Assert.That(root.Find("Service route"),Is.Null);
            foreach(var (name, points) in new[]
            {
                ("Audience", new[]{new Vector2(3,8),new Vector2(3,11),new Vector2(9.5f,11),new Vector2(9.5f,8),new Vector2(14,8),new Vector2(14,10),new Vector2(19.5f,10),new Vector2(19.5f,30),new Vector2(-19.5f,30),new Vector2(-19.5f,10),new Vector2(-13,10),new Vector2(-13,8),new Vector2(-9.5f,8),new Vector2(-3,8),new Vector2(3,8)}),
                ("West service", new[]{new Vector2(-19.5f,8),new Vector2(-19.5f,3),new Vector2(-25,3),new Vector2(-14,3)}),
                ("East service", new[]{new Vector2(19.5f,8),new Vector2(19.5f,3),new Vector2(25,3),new Vector2(15,3)}),
                ("State", new[]{new Vector2(0,30),new Vector2(0,37),new Vector2(14,37),new Vector2(14,46),new Vector2(14,37),new Vector2(0,37),new Vector2(0,46),new Vector2(-14,46),new Vector2(-14,37),new Vector2(-14,30)}),
                ("Service", new[]{new Vector2(-19.5f,24),new Vector2(-19.5f,30),new Vector2(19.5f,30),new Vector2(19.5f,25.5f),new Vector2(15,25.5f),new Vector2(15,20.5f),new Vector2(9.5f,20.5f),new Vector2(9.5f,30),new Vector2(6.5f,30),new Vector2(6.5f,20)})
            })
            {
                controller.enabled=false;
                player.transform.position=Waypoint(points[0]);
                controller.enabled=true;
                for(int i=1;i<points.Length;i++)
                {
                    var target=Waypoint(points[i]);
                    var delta=target-player.transform.position;
                    delta.y=0;
                    int steps=Mathf.CeilToInt(delta.magnitude/.12f);
                    var step=delta/steps;
                    for(int j=0;j<steps;j++)controller.Move(step+Vector3.down*.08f);
                    var actual=player.transform.position;
                    Assert.That(actual.y,Is.EqualTo(target.y).Within(.16f),name+" height at waypoint "+i);
                    actual.y=target.y;
                    Assert.That(Vector3.Distance(actual,target),Is.LessThan(.15f),name+" waypoint "+i);
                }
            }

            static Vector3 Waypoint(Vector2 p) => new Vector3(p.x,1.84f,p.y);
            // The outer wall must also stop the real controller.
            controller.enabled=false;player.transform.position=new Vector3(0,.04f,1);controller.enabled=true;
            for(int i=0;i<40;i++)controller.Move(new Vector3(0,-.01f,-.1f));
            Assert.That(player.transform.position.z,Is.GreaterThan(.3f));
            Match.End();
        }
    }
}
#endif
