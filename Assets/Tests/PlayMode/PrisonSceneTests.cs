#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Map;
using NatureCalls.Player;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NatureCalls.Tests
{
    public sealed class PrisonSceneTests
    {
        const string Path="Assets/Scenes/Prison.unity";
        Playground world;
        Movement player;
        CharacterController controller;
        Posture posture;

        [UnitySetUp]
        public IEnumerator Load()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Path,new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            world=Object.FindFirstObjectByType<Playground>();
            Assert.IsNotNull(world);
            Assert.IsNotNull(world.Camera);
            Assert.AreEqual(4,world.Spawns.Length);
            var rules=MapRules.Current;
            Assert.AreSame(world.GetComponent<Prison>().Rules,rules);
            Assert.IsTrue(rules.Gait && rules.OverviewCamera && rules.Full && rules.Network);
            Assert.AreEqual(RoundMode.Prison,rules.Round);
            Assert.AreEqual(2f,rules.GaitDifficulty);
            Assert.AreEqual(1f,rules.NeedsRateScale);
            Assert.IsNotNull(world.GetComponentInChildren<Facility.PlumbingSystem>());
            player=world.OfflinePlayer;
            Assert.IsNotNull(player);
            player.GetComponent<NatureCalls.Input.PlayerInput>().enabled=false;
            player.SetControl(true);
            controller=player.GetComponent<CharacterController>();
            posture=player.GetComponent<Posture>();
            Assert.Less(Vector3.Distance(player.transform.position,world.Spawns[0].position),.25f);
            Prison.Current.enabled=false;
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Match.End();
            var scene=SceneManager.GetSceneByPath(Path);
            if (!scene.isLoaded) yield break;
            if (SceneManager.sceneCount==1) SceneManager.CreateScene("Prison test cleanup");
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        static Transform Hook(string path)
        {
            var node=GameObject.Find("/"+path);
            Assert.IsNotNull(node,path);
            return node.transform;
        }

        static void Trigger(string path)
        {
            var boxes=Hook(path).GetComponents<BoxCollider>();
            Assert.That(boxes.Length,Is.Positive,path);
            Assert.IsTrue(boxes.All(box=>box.enabled && box.isTrigger),path);
        }

        static void Barrier(string path,bool open=false)
        {
            var parent=Hook(path);
            var intact=parent.Find("Intact");
            var broken=parent.Find("Broken");
            Assert.IsNotNull(intact,path);
            Assert.IsNotNull(broken,path);
            Assert.IsTrue(intact.gameObject.activeSelf,path);
            Assert.IsFalse(broken.gameObject.activeSelf,path);
            Assert.IsFalse(intact.GetComponent<BoxCollider>().isTrigger);
            if (!open) return;
            intact.gameObject.SetActive(false);
            broken.gameObject.SetActive(true);
            Physics.SyncTransforms();
        }

        [Test]
        public void AnchorsAndInitialState()
        {
            for (int i=1;i<=4;i++)
            {
                string cell="Cell_"+i+"/";
                var spawn=Hook("Spawn_"+i);
                Assert.AreEqual(spawn,world.Spawns[i-1]);
                foreach (var name in new[]{"Door","RollCallLine","Mattress"}) Hook(cell+name);
                Trigger(cell+"Bounds");
                Assert.IsTrue(Hook(cell+"Bounds").GetComponent<BoxCollider>().bounds.Contains(spawn.position));
            }
            foreach (string path in new[]{"Latrine/Squat_1","Latrine/Squat_2","Latrine/Shower","Latrine/Gate","GuardBooth/Post",
                "GuardBooth/Speaker","Cell_4/Rope","Cell_4/Chamber pot","Laundry/Tools-Mop","Laundry/Tools-DrainAuger"}) Hook(path);
            foreach (string path in new[]{"Corridor/Bounds","Latrine/Bounds","Laundry/Bounds","Chase/Bounds"}) Trigger(path);
            Barrier("Cell_4/DigWall");
            Barrier("Latrine/Hole");
            Assert.AreEqual(LightType.Spot,Hook("GuardBooth/Searchlight").GetComponentInChildren<Light>(true).type);
            for (int i=1;i<=5;i++) Assert.IsNotNull(Hook("Lights/Fluorescent_"+i).GetComponent<Light>());
        }

        void Spawn(int index)
        {
            var spawn=world.Spawns[index];
            controller.enabled=false;
            posture.Set(PostureState.Standing);
            player.transform.SetPositionAndRotation(spawn.position,Quaternion.identity);
            controller.enabled=true;
            Physics.SyncTransforms();
        }

        void Reach(float x,float z,PostureState state=PostureState.Standing)
        {
            var gait=new GaitDriver();
            for (int i=0;i<1600;i++)
            {
                var p=player.transform.position;
                var delta=new Vector3(x-p.x,0,z-p.z);
                if (delta.magnitude<.046f)
                {
                    Assert.AreEqual(state,posture.State);
                    Assert.That(p.y,Is.InRange(-.12f,.18f));
                    return;
                }
                gait.Move(player,delta.normalized);
            }
            Assert.Fail($"Blocked going to ({x}, {z}) at {player.transform.position} in {posture.State}");
        }

        [Test]
        public void WalkFromEveryCellToSharedRooms()
        {
            for (int i=0;i<4;i++)
            {
                Spawn(i);
                Reach(0,world.Spawns[i].position.z);
                Reach(0,13.44f);
                Reach(0,1.95f);
                Reach(-2.3f,1.95f);
            }
        }

        [TestCase(PlayerBodyType.Swift)]
        [TestCase(PlayerBodyType.Balanced)]
        [TestCase(PlayerBodyType.Tall)]
        public void CrouchThroughTheTunnel(PlayerBodyType body)
        {
            player.GetComponent<PlayerAppearance>().SetBodyType(body);
            Spawn(3);
            Barrier("Cell_4/DigWall",true);
            Barrier("Latrine/Hole",true);
            player.SetCrouching(true);
            Reach(4.68f,9.51f,PostureState.Squatting);
            Assert.IsFalse(player.HasStandingClearance());
            Reach(4.68f,15.62f,PostureState.Squatting);
            Reach(-.5f,15.62f,PostureState.Squatting);
            Reach(-.5f,13.6f,PostureState.Squatting);
            Assert.IsTrue(player.HasStandingClearance());
        }
    }
}
#endif
