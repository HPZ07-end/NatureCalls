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
            Assert.IsTrue(rules.Gait && rules.OverviewCamera && rules.Clothing && rules.Full && rules.Network);
            Assert.AreEqual(RoundMode.Prison,rules.Round);
            Assert.AreEqual(2f,rules.GaitDifficulty);
            Assert.AreEqual(3f,rules.NeedsRateScale);
            Assert.IsNotNull(world.GetComponentInChildren<Facility.PlumbingSystem>());
            player=world.OfflinePlayer;
            Assert.IsNotNull(player);
            player.GetComponent<NatureCalls.Input.PlayerInput>().enabled=false;
            player.SetControl(true);
            controller=player.GetComponent<CharacterController>();
            posture=player.GetComponent<Posture>();
            Assert.Less(Vector3.Distance(player.transform.position,world.Spawns[0].position),.25f);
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
                foreach (var name in new[]{"Toilet","Sink","Door","Poster","RollCallLine","Mattress"})
                    Hook(cell+name);
                Trigger(cell+"Bounds");
                Assert.IsTrue(Hook(cell+"Bounds").GetComponent<BoxCollider>().bounds.Contains(spawn.position));
                Barrier(cell+"DigWall");
            }
            foreach (string path in new[]{"Latrine/Squat_1","Latrine/Squat_2","Latrine/Squat_3",
                "Latrine/Shower","Latrine/Drain","Corridor/Drain","GuardBooth/Speaker",
                "Laundry/MopCart","Laundry/Bucket","Laundry/ToothbrushRack","Sewer/Waste"})
                Hook(path);
            foreach (string path in new[]{"Yard/Bounds","Chase/Bounds","Sewer/Bounds","Sewer/Exit"})
                Trigger(path);
            Barrier("Sewer/BreakWall");
            Assert.AreEqual(LightType.Spot,Hook("GuardBooth/Searchlight").GetComponentInChildren<Light>().type);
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
                Reach(4.6f,1.95f);
                Assert.IsTrue(Hook("Yard/Bounds").GetComponent<BoxCollider>().bounds.Contains(player.transform.position+Vector3.up));
            }
        }

        [Test]
        public void VentDoesNotInterruptToiletingSquat()
        {
            controller.enabled=false;
            player.transform.position=new Vector3(-4.68f,.025f,10.5f);
            controller.enabled=true;
            posture.Set(PostureState.Squatting);
            Physics.SyncTransforms();
            Assert.IsTrue(MovementEffectRegistry.ForceCrawl(player));
            player.RefreshVentPosture();
            Assert.AreEqual(PostureState.Squatting,posture.State);
        }

        [TestCase(PlayerBodyType.Swift)]
        [TestCase(PlayerBodyType.Balanced)]
        [TestCase(PlayerBodyType.Tall)]
        public void CrouchFromEachBreachAndCrawlToGrate(PlayerBodyType body)
        {
            player.GetComponent<PlayerAppearance>().SetBodyType(body);
            for (int i=0;i<4;i++)
            {
                Spawn(i);
                var spawn=world.Spawns[i].position;
                int sign=spawn.x>0?1:-1;
                string cell="Cell_"+(i+1)+"/";
                Hook(cell+"Poster").gameObject.SetActive(false);
                Barrier(cell+"DigWall",true);
                player.SetCrouching(true);
                Assert.AreEqual(player.SquattingHeight,controller.height,.002f);
                Reach(sign*4.68f,spawn.z,PostureState.Squatting);
                Assert.IsFalse(player.HasStandingClearance());
                player.SetCrouching(false);
                Assert.AreEqual(PostureState.Squatting,posture.State,"Low ceiling must prevent standing");
                if (sign>0)
                {
                    Reach(4.68f,15.64f,PostureState.Squatting);
                    Reach(-4.68f,15.64f,PostureState.Squatting);
                }
                Reach(-4.68f,10.5f,PostureState.Crawling);
                Assert.AreEqual(body==PlayerBodyType.Swift?.50f:.85f,controller.height,.002f);
                Reach(-16.96f,10.5f,PostureState.Crawling);
                Assert.IsFalse(player.HasStandingClearance());
                if (i==0)
                {
                    var gait=new GaitDriver();
                    for (int step=0;step<60;step++) gait.Move(player,Vector3.left);
                    Assert.Greater(player.transform.position.x,-17.58f);
                    Barrier("Sewer/BreakWall",true);
                }
                Reach(-29.58f,10.5f,PostureState.Crawling);
                Assert.IsTrue(Hook("Sewer/Exit").GetComponent<BoxCollider>().bounds.Contains(player.transform.position+Vector3.up*.4f));
            }
        }
    }
}
#endif
