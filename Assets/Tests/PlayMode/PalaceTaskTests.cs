#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Player;
using NatureCalls.Tasks;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.Tests
{
    /// <summary>
    /// Executes every one of the 35 palace tasks through its real scene stations, tools and state objects.
    /// Each case covers: normal completion, incomplete state, wrong operation, reset and duplicate trigger.
    /// </summary>
    public sealed class PalaceTaskTests
    {
        public static IEnumerable<string> TaskIds()
        {
            yield return "BA-01"; yield return "BA-03"; yield return "BA-04"; yield return "BA-05";
            yield return "BA-06"; yield return "BA-07"; yield return "BA-08"; yield return "BA-09";
            yield return "KI-01"; yield return "KI-02"; yield return "KI-03"; yield return "KI-05";
            yield return "KI-06"; yield return "KI-07";
            yield return "DI-01"; yield return "DI-02"; yield return "DI-03"; yield return "DI-04"; yield return "DI-05";
            yield return "DI-06"; yield return "DI-07";
            yield return "BE-01"; yield return "BE-02"; yield return "BE-03"; yield return "BE-04"; yield return "BE-05";
            yield return "BE-06";
            yield return "HA-01"; yield return "HA-02"; yield return "HA-03"; yield return "HA-04"; yield return "HA-05";
            yield return "HA-06"; yield return "HA-07"; yield return "WG-01";
        }

        private Playground world;
        private Movement player;
        private PlayerInput input;
        private PalaceTaskManager manager;
        private InteractionContext Context => new InteractionContext(player, 0, false, null);

        private static void CaptureContact(string label, Vector3 eye, Vector3 target)
        {
            if (Environment.GetEnvironmentVariable("PALACE_PASS") != "contacts") return;
            const string folder = "Artifacts/PalaceReview/contacts";
            System.IO.Directory.CreateDirectory(folder);
            var camera = new GameObject("Contact review").AddComponent<UnityEngine.Camera>();
            var buffer = RenderTexture.GetTemporary(1024, 640, 24);
            var image = new Texture2D(buffer.width, buffer.height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                camera.enabled = false;
                camera.nearClipPlane = .06f;
                camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
                camera.targetTexture = buffer;
                camera.Render();
                RenderTexture.active = buffer;
                image.ReadPixels(new Rect(0,0,buffer.width,buffer.height),0,0);
                System.IO.File.WriteAllBytes($"{folder}/{label}.jpg",image.EncodeToJPG(94));
            }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(buffer);
                UnityEngine.Object.Destroy(camera.gameObject);
                UnityEngine.Object.Destroy(image);
            }
        }

        [Test]
        public void PalaceSeatDirectionsFaceTheRoomOrInstrument()
        {
            var art = GameObject.Find("Palace/Palace art").transform;
            var piano = art.Find("Central salon/Pianoforte");
            var bench = art.Find("Central salon/Bench");
            Assert.That(Vector3.Dot(piano.forward, (bench.position - piano.position).normalized), Is.GreaterThan(.99f));
            int checkedSeats = 0;
            foreach (var seat in art.GetComponentsInChildren<FurnitureSeat>())
            {
                var t = seat.transform;
                Vector3 expected = (t.parent.name, t.name) switch
                {
                    ("Central salon","Bench") => -piano.forward,
                    ("State dining","Throne") or ("Bathroom","Bench") => Vector3.left,
                    ("Entrance porch","Bench") => -Mathf.Sign(t.position.x) * Vector3.right,
                    ("Entrance hall","Bench") => Vector3.forward,
                    ("Winter garden","Bench") => Mathf.Sign(t.parent.Find("CoffeeTable").position.z - t.position.z) * Vector3.forward,
                    _ => Vector3.zero
                };
                if (expected == Vector3.zero) continue;
                Assert.That(Vector3.Dot(seat.PoseAnchor.forward, expected), Is.GreaterThan(.99f), t.parent.name + "/" + t.name);
                if (t.name == "Throne")
                {
                    var neighbour = t.position.z < 0 ? t.parent.Find("Worktable") :
                        ((PalaceTaskObject)manager.GetObject("di05_cart")).transform;
                    var gap = Mathf.Abs(t.position.z - neighbour.position.z) -
                        t.GetComponent<BoxCollider>().bounds.extents.z - neighbour.GetComponent<BoxCollider>().bounds.extents.z;
                    Assert.That(gap, Is.GreaterThan(.2f), neighbour.name);
                }
                checkedSeats++;
            }
            Assert.That(checkedSeats, Is.EqualTo(10));
            CaptureContact("north",new Vector3(16.9f,3.48f,1.2f),new Vector3(19.1f,2.78f,2.9f));
            CaptureContact("south",new Vector3(16.9f,3.48f,-1.45f),new Vector3(19.1f,2.78f,-3.5f));
        }

        [UnityTest]
        public IEnumerator CookwarePlacementAndThrowsStayOutsideTheStove()
        {
            AssignFiveIncluding("KI-02");
            var pot = (PlaceableItem)manager.Supply("KI-02","pot");
            var shape = pot.GetComponent<BoxCollider>();
            var stove = GameObject.Find("Palace/Palace art/Kitchen/Fireplace").GetComponent<BoxCollider>();
            var top = stove.bounds.center + Vector3.up * stove.bounds.extents.y;
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = stove.transform.position + Vector3.back * 1.3f + Vector3.up * .02f;
            controller.enabled = true;
            Physics.SyncTransforms();
            pot.Take(player);
            var ray = new Ray(player.ViewOrigin, top - player.ViewOrigin);
            HandPlacement.Trace(player, ray, HandPlacement.MaxDistance, out _, out var hit);
            Assert.That(hit?.collider, Is.EqualTo(stove), player.ViewOrigin.ToString());
            Assert.That(HandPlacement.TryCompute(pot, player, ray, hit, out var point, out var rotation, out var reason), Is.True, reason);
            pot.ReleaseAt(point, rotation);
            for (int scenario = 0; scenario < 3; scenario++)
            {
                if (scenario != 0)
                {
                    pot.Take(player);
                    pot.transform.rotation = Quaternion.Euler(0, scenario == 1 ? 90 : 180, 0);
                    var launch = top + Vector3.up * (scenario == 1 ? -.06f : .47f);
                    Assert.IsTrue(pot.ThrowWithVelocity(player, launch, Vector3.down * 8));
                }
                for (int frame = 0; frame < 20; frame++)
                {
                    yield return new WaitForFixedUpdate();
                    Assert.That(shape.bounds.min.y, Is.GreaterThanOrEqualTo(top.y - .02f), $"scenario {scenario}, frame {frame}");
                }
                Assert.That(shape.bounds.min.y, Is.EqualTo(top.y).Within(.02f));
                CaptureContact("pan"+scenario, new Vector3(13.38f,3.97f,25.86f), top);
                Assert.That(shape.bounds.min.z, Is.GreaterThan(stove.bounds.min.z));
                Assert.That(shape.bounds.max.z, Is.LessThan(stove.bounds.max.z));
            }
            pot.Take(player);
            pot.transform.rotation = Quaternion.Euler(0, 90, 0);
            Assert.IsTrue(pot.Drop(player, stove.bounds.center));
            Physics.SyncTransforms();
            Assert.That(shape.bounds.max.z, Is.LessThan(stove.bounds.min.z));
        }

        [UnitySetUp]
        public IEnumerator Load()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Palace.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
            world = UnityEngine.Object.FindFirstObjectByType<Playground>();
            Assert.That(world, Is.Not.Null);
            player = world.OfflinePlayer;
            input = player.GetComponent<PlayerInput>();
            input.enabled = false;
            manager = UnityEngine.Object.FindFirstObjectByType<PalaceTaskManager>();
            Assert.That(manager, Is.Not.Null, "PalaceTaskManager must exist in the Palace scene.");
        }

        [Test]
        public void GardenLoopAndTwoWayTraffic()
        {
            var body=player.GetComponent<CharacterController>();
            player.enabled=false;
            const float dt=1f/60;
            void StartAt(float x,float z)
            {
                body.enabled=false;
                player.transform.position=new Vector3(x,1.84f,z);
                body.enabled=true;
                Physics.SyncTransforms();
            }
            float Walk(params (float x,float z)[] path)
            {
                int frames=0;
                foreach(var (x,z) in path)
                {
                    var goal=new Vector3(x,1.8f,z);
                    for(int i=0;i<900;i++)
                    {
                        var delta=goal-player.transform.position;
                        delta.y=0;
                        if(delta.magnitude<.05f)break;
                        body.Move(Vector3.ClampMagnitude(delta,player.Speed*dt)+Vector3.down*.045f);
                        frames++;
                    }
                    Assert.Less(Vector3.Distance(goal,player.transform.position),.17f,$"{goal} from {player.transform.position}");
                }
                return frames*dt;
            }
            StartAt(-13,20);
            float garden=Walk((-13,31),(15,31),(15,25.6f));
            float indoor=Walk((15,24),(9.5f,24),(9.5f,11),(-9.5f,11),(-9.5f,14),(-13,14),(-13,20));
            Debug.Log($"GARDEN_LOOP dt={dt} speed={player.Speed} radius={body.radius} garden={garden:F2} indoor={indoor:F2}");
            var crowd=new GameObject("Blocked salon");
            try
            {
                crowd.transform.position=new Vector3(0,3,12);
                crowd.AddComponent<BoxCollider>().size=new Vector3(1,2.4f,12);
                Physics.SyncTransforms();
                Walk((-13,31),(15,31),(-13,31));
            }
            finally { UnityEngine.Object.DestroyImmediate(crowd); }
            foreach(float x in new[]{-3.7f,9.5f})
                foreach(float end in new[]{15f,-13f})
                    Walk((end,31),(x,31),(x,26.9f),(x,31));
            // Opposite-moving second capsule and a stationary gardener outside the two travel lanes.
            var other=new GameObject("Oncoming controller");
            var gardener=new GameObject("Watering controller");
            try
            {
                CharacterController Copy(GameObject go,float x,float z)
                {
                    go.transform.position=new Vector3(x,1.84f,z);
                    var c=go.AddComponent<CharacterController>();
                    c.radius=body.radius;
                    c.height=body.height;
                    c.center=body.center;
                    return c;
                }
                StartAt(-13,30.83f);
                var peer=Copy(other,15,31.84f);
                Copy(gardener,-3.5f,32.85f);
                Physics.SyncTransforms();
                for(int i=0;i<480;i++)
                {
                    var step=Vector3.right*(28f/480);
                    body.Move(step+Vector3.down*.045f);
                    peer.Move(-step+Vector3.down*.045f);
                }
                Assert.That(player.transform.position.x,Is.EqualTo(15).Within(.15f));
                Assert.That(peer.transform.position.x,Is.EqualTo(-13).Within(.15f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(other);
                UnityEngine.Object.DestroyImmediate(gardener);
            }
            Assert.That(NatureCalls.UI.PalaceRoundView.MapPosition(new Vector3(18,0,35)).y,
                Is.EqualTo(NatureCalls.UI.PalaceRoundView.MapHeight).Within(.01f));
        }

        [Test]
        public void GardenWateringIsUnorderedLocalAndOncePerPlant()
        {
            var task=AssignFiveIncluding("WG-01").GetTask("WG-01");
            var targets=task.Definition.Steps.Reverse().Select(s=>(PalaceTaskObject)manager.GetObject(s.ObjectId)).ToArray();
            PlaceNear(targets[0]);
            Assert.False(targets[1].TryRule("water",Context));
            int progress=0;
            var view=UnityEngine.Object.FindFirstObjectByType<PalaceTaskView>();
            foreach(var target in targets)
            {
                PlaceNear(target);
                var body=player.GetComponent<CharacterController>();
                body.enabled=false;
                player.transform.position-=Vector3.forward*.95f;
                body.enabled=true;
                Physics.SyncTransforms();
                var screen=new GameObject("Occlusion");
                try
                {
                    screen.transform.position=(player.ViewOrigin+target.AimPoint)*.5f;
                    screen.AddComponent<BoxCollider>().size=new Vector3(1,2,.05f);
                    Physics.SyncTransforms();
                    Assert.False(target.TryRule("water",Context),"Watered through a solid screen");
                    Assert.AreEqual(0,target.Value("Watered"));
                }
                finally { UnityEngine.Object.DestroyImmediate(screen); }
                Assert.True(target.TryRule("water",Context), target.ObjectId);
                Assert.False(target.TryRule("water",Context));
                manager.Refresh();
                view.Refresh();
                Assert.That(view.Rows.Single(r=>r.TaskId=="WG-01").NameText.text,Does.EndWith($"{++progress}/3"));
            }
            Assert.True(task.Completed);
            Assert.AreEqual(1,task.CompletionEvents);
            manager.ResetTask("WG-01");
            Assert.True(targets.All(t=>t.Value("Watered")==0));
        }

        [Test]
        public void CompactPalaceHasConnectedApproaches()
        {
            var root = GameObject.Find("Palace").transform;
            var floors = root.Cast<Transform>().Select(room => room.Find("Floor"))
                .Where(t => t).ToArray();
            Assert.AreEqual(16, floors.Length);
            // The double entrance starts closed. Test the accessible footprint in its open pose.
            foreach(var door in root.GetComponentsInChildren<Door>().Where(d=>!d.InitiallyOpen))
            {
                door.SetOpen(true);
                door.Leaf.localRotation=Quaternion.Euler(0,door.OpenAngle,0);
            }
            // The east gallery uses separate solids around the maintenance hatch.
            var surfaces = floors.SelectMany(t => t.GetComponentsInChildren<BoxCollider>()
                .Where(c => c.enabled && !c.isTrigger).Select(c => (room:t.parent.name, bounds:c.bounds))).ToArray();
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            Physics.SyncTransforms();
            // The two levels are joined by the separate real-controller stair test.
            var reached = new HashSet<Vector2Int>();
            var rooms = new HashSet<string>();
            foreach (var start in new[] { new Vector3(0,0,1), new Vector3(3,1.8f,8) })
            {
                var pending = new Queue<Vector2Int>();
                var seen = new HashSet<Vector2Int>();
                pending.Enqueue(new Vector2Int((int)start.x*4,(int)start.z*4));
                while (pending.Count > 0)
                {
                    var point = pending.Dequeue();
                    if (!seen.Add(point)) continue;
                    var feet = new Vector3(point.x*.25f,start.y,point.y*.25f);
                    var floor = surfaces.FirstOrDefault(f => f.bounds.Contains(feet-Vector3.up*.05f));
                    if (floor.room==null || Physics.CheckCapsule(feet+Vector3.up*(controller.radius+.05f),
                            feet+Vector3.up*(controller.height-controller.radius),controller.radius,
                            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                    rooms.Add(floor.room);
                    reached.Add(point);
                    pending.Enqueue(point+Vector2Int.right);
                    pending.Enqueue(point+Vector2Int.left);
                    pending.Enqueue(point+Vector2Int.up);
                    pending.Enqueue(point+Vector2Int.down);
                }
            }
            CollectionAssert.AreEquivalent(floors.Select(f => f.parent.name),rooms);
            var missing = new List<string>();
            void Check(string label, Vector3 position)
            {
                if (!reached.Any(cell => (new Vector2(cell.x*.25f,cell.y*.25f) -
                    new Vector2(position.x,position.z)).sqrMagnitude <= input.HandReach*input.HandReach))
                    missing.Add(label+" "+position);
            }
            var tools = UnityEngine.Object.FindObjectsByType<PalaceTaskTool>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            Assert.AreEqual(69,tools.Length);
            Assert.AreEqual(38,tools.Select(t=>t.ToolId).Distinct().Count());
            foreach (var t in tools) Check(t.ToolId,t.HomePosition);
            foreach (var f in manager.GetComponentsInChildren<PalaceTaskObject>(true)) Check(f.ObjectId,f.transform.position);
            foreach (var m in manager.GetComponentsInChildren<PalaceTaskMovable>(true))
            {
                Check(m.ObjectId,m.HomePosition);
                Check(m.ObjectId,m.TargetPosition);
            }
            foreach (var cabinet in root.GetComponentsInChildren<HingedContainer>()) Check(cabinet.name,cabinet.transform.position);
            Assert.IsEmpty(missing,string.Join(", ",missing));
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true))
                Assert.IsFalse(r.sharedMaterials.Any(m=>!m || !m.shader || m.shader.name=="Hidden/InternalErrorShader"),r.name);
        }

        [Test]
        public void CompactPalaceSupplyAndFixtureViews()
        {
            var ids = new[] { "BA-01", "BA-05", "DI-06", "HA-07", "BE-04" };
            manager.BeginRoundWithTasks(PalaceTaskManager.LocalPlayerId, player, ids, 55);
            foreach (var id in ids) Assert.NotNull(manager.GetTask(id));
            var stock = new[] { ("BA-01","detergent"), ("BA-05","seal_ring"), ("HA-07","fresh_bouquet"),
                ("DI-06","new_tablecloth"), ("BE-04","tieback") };
            foreach (var (id,tool) in stock)
            {
                var item = manager.Supply(id,tool);
                Assert.IsTrue(item && !item.Stored && item.gameObject.activeInHierarchy,tool);
                Assert.AreEqual("综合储藏间",manager.RoomAt(item.transform.position,""),tool);
            }
            if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var camera = new GameObject("Palace inspection").AddComponent<UnityEngine.Camera>();
            camera.CopyFrom(world.Camera.Output);
            camera.enabled=false;
            camera.fieldOfView=65;
            var old=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(1400,1000,24);
            var image=new Texture2D(1400,1000,TextureFormat.RGB24,false);
            try
            {
                System.IO.Directory.CreateDirectory("Artifacts/PalacePreview");
                void Capture(string name, Vector3 eye, Vector3 point)
                {
                    camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(point-eye));
                    camera.targetTexture=rt;
                    camera.Render();
                    RenderTexture.active=rt;
                    image.ReadPixels(new Rect(0,0,1400,1000),0,0);
                    image.Apply();
                    System.IO.File.WriteAllBytes("Artifacts/PalacePreview/"+name+".png",image.EncodeToPNG());
                }
                manager.BeginRoundWithTasks(PalaceTaskManager.LocalPlayerId,player,new[]{"WG-01","BA-01","BA-05","HA-07","DI-06"},55);
                var plant=(PalaceTaskObject)manager.GetObject("wg01_middle");
                Capture("watering",new Vector3(-3.48f,3.45f,31.91f),plant.AimPoint);
                Capture("garden-rest",new Vector3(-3.28f,3.45f,30.53f),new Vector3(0,2.86f,33.49f));
                Capture("garden-bench",new Vector3(10.65f,3.45f,31.63f),new Vector3(12.5f,2.9f,34));
                Capture("stock",new Vector3(-16.6f,3.42f,2.58f),new Vector3(-16,2.92f,.9f));
                Capture("parts",new Vector3(-14.4f,3.51f,3.48f),new Vector3(-14,3.52f,5.4f));
                Capture("faucet",new Vector3(1.91f,3.43f,21.2f),new Vector3(.24f,2.95f,20.5f));
                Capture("flush",new Vector3(5.66f,3.4f,23.48f),new Vector3(7.26f,2.46f,24.75f));
            }
            finally
            {
                camera.targetTexture=null;
                RenderTexture.active=old;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(image);
                UnityEngine.Object.DestroyImmediate(camera.gameObject);
            }
        }

        [Test]
        public void TasksReuseAuthoredFurniture()
        {
            manager.BeginRoundWithTasks(PalaceTaskManager.LocalPlayerId, player,
                new[] { "DI-03", "DI-04", "DI-07", "KI-03", "BE-02" }, 32);
            foreach (var id in new[] { "di03_chair_a", "di03_chair_b", "be06_carpet", "ha02_carpet", "ha06_vase", "ha06_candle" })
            {
                var movable = (PalaceTaskMovable)manager.GetObject(id);
                Assert.That(movable.Source, Is.Not.Null, id);
                Assert.That(movable.transform.Find("Model"), Is.Null, id);
                if (id.StartsWith("di03")) Assert.That(movable.Source.GetComponent<FurnitureSeat>(), Is.Not.Null);
            }
            foreach (var fixture in manager.GetComponentsInChildren<PalaceTaskObject>(true))
            {
                if (fixture.ObjectId.EndsWith("_cabinet") || fixture.ObjectId.EndsWith("_wardrobe"))
                {
                    var door = fixture.Source.GetComponent<HingedContainer>();
                    Assert.That(door.Hinges.Length, Is.EqualTo(2));
                    Assert.That(door.Hinges.All(h => h != null), fixture.ObjectId);
                }
                else if (!fixture.ObjectId.EndsWith("_table") && !fixture.ObjectId.EndsWith("_stove")) continue;
                Assert.That(fixture.Source, Is.Not.Null, fixture.ObjectId);
                Assert.That(fixture.transform.Find("Model"), Is.Null, fixture.ObjectId);
            }
        }

        [Test]
        public void OriginalDiningChairsRemainSeatsBeforeAndAfterAssignment()
        {
            AssignFiveIncluding("DI-03");
            var chairs = UnityEngine.Object.FindObjectsByType<FurnitureSeat>(FindObjectsSortMode.None)
                .Where(s => s.name == "Chair").ToArray();
            Assert.AreEqual(22, chairs.Length);
            var movable = (PalaceTaskMovable)manager.GetObject("di03_chair_a");
            var seat = movable.Source.GetComponent<FurnitureSeat>();
            AimAtTask(seat, movable.FloorY, movable.ObjectId);
            Assert.AreSame(seat, movable.SeatAt(player.ViewRay));
            player.LookAt(movable.AimPoint);
            input.RefreshFocus();
            Assert.AreSame(movable, input.Focus);
            AssignFiveIncluding("HA-01");
            Assert.That(Vector3.Distance(seat.transform.position, movable.TargetPosition), Is.LessThan(.01f));
            Assert.IsTrue(seat.Shape.enabled);
            Assert.IsFalse(movable.CanPickupForHand(player));
        }

        [UnityTest]
        public IEnumerator SharedDiningCabinetUsesBothOriginalHinges()
        {
            manager.BeginRoundWithTasks(PalaceTaskManager.LocalPlayerId, player,
                new[] { "DI-04", "DI-07", "KI-03", "BA-07", "BE-03" }, 33);
            var food = (PalaceTaskObject)manager.GetObject("ki03_cabinet");
            var plates = (PalaceTaskObject)manager.GetObject("di04_cabinet");
            var drinks = (PalaceTaskObject)manager.GetObject("di07_cabinet");
            Assert.AreSame(food.Source, plates.Source);
            Assert.AreSame(food.Source, drinks.Source);
            Assert.AreSame(manager.Supply("BA-07", "cloth"), manager.Supply("BE-03", "cloth"));
            var door = food.Source.GetComponent<HingedContainer>();
            PlaceNear(door);
            Assert.IsTrue(door.Locked);
            Assert.IsFalse(door.Perform(Context));
            var closed = door.Hinges.Select(t => t.localRotation).ToArray();
            ExecuteAction("KI-03", manager.GetDefinition("KI-03").Steps[0]);
            yield return new WaitForSeconds(.65f);
            Assert.AreEqual(1, plates.Value("IsOpen"));
            Assert.AreEqual(1, drinks.Value("IsOpen"));
            for (int i = 0; i < 2; i++) Assert.Greater(Quaternion.Angle(closed[i], door.Hinges[i].localRotation), 60f);
            PlaceNear(door);
            Assert.IsTrue(door.Perform(Context));
            yield return new WaitForSeconds(.8f);
            Assert.AreEqual(0, food.Value("CabinetOpen"));
            for (int i = 0; i < 2; i++) Assert.Less(Quaternion.Angle(closed[i], door.Hinges[i].localRotation), 5f);
        }

        [Test]
        public void PalaceToolsRestOnTheirSupportAndReleaseToFloor()
        {
            var tools = UnityEngine.Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None);
            Assert.That(tools.Length, Is.EqualTo(69));
            foreach (var tool in tools)
            {
                float Bottom() => tool.GetComponentsInChildren<MeshRenderer>(true).Min(mesh => mesh.bounds.min.y);
                float homeBottom = tool.HomePosition.y;
                Assert.That(homeBottom, Is.GreaterThanOrEqualTo(tool.FloorY - .002f), tool.name);
                Assert.That(Bottom(), Is.EqualTo(homeBottom).Within(.002f), tool.name);
                tool.ApplySharedPickup(player);
                tool.ReleaseTo(tool.HomePosition + Vector3.right);
                Assert.That(Bottom(), Is.EqualTo(tool.FloorY).Within(.002f), tool.name);
                tool.ResetToHome();
                Assert.That(Bottom(), Is.EqualTo(homeBottom).Within(.002f), tool.name);
            }
        }

        [UnityTest]
        public IEnumerator PalaceDroppedToolStopsOnFloor()
        {
            AssignFiveIncluding("DI-01");
            var tool = UnityEngine.Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None)
                .First(t => t.ToolId == "napkin");
            // Napkins start on the sideboard. Drop into the aisle, clear of its colliders.
            var drop = new Vector3(tool.HomePosition.x, tool.FloorY + .6f, tool.HomePosition.z - 1.5f);
            Assert.That(Physics.Raycast(drop, Vector3.down, out var hit, 1f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore), Is.True);
            Assert.That(hit.point.y, Is.EqualTo(tool.FloorY).Within(.025f), hit.collider.name);
            tool.ApplySharedPickup(player);
            Assert.That(tool.Drop(player, drop), Is.True);
            var body = tool.GetComponent<Rigidbody>();
            Assert.That(Vector3.Distance(body.position, drop), Is.LessThan(.002f));
            yield return new WaitForSeconds(1);
            Assert.That(tool.GetComponentsInChildren<MeshRenderer>(true).Min(mesh => mesh.bounds.min.y),
                Is.EqualTo(tool.FloorY).Within(.025f), $"drop={drop} body={body.position} transform={tool.transform.position} home={tool.HomePosition}");
            tool.ResetToHome();
            Assert.That(tool.GetComponent<Collider>().isTrigger, Is.True);
        }

        [Test]
        public void TaskMeshesMatchTheInteractiveObjects()
        {
            void Check(Component part, string id)
            {
                var filters = part.GetComponentsInChildren<MeshFilter>(true);
                Assert.That(filters, Is.Not.Empty, id);
                foreach (var filter in filters)
                {
                    Assert.That(filter.sharedMesh, Is.Not.Null, id);
                    var materials = filter.GetComponent<MeshRenderer>().sharedMaterials;
                    Assert.That(materials.Length, Is.GreaterThanOrEqualTo(filter.sharedMesh.subMeshCount), id);
                    Assert.That(materials.All(m => m != null && m.shader.isSupported), Is.True, id);
                }
            }
            foreach (var fixture in UnityEngine.Object.FindObjectsByType<PalaceTaskObject>(FindObjectsSortMode.None))
            {
                Check(ModelRoot(fixture), fixture.ObjectId);
                foreach (var visual in fixture.Visuals) Check(visual.Target.transform, fixture.ObjectId + "_state");
            }
            foreach (var tool in UnityEngine.Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None))
                Check(tool, tool.ToolId);
            foreach (var prop in UnityEngine.Object.FindObjectsByType<PalaceTaskMovable>(FindObjectsSortMode.None))
                Check(prop.PhysicalItem, prop.ObjectId);
        }

        private static Transform ModelRoot(PalaceTaskObject fixture)
        {
            if (!fixture.Source) return fixture.transform;
            return fixture.ObjectId == "ha03_chandelier" ? fixture.Source.parent : fixture.Source;
        }

        [Test]
        public void PalaceStationFixturesUseModelVisualsInsteadOfBlocks()
        {
            var fixtures = UnityEngine.Object.FindObjectsByType<PalaceTaskObject>(FindObjectsSortMode.None);
            Assert.That(fixtures, Is.Not.Empty);
            foreach (var fixture in fixtures)
            {
                Assert.That(fixture.transform.Find("Station base"), Is.Null, fixture.ObjectId + " must not use a primitive support block");
                var meshes = ModelRoot(fixture).GetComponentsInChildren<MeshFilter>(true);
                Assert.That(meshes.Length, Is.GreaterThan(0), fixture.ObjectId + " needs a real model mesh");
                // Original furniture can contain primitive collision and repair helpers.
                Assert.That(fixture.GetComponentsInChildren<MeshFilter>(true)
                    .All(mesh => mesh.sharedMesh == null || mesh.sharedMesh.name != "Cube"), Is.True, fixture.ObjectId + " uses a primitive cube");
                Assert.That(ModelRoot(fixture).GetComponentsInChildren<Renderer>(true).Any(renderer => renderer.enabled), Is.True, fixture.ObjectId + " has no visible renderer");
            }
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Match.End();
            var scene = SceneManager.GetSceneByPath("Assets/Scenes/Palace.unity");
            if (!scene.isLoaded) yield break;
            if (SceneManager.sceneCount == 1) SceneManager.CreateScene("Task test cleanup");
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        private void PlaceNear(Component target)
        {
            var station = target.GetComponentInParent<PalaceTaskStation>();
            float floorY;
            if (target is PalaceTaskObject vase && vase.ObjectId == "ha07_vase")
                floorY = vase.Source.position.y < 1.8f ? 0 : 1.8f;
            else if (station != null) floorY = station.FloorY;
            else if (target is PalaceTaskTool tool) floorY = tool.FloorY;
            else if (target is PalaceTaskMovable movable) floorY = movable.FloorY;
            else floorY = target.transform.position.y;
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            var at = target.transform.position;
            player.transform.SetPositionAndRotation(new Vector3(at.x, floorY, at.z), Quaternion.identity);
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        private void ReleaseHeld()
        {
            var held = Item.FindCarriedBy(player);
            if (held == null) return;
            var at = new Vector3(player.transform.position.x + .55f, player.transform.position.y + .05f, player.transform.position.z);
            held.ApplySharedRest(at, held.transform.rotation);
            Physics.SyncTransforms();
        }

        private Dictionary<string, float> Snapshot(TaskDefinitionData definition)
        {
            var result = new Dictionary<string, float>();
            foreach (var condition in definition.Conditions)
            {
                string key = condition.ObjectId + "." + condition.Field;
                Assert.That(manager.TryRead(condition.ObjectId, condition.Field, out var value), Is.True, "Missing condition field " + key);
                result[key] = value;
            }
            return result;
        }

        private void AssertSnapshot(Dictionary<string, float> expected, TaskDefinitionData definition, string context)
        {
            foreach (var pair in expected)
            {
                var condition = definition.Conditions.First(c => c.ObjectId + "." + c.Field == pair.Key);
                Assert.That(manager.TryRead(condition.ObjectId, condition.Field, out var actual), Is.True, context + " missing " + pair.Key);
                Assert.That(actual, Is.EqualTo(pair.Value).Within(.0001f), context + " field " + pair.Key);
            }
        }

        private void AimAtTask(Component target, float floor, string id)
        {
            var controller = player.GetComponent<CharacterController>();
            var center = ((IInteractable)target).AimPoint;
            for (int n = 0; n < 8; n++)
            {
                var offset = Quaternion.Euler(0, n * 45, 0) * Vector3.forward * .85f;
                // A clear view alone can put the capsule inside the stove, where
                // its head pushes the pans away as soon as physics resumes.
                if (target is PalaceTaskObject { ObjectId: "ki02_stove" } stove && stove.Source)
                {
                    var shape = stove.Source.GetComponent<BoxCollider>();
                    var at = new Vector3(center.x, shape.bounds.center.y, center.z) + offset;
                    if (Vector3.Distance(at, shape.ClosestPoint(at)) < controller.radius + controller.skinWidth) continue;
                }
                controller.enabled = false;
                player.transform.position = new Vector3(center.x, floor, center.z) + offset;
                controller.enabled = true;
                player.LookAt(center);
                Physics.SyncTransforms();
                input.RefreshFocus();
                if (ReferenceEquals(input.Focus, target)) return;
            }
            var hits = Physics.RaycastAll(player.ViewRay, input.HandReach, ~0, QueryTriggerInteraction.Collide);
            Assert.Fail($"{id}: unreachable {target.name}, focus {input.Focus}, aim {center}, feet {player.transform.position}, " +
                $"eligible={((IInteractable)target).CanInteract(Context)}, ray={player.ViewRay}, " +
                string.Join(", ", hits.OrderBy(h => h.distance).Select(h => $"{h.collider.name} {h.distance:F2}")));
        }

        private void Equip(string taskId, string toolId)
        {
            if (string.IsNullOrEmpty(toolId)) { ReleaseHeld(); return; }
            var tool = manager.Supply(taskId, toolId);
            Assert.That(tool, Is.Not.Null, taskId + " missing " + toolId);
            Assert.That(tool.Stored, Is.False, taskId + " supply hidden " + toolId);
            if (tool.PickedUpBy == player) return;
            ReleaseHeld();
            if (tool.PickupContainer != null && tool.transform.IsChildOf(tool.PickupContainer.transform) && !tool.PickupContainer.IsOpen)
            {
                PlaceNear(tool.PickupContainer);
                Assert.That(tool.PickupContainer.Perform(Context), Is.True, taskId + " cabinet");
            }
            PlaceNear(tool);
            AimAtTask(tool, player.transform.position.y, taskId);
            Assert.That(tool.Pickup(player), Is.True, taskId + " could not pick up " + toolId);
        }

        private void ExecuteAction(string taskId, TaskStep step)
        {
            Assert.That(step.Kind, Is.EqualTo(TaskStepKind.Action));
            var target = manager.GetObject(step.ObjectId) as PalaceTaskObject;
            Assert.That(target, Is.Not.Null, taskId + " missing action target " + step.ObjectId);
            Equip(taskId, step.ToolId);
            if (step.RuleId is "open_cabinet" or "close_cabinet" or "open_closet" or "close_closet")
            {
                var door = target.Source.GetComponent<HingedContainer>();
                bool open = step.RuleId.StartsWith("open_");
                Assert.That(door.IsOpen, Is.Not.EqualTo(open), taskId);
                if (door.Locked)
                {
                    var key = UnityEngine.Object.FindObjectsByType<PalaceItem>(FindObjectsSortMode.None)
                        .First(i => !i.Reward && i.Spec.model == "Key");
                    PlaceNear(key.PickupContainer);
                    if (!key.PickupContainer.IsOpen) Assert.That(key.PickupContainer.Perform(Context));
                    Assert.That(key.Pickup(player));
                    PlaceNear(door);
                    Assert.That(key.Use(player, door, true));
                    ReleaseHeld();
                }
                else
                {
                    PlaceNear(door);
                    Assert.That(door.Perform(Context), Is.True, taskId);
                }
                Assert.That(door.IsOpen, Is.EqualTo(open));
                Assert.That(door.Shape.isTrigger, Is.EqualTo(open));
                Assert.That(target.Uses(target.Rules.First(r => r.RuleId == step.RuleId)), Is.Positive);
                manager.Refresh();
                return;
            }
            PlaceNear(target);
            AimAtTask(target, player.transform.position.y, taskId);
            var expected = target.Rules.First(rule => rule.RuleId == step.RuleId);
            int previous = target.Uses(expected);
            Assert.That(target.Prompt(Context), Does.Contain(string.IsNullOrEmpty(step.ToolId) ? "按住 E" : "按住 F"), taskId);
            bool performed = input.TryInteract();
            Assert.That(target.Uses(expected), Is.EqualTo(previous + 1),
                $"{taskId} {step.RuleId} performed={performed} at {player.transform.position} focus={input.Focus} state={StateDump(taskId)}");
            Assert.That(performed, Is.True, $"{taskId}: rule {step.RuleId} on {step.ObjectId} with tool '{step.ToolId}' failed. State: " + StateDump(taskId));
        }

        private void ExecuteMove(string taskId, TaskStep step)
        {
            Assert.That(step.Kind, Is.EqualTo(TaskStepKind.Move));
            var movable = UnityEngine.Object.FindObjectsByType<PalaceTaskMovable>(FindObjectsSortMode.None).FirstOrDefault(value => value.ObjectId == step.ObjectId);
            Assert.That(movable, Is.Not.Null, taskId + " missing movable " + step.ObjectId);
            ReleaseHeld();
            PlaceNear(movable.PhysicalItem);
            AimAtTask(movable.PhysicalItem, movable.FloorY, taskId);
            Assert.That(movable.PhysicalItem.Pickup(player), Is.True, taskId + " could not pick up movable " + step.ObjectId);
            var shape = movable.PhysicalItem.GetComponent<BoxCollider>();
            var half = Vector3.Scale(shape.size, movable.PhysicalItem.transform.lossyScale) * .5f;
            var distance = Mathf.Max(.78f, (movable.PhysicalItem is PlaceableItem ? half.z : Mathf.Max(half.x, half.z)) + .51f);
            var stand = movable.TargetPosition - movable.TargetRotation * Vector3.forward * distance;
            stand.y = movable.FloorY;
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.SetPositionAndRotation(stand, movable.TargetRotation);
            controller.enabled = true;
            Physics.SyncTransforms();
            Assert.That(((IPlaceableItem)movable.PhysicalItem).Place(player), Is.True, taskId + " placement blocked: " + step.ObjectId);
            Physics.SyncTransforms();
            manager.Refresh();
        }

        private IEnumerator WaitForDecorations(TaskDefinitionData definition)
        {
            // PlaceableItem releases to gravity. Completion must wait for both real bodies to settle.
            var props = definition.Steps.Select(step => (PalaceTaskMovable)manager.GetObject(step.ObjectId)).ToArray();
            float deadline = Time.time + 4f;
            while (props.Any(p => !p.Resting) && Time.time < deadline) yield return new WaitForFixedUpdate();
            foreach (var prop in props) Assert.That(prop.Resting, Is.True, prop.ObjectId);
            manager.Refresh();
        }

        private void ExecuteSteps(string taskId, TaskDefinitionData definition, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var step = definition.Steps[i];
                if (step.Kind == TaskStepKind.Action) ExecuteAction(taskId, step);
                else if (step.Kind == TaskStepKind.Move) ExecuteMove(taskId, step);
                else if (step.Kind == TaskStepKind.Wait) manager.Advance(step.WaitSeconds);
                else Assert.Fail("Unknown step kind");
            }
            manager.Refresh();
        }

        private string StateDump(string taskId)
        {
            var values = new List<string>();
            foreach (var taskObject in UnityEngine.Object.FindObjectsByType<PalaceTaskObject>(FindObjectsSortMode.None).Where(value => value.OwnedBy(taskId)))
                foreach (var field in taskObject.Fields)
                    values.Add(taskObject.ObjectId + "." + field.Name + "=" + taskObject.Value(field.Name));
            return string.Join(", ", values);
        }

        private void AssertSceneToolsAndPropsRestored(string taskId)
        {
            foreach (var tool in UnityEngine.Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None).Where(value => value.OwnedBy(taskId)))
            {
                Assert.That(tool.Installed, Is.False, taskId + " tool still installed: " + tool.name);
                Assert.That(tool.IsPickedUp, Is.False, taskId + " tool still held: " + tool.name);
                Assert.That(Vector3.Distance(tool.transform.position, tool.HomePosition), Is.LessThan(.03f), taskId + " tool not at home: " + tool.name);
                if (tool.Stored)
                {
                    Assert.That(manager.Supply(taskId, tool.ToolId).Stored, Is.False, taskId + " missing original");
                    continue;
                }
                Assert.That(tool.GetComponentsInChildren<Collider>(true).All(value => value.enabled), Is.True, taskId + " tool collider disabled: " + tool.name);
                Assert.That(tool.GetComponentsInChildren<Renderer>(true).All(value => value.enabled), Is.True, taskId + " tool hidden: " + tool.name);
            }
            foreach (var movable in UnityEngine.Object.FindObjectsByType<PalaceTaskMovable>(FindObjectsSortMode.None).Where(value => value.OwnedBy(taskId)))
            {
                Assert.That(movable.PhysicalItem.IsPickedUp, Is.False, taskId + " movable still held: " + movable.name);
                Assert.That(Vector3.Distance(movable.PhysicalItem.transform.position, movable.HomePosition), Is.LessThan(.03f), taskId + " movable not at home: " + movable.name);
                Assert.That(Quaternion.Angle(movable.PhysicalItem.transform.rotation, movable.HomeRotation), Is.LessThan(1f), taskId + " movable rotation not reset: " + movable.name);
            }
            foreach (var taskObject in UnityEngine.Object.FindObjectsByType<PalaceTaskObject>(FindObjectsSortMode.None).Where(value => value.OwnedBy(taskId)))
                foreach (var field in taskObject.Fields)
                    Assert.That(taskObject.Value(field.Name), Is.EqualTo(field.Initial).Within(.0001f), $"{taskId} field {taskObject.ObjectId}.{field.Name} was not reset");
        }

        [UnityTest]
        public IEnumerator AllTaskDefinitionsBindToSceneStationsAndFields()
        {
            Assert.That(manager.TotalCount, Is.EqualTo(35));
            Assert.That(manager.ValidateDefinitions(out var error), Is.True, error);
            var ids = manager.Catalog.Definitions.Select(definition => definition.TaskId).ToArray();
            Assert.That(ids.Distinct().Count(), Is.EqualTo(35));
            var local = manager.LocalAssignment;
            Assert.That(local, Is.Not.Null, "The local player must receive five tasks at round start.");
            Assert.That(local.Tasks.Length, Is.EqualTo(5));
            Assert.That(local.Tasks.Select(task => task.Definition.TaskId).Distinct().Count(), Is.EqualTo(5));
            foreach (var taskDefinition in manager.Catalog.Definitions)
            {
                var definition = taskDefinition;
                Assert.That(definition.Conditions.Length, Is.GreaterThan(0), definition.TaskId);
                Assert.That(definition.Steps.Length, Is.GreaterThan(0), definition.TaskId);
                Assert.That(definition.Description, Is.Not.Empty, definition.TaskId);
                var station = UnityEngine.Object.FindObjectsByType<PalaceTaskStation>(FindObjectsSortMode.None).FirstOrDefault(value => value.TaskId == definition.TaskId);
                Assert.That(station, Is.Not.Null, definition.TaskId + " station missing");
                var hasSceneProp = UnityEngine.Object.FindObjectsByType<PalaceTaskObject>(FindObjectsSortMode.None).Any(value => value.OwnedBy(definition.TaskId)) ||
                    UnityEngine.Object.FindObjectsByType<PalaceTaskMovable>(FindObjectsSortMode.None).Any(value => value.OwnedBy(definition.TaskId));
                Assert.That(hasSceneProp, Is.True, definition.TaskId + " has no scene prop");
                foreach (var step in definition.Steps)
                {
                    if (step.Kind == TaskStepKind.Action)
                    {
                        var target = manager.GetObject(step.ObjectId) as PalaceTaskObject;
                        Assert.That(target, Is.Not.Null, definition.TaskId + " step target missing " + step.ObjectId);
                        Assert.That(target.Rules.Any(rule => rule.RuleId == step.RuleId), Is.True, definition.TaskId + " rule missing " + step.RuleId);
                        if (!string.IsNullOrEmpty(step.ToolId))
                            Assert.That(UnityEngine.Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None).Any(tool => tool.ToolId == step.ToolId && tool.OwnedBy(definition.TaskId)), Is.True, definition.TaskId + " tool missing " + step.ToolId);
                    }
                    else if (step.Kind == TaskStepKind.Move)
                        Assert.That(UnityEngine.Object.FindObjectsByType<PalaceTaskMovable>(FindObjectsSortMode.None).Any(value => value.ObjectId == step.ObjectId && value.OwnedBy(definition.TaskId)), Is.True, definition.TaskId + " movable missing " + step.ObjectId);
                }
            }
            yield return null;
        }

        private PalaceTaskAssignment AssignFiveIncluding(string taskId, int seed = 4321)
        {
            var others = manager.Catalog.Definitions
                .Where(definition => definition != null && definition.TaskId != taskId)
                .Select(definition => definition.TaskId)
                .Take(4);
            var five = new[] { taskId }.Concat(others).ToArray();
            Assert.That(five.Length, Is.EqualTo(5));
            return manager.BeginRoundWithTasks(PalaceTaskManager.LocalPlayerId, player, five, seed);
        }

        [UnityTest]
        public IEnumerator EveryAssignmentProjectsItsFirstActionAndHidesTheOldSign()
        {
            var view = UnityEngine.Object.FindFirstObjectByType<PalaceTaskView>();
            var camera = view.Canvas.worldCamera;
            var stations = UnityEngine.Object.FindObjectsByType<PalaceTaskStation>(FindObjectsSortMode.None);
            var label = view.Canvas.transform.Find("Task instruction").GetComponent<UnityEngine.UI.Text>();
            var heights = new HashSet<int>();
            var original = new Pose(camera.transform.position, camera.transform.rotation);
            try
            {
                foreach (var definition in manager.Catalog.Definitions)
                {
                    var id = definition.TaskId;
                    AssignFiveIncluding(id);
                    view.Refresh();
                    var station = stations.Single(s => s.TaskId == id);
                    Assert.That(station.transform.Find("Task id " + id), Is.Null, id);
                    if (id == "BE-01" || id == "BE-02")
                    {
                        var fixture = station.GetComponentInChildren<PalaceTaskObject>();
                        Assert.That(ModelRoot(fixture).GetComponentsInChildren<Renderer>(true).Any(r => r.enabled), Is.True, id);
                        Assert.That(fixture.GetComponent<Collider>().enabled, Is.True, id);
                        Assert.That(fixture.transform.Find("Station base"), Is.Null, id);
                        foreach (var visual in fixture.Visuals)
                            Assert.That(visual.Target.GetComponentInChildren<MeshFilter>(true).sharedMesh, Is.Not.Null, id);
                    }
                    foreach (var spot in station.GetComponentsInChildren<PalaceTaskObject>())
                    {
                        Assert.IsTrue(spot.GetComponent<Collider>().enabled, spot.name);
                        foreach (var visual in spot.Visuals)
                        foreach (var mesh in visual.Target.GetComponentsInChildren<MeshFilter>(true))
                        {
                            var shape = mesh.GetComponent<Collider>();
                            Assert.IsTrue(shape && shape.enabled && spot.Owns(shape.transform), id + " " + mesh.name);
                        }
                    }
                    PalaceTaskHint.Describe(manager, definition, 0, null, null, out var point);
                    camera.transform.position = point + new Vector3(0, .5f, -1.2f);
                    camera.transform.LookAt(point);
                    view.SendMessage("LateUpdate");
                    Assert.That(view.SelectedId, Is.Null);
                    Assert.That(label.enabled, Is.False);
                    view.SelectRow(0);
                    view.SendMessage("LateUpdate");
                    Assert.That(view.SelectedId, Is.EqualTo(id));
                    Assert.Greater(view.PanelRect.rect.height, PalaceTaskView.PanelHeight, id);
                    heights.Add(Mathf.RoundToInt(view.PanelRect.rect.height));
                    Assert.AreEqual(view.Canvas.transform.childCount - 1, view.PanelRect.GetSiblingIndex());
                    Assert.Greater(view.Canvas.sortingOrder, 30000);
                    var clue = view.PanelRect.Find("Clue").GetComponent<RectTransform>();
                    Assert.LessOrEqual(-clue.anchoredPosition.y + clue.rect.height, view.PanelRect.rect.height, id);
                    Assert.That(label.enabled, Is.False);
                    view.ToggleLocation();
                    view.SendMessage("LateUpdate");
                    Assert.That(label.isActiveAndEnabled, Is.True, $"{id} locating={view.Locating} point={camera.WorldToViewportPoint(point)}");
                    Assert.That(label.text, Does.Contain(definition.TaskName).And.Not.Contain("按住"), id);
                    view.TogglePanel();
                    view.SendMessage("LateUpdate");
                    Assert.That(view.Folded && !view.Locating && !label.enabled, Is.True, id);
                    view.TogglePanel();
                    view.ToggleLocation();
                    Assert.That(label.raycastTarget, Is.False, id);
                    view.ToggleLocation();
                    view.SendMessage("LateUpdate");
                    Assert.That(label.enabled, Is.False);
                    view.ToggleLocation();
                    view.SelectRow(0);
                    Assert.That(view.Locating, Is.False);
                    Assert.That(view.SelectedId, Is.Null);
                }
                Assert.That(heights.Count, Is.InRange(1, 2), "One compact hint per selection");
            }
            finally { camera.transform.SetPositionAndRotation(original.position, original.rotation); }
            yield return null;
        }

        [Test]
        public void BinRevealsItsBagAndRejectsEarlyDisposal()
        {
            AssignFiveIncluding("BA-08");
            var bag = (PalaceTaskTool)manager.Supply("BA-08", "bag_full");
            PlaceNear(bag);
            Assert.That(bag.CanPickupForHand(player), Is.False);
            var steps = manager.GetDefinition("BA-08").Steps;
            ExecuteAction("BA-08", steps[0]);
            Equip("BA-08", "bag_full");
            var disposal = (PalaceTaskObject)manager.GetObject("ba08_disposal");
            PlaceNear(disposal);
            Assert.That(disposal.Perform(Context), Is.False);
            Assert.That(bag.Installed, Is.False);
            foreach (var step in steps.Skip(1)) ExecuteAction("BA-08", step);
            Assert.That(manager.GetTask("BA-08").Completed, Is.True);
        }

        [UnityTest]
        public IEnumerator JournalTracksNextSupplyAndReset()
        {
            const string id = "BA-01";
            var runtime = AssignFiveIncluding(id).GetTask(id);
            var view = UnityEngine.Object.FindFirstObjectByType<PalaceTaskView>();
            view.Refresh();
            view.SelectRow(0);
            yield return null;
            Assert.AreEqual("清洁剂 · 综合储藏间", view.SelectedHint);
            ExecuteSteps(id, runtime.Definition, 1);
            yield return null;
            Assert.That(view.SelectedHint, Does.Contain("刷").And.Contain("厕间"));
            view.TogglePanel();
            yield return null;
            Assert.IsEmpty(view.SelectedHint);
            view.TogglePanel();
            manager.ResetTask(id);
            yield return null;
            Assert.AreEqual("清洁剂 · 综合储藏间", view.SelectedHint);
        }

        [Test]
        public void PalaceSpawnsSampleBothFloorsAndSeparatedRooms()
        {
            var rooms = new HashSet<string>();
            for (int n = 0; n < 96; n++)
            {
                world.ScatterSpawns();
                var group = new HashSet<string>();
                foreach (var spawn in world.Spawns)
                {
                    var p = spawn.position;
                    Assert.IsTrue(Physics.Raycast(p + Vector3.up * .04f, Vector3.down, out var hit, .15f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
                    Assert.AreEqual("Floor", hit.collider.name);
                    Assert.IsTrue(group.Add(hit.collider.transform.parent.name));
                    rooms.Add(hit.collider.transform.parent.name);
                }
            }
            // The maintenance hatch splits the east gallery floor. Only intact floors are spawn candidates.
            Assert.Contains("Winter garden",rooms.ToList());
            Assert.AreEqual(15, rooms.Count,string.Join(", ",rooms));
            Assert.IsFalse(rooms.Contains("East gallery"));
            Assert.Contains("Entrance hall", rooms.ToList());
            Assert.Contains("Store room", rooms.ToList());
            Assert.AreEqual(5f, PlayerInput.BowelSeconds);
        }

        [Test]
        public void FurnitureTargetsVaryBetweenRoundsAndSurviveReset()
        {
            foreach (var (task, id) in new[] { ("BE-01", "be01_bed"), ("BE-02", "be02_wardrobe") })
            {
                var fixture = (PalaceTaskObject)manager.GetObject(id);
                var seen = new HashSet<Transform>();
                var offset = fixture.Source.InverseTransformPoint(fixture.transform.position);
                for (int seed = 1; seed <= 24; seed++)
                {
                    AssignFiveIncluding(task, seed);
                    var source = fixture.Source;
                    seen.Add(source);
                    manager.ResetTask(task);
                    Assert.AreSame(source, fixture.Source);
                    Assert.Less(Vector3.Distance(source.TransformPoint(offset), fixture.transform.position), .001f);
                }
                Assert.Greater(seen.Count, 1);
            }
        }

        [Test]
        public void FlowerChoiceAndVisibleDisposalFollowTheAssignment()
        {
            var seen = new HashSet<Transform>();
            var vase = (PalaceTaskObject)manager.GetObject("ha07_vase");
            var waste = (PalaceTaskObject)manager.GetObject("ha07_waste");
            for (int seed = 1; seed <= 24; seed++)
            {
                AssignFiveIncluding("HA-07", seed);
                seen.Add(vase.Source);
                Assert.IsTrue(vase.Visuals[0].Target.activeSelf);
                Assert.IsFalse(vase.Visuals[1].Target.activeSelf);
                Assert.IsFalse(waste.Visuals[0].Target.activeSelf);
                Assert.IsTrue(vase.Source.GetComponentsInChildren<MeshRenderer>().Any(r => r.forceRenderingOff));
            }
            Assert.Greater(seen.Count, 8);
            var original = vase.Source;
            var task = manager.GetDefinition("HA-07");
            ExecuteSteps("HA-07",task,2);
            Assert.IsFalse(vase.Visuals[0].Target.activeSelf);
            Assert.IsTrue(waste.Visuals[0].Target.activeSelf);
            foreach (var step in task.Steps.Skip(2)) ExecuteAction("HA-07",step);
            Assert.IsTrue(vase.Visuals[1].Target.activeSelf);
            manager.ResetTask("HA-07");
            Assert.AreSame(original, vase.Source);
            Assert.IsTrue(vase.Visuals[0].Target.activeSelf);
            Assert.IsFalse(waste.Visuals[0].Target.activeSelf);
        }

        private IEnumerator RunTaskChecks(string taskId)
        {
            Assert.That(manager.ValidateDefinitions(out var validationError), Is.True, validationError);
            var assignment = AssignFiveIncluding(taskId);
            var runtime = assignment.GetTask(taskId);
            Assert.That(runtime, Is.Not.Null, taskId + " is not in the player's assigned tasks.");
            var definition = runtime.Definition;
            Assert.That(manager.ResetTask(taskId), Is.True);
            manager.Refresh();
            Assert.That(manager.AllConditionsMet(definition.Conditions), Is.False, taskId + " initial state must not already be complete.");
            Assert.That(runtime.Completed, Is.False, taskId);
            var initialSnapshot = Snapshot(definition);
            int completedEvents = 0;
            Action<PalaceTaskAssignment, PalaceTaskRuntime> handler = (who, completed) =>
            {
                if (who == assignment && completed.Definition != null && completed.Definition.TaskId == taskId) completedEvents++;
            };
            manager.TaskCompleted += handler;
            try
            {
                // 1. Normal completion through actual station rules and physical props.
                ExecuteSteps(taskId, definition, definition.Steps.Length);
                if (taskId == "KI-02")
                {
                    for (int i = 0; i < 10; i++) yield return new WaitForFixedUpdate();
                    CaptureContact("returned", new Vector3(13.38f,3.97f,25.86f), new Vector3(12.55f,3.41f,27.35f));
                    var stove = GameObject.Find("Palace/Palace art/Kitchen/Fireplace").GetComponent<BoxCollider>();
                    var pans = manager.Supply(taskId, "pot").GetComponent<BoxCollider>().bounds;
                    Assert.That(pans.min.y, Is.EqualTo(stove.bounds.max.y).Within(.02f), "Returned cookware must rest on the stove.");
                    Assert.That(pans.center.z, Is.EqualTo(stove.bounds.center.z).Within(.05f));
                    Assert.That(pans.min.z, Is.GreaterThan(stove.bounds.min.z));
                    Assert.That(pans.max.z, Is.LessThan(stove.bounds.max.z));
                    Assert.That(pans.min.x, Is.GreaterThan(stove.bounds.min.x));
                    Assert.That(pans.max.x, Is.LessThan(stove.bounds.max.x));
                }
                if (taskId == "HA-06") yield return WaitForDecorations(definition);
                Assert.That(manager.AllConditionsMet(definition.Conditions), Is.True, taskId + " conditions not met after solution: " + StateDump(taskId));
                Assert.That(runtime.Completed, Is.True, taskId);
                Assert.That(completedEvents, Is.EqualTo(1), taskId + " completion must fire once.");
                yield return null;

                // Task HUD shows the assigned five-task row and completion feedback.
                var view = UnityEngine.Object.FindFirstObjectByType<PalaceTaskView>();
                Assert.That(view, Is.Not.Null, "PalaceTaskView missing");
                view.Refresh();
                var row = view.Rows.FirstOrDefault(value => value.TaskId == taskId);
                Assert.That(row, Is.Not.Null, taskId + " row missing from the five-task HUD");
                Assert.That(row.TaskName, Is.EqualTo(definition.TaskName));
                Assert.That(row.TaskArea, Is.EqualTo(definition.Area));
                Assert.That(row.Completed, Is.True);
                Assert.That(row.Checked, Is.True);
                Assert.That(row.AnimationPlays, Is.EqualTo(1));

                // 5. Repeated evaluation / extra actions do not fire duplicate completion events.
                manager.Refresh();
                manager.Refresh();
                manager.Advance(.25f);
                yield return null;
                Assert.That(completedEvents, Is.EqualTo(1), taskId + " duplicate completion event.");
                Assert.That(runtime.CompletionEvents, Is.EqualTo(1), taskId);

                // 4. Reset restores every field, tool, movable and task state, then can complete again.
                Assert.That(manager.ResetTask(taskId), Is.True);
                Assert.That(runtime.Completed, Is.False, taskId + " reset must clear completion.");
                Assert.That(completedEvents, Is.EqualTo(1), taskId + " reset must not fire a completion event.");
                Assert.That(manager.AllConditionsMet(definition.Conditions), Is.False, taskId + " reset initial state must not be complete.");
                AssertSnapshot(initialSnapshot, definition, taskId + " reset condition");
                AssertSceneToolsAndPropsRestored(taskId);
                ExecuteSteps(taskId, definition, definition.Steps.Length);
                if (taskId == "HA-06") yield return WaitForDecorations(definition);
                Assert.That(runtime.Completed, Is.True, taskId + " cannot be completed again after reset: " + StateDump(taskId));
                Assert.That(completedEvents, Is.EqualTo(2), taskId + " completion event after reset.");

                // 2. Incomplete state: omitting the final necessary step must be rejected.
                Assert.That(manager.ResetTask(taskId), Is.True);
                ExecuteSteps(taskId, definition, definition.Steps.Length - 1);
                if (taskId == "HA-06") yield return WaitForDecorations(definition);
                Assert.That(manager.AllConditionsMet(definition.Conditions), Is.False, taskId + " incomplete solution should not satisfy all conditions.");
                Assert.That(runtime.Completed, Is.False, taskId + " incomplete solution must not complete.");
                Assert.That(completedEvents, Is.EqualTo(2), taskId + " incomplete solution fired completion.");
                yield return null;
                view.Refresh();
                var incompleteRow = view.Rows.FirstOrDefault(value => value.TaskId == taskId);
                Assert.That(incompleteRow, Is.Not.Null);
                Assert.That(incompleteRow.Completed, Is.False, taskId + " incomplete task marked done in UI");
                Assert.That(incompleteRow.Checked, Is.False, taskId + " incomplete checkbox checked");

                // 3. Wrong operation: wrong tool or out-of-order hand action must be rejected without changing state.
                Assert.That(manager.ResetTask(taskId), Is.True);
                var toolStep = definition.Steps.FirstOrDefault(step => step.Kind == TaskStepKind.Action && !string.IsNullOrEmpty(step.ToolId));
                if (toolStep != null)
                {
                    var target = (PalaceTaskObject)manager.GetObject(toolStep.ObjectId);
                    ReleaseHeld();
                    var wrongTool = UnityEngine.Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None)
                        .First(tool => tool != null && !tool.Stored && !tool.PickupContainer && tool.ToolId != toolStep.ToolId && !tool.Installed && !tool.OwnedBy(taskId) && tool.gameObject.activeInHierarchy);
                    PlaceNear(wrongTool);
                    Assert.That(wrongTool.Pickup(player), Is.True, taskId + " could not pick wrong tool for negative test.");
                    PlaceNear(target);
                    var before = Snapshot(definition);
                    Assert.That(target.TryRule(toolStep.RuleId, Context), Is.False, taskId + " accepted wrong tool " + wrongTool.ToolId + " for " + toolStep.RuleId);
                    AssertSnapshot(before, definition, taskId + " after wrong tool");
                    wrongTool.ResetToHome();
                }
                else if(taskId=="WG-01")
                {
                    // Any first plant is legal. A repeat on that plant must leave the other two dry.
                    var step=definition.Steps.Last();
                    ExecuteAction(taskId,step);
                    var target=(PalaceTaskObject)manager.GetObject(step.ObjectId);
                    var before=Snapshot(definition);
                    Assert.False(target.TryRule(step.RuleId,Context));
                    AssertSnapshot(before,definition,"repeat watering");
                }
                else
                {
                    var lastAction = definition.Steps.LastOrDefault(step => step.Kind == TaskStepKind.Action);
                    if (lastAction != null)
                    {
                        var target = (PalaceTaskObject)manager.GetObject(lastAction.ObjectId);
                        ReleaseHeld();
                        PlaceNear(target);
                        var before = Snapshot(definition);
                        Assert.That(target.TryRule(lastAction.RuleId, Context), Is.False, taskId + " accepted out-of-order rule " + lastAction.RuleId);
                        AssertSnapshot(before, definition, taskId + " after out-of-order operation");
                    }
                    else
                    {
                        var moveStep = definition.Steps.First(step => step.Kind == TaskStepKind.Move);
                        var movable = UnityEngine.Object.FindObjectsByType<PalaceTaskMovable>(FindObjectsSortMode.None).First(value => value.ObjectId == moveStep.ObjectId);
                        ReleaseHeld();
                        PlaceNear(movable.PhysicalItem);
                        Assert.That(movable.PhysicalItem.Pickup(player), Is.True);
                        var wrongPosition = movable.TargetPosition + Vector3.right * (movable.PositionTolerance * 3f + .5f);
                        var wrongRotation = movable.TargetRotation * Quaternion.Euler(0, movable.RotationTolerance * 3f + 30f, 0);
                        movable.PhysicalItem.ApplySharedRest(wrongPosition, wrongRotation);
                        manager.Refresh();
                        Assert.That(manager.AllConditionsMet(definition.Conditions), Is.False, taskId + " wrong placement must not satisfy conditions.");
                    }
                }
                Assert.That(runtime.Completed, Is.False, taskId + " wrong operation completed the task.");
                Assert.That(completedEvents, Is.EqualTo(2), taskId + " wrong operation fired completion.");
                // Leave the scene clean for the next case.
                Assert.That(manager.ResetTask(taskId), Is.True);
                ReleaseHeld();
            }
            finally
            {
                manager.TaskCompleted -= handler;
            }
        }

        [Test]
        public void NewRoundRestoresConsumedToolsWithoutObjectIds()
        {
            const string id = "BA-03";
            AssignFiveIncluding(id);
            var definition = manager.GetDefinition(id);
            ExecuteSteps(id, definition, definition.Steps.Length);
            var roll = UnityEngine.Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None)
                .Single(tool => tool.OwnedBy(id) && tool.ToolId == "paper_roll");
            Assert.That(roll.Installed, Is.True);
            manager.BeginNewRound(123);
            Assert.That(roll.Installed, Is.False);
            Assert.That(roll.Stored, Is.EqualTo(manager.GetTask(id) == null));
            AssignFiveIncluding(id);
            Assert.That(roll.GetComponent<Collider>().enabled, Is.True);
            Assert.That(roll.transform.position, Is.EqualTo(roll.HomePosition));
        }

        [Test]
        public void PalaceItemsCabinetsKeyAndDoses()
        {
            var stock = UnityEngine.Object.FindObjectsByType<PalaceItem>(FindObjectsSortMode.None)
                .Where(item => !item.Reward).ToArray();
            Assert.That(stock.Select(i => i.Spec.model).Distinct().Count(), Is.EqualTo(6));
            Assert.That(stock.Count(i=>i.PickupContainer.transform.parent.name=="Winter garden" && i.Spec.model=="Calm"),Is.EqualTo(1));
            foreach (var item in stock)
            {
                Assert.That(item.GetComponent<Rigidbody>().isKinematic);
                Assert.That(item.GetComponent<Collider>().enabled);
                Assert.That(item.PickupContainer.Locked, Is.EqualTo(item.Spec.move > 0 || item.Spec.release > 0));
                Assert.That(item.PickupContainer.Shape.bounds.Contains(item.GetComponent<Renderer>().bounds.center), item.name);
                PlaceNear(item);
                Assert.That(item.CanPickup(player), Is.False);
            }
            var key = stock.First(i => i.Spec.model == "Key");
            var coffee = stock.First(i => i.Spec.model == "Coffee");
            var cabinet = coffee.PickupContainer;
            PlaceNear(key.PickupContainer);
            Assert.That(key.PickupContainer.Perform(Context));
            Assert.That(key.Pickup(player));
            Assert.That(key.RemainingUses, Is.EqualTo(2));
            Assert.That(key.Use(player, cabinet, true), Is.False, "remote use");
            PlaceNear(cabinet);
            Assert.That(cabinet.Perform(Context), Is.False);
            Assert.That(key.Use(player, cabinet, true));
            Assert.That(key.RemainingUses, Is.EqualTo(1));
            Assert.That(cabinet.IsOpen);
            Assert.That(key.Use(player, cabinet, false), Is.False);
            Assert.That(key.Stored, Is.False);
            Assert.That(coffee.Pickup(player, HandSide.Left));
            Assert.That(coffee.Use(player, null, false));
            Assert.That(coffee.Use(player, null, false), Is.False);
            Assert.That(player.PalaceEffects.Move(Time.time), Is.EqualTo(1.2f).Within(.001));
            Assert.That(cabinet.Perform(Context));
            Assert.That(key.Use(player, cabinet, false));
            Assert.That(cabinet.Locked && key.Stored);
            Assert.That(key.CanPickup(player), Is.False);
        }

        [Test]
        public void PalaceItemsStallAndCabinetShareKeyCharges()
        {
            var stock = UnityEngine.Object.FindObjectsByType<PalaceItem>(FindObjectsSortMode.None)
                .Where(i => !i.Reward).ToArray();
            var key = stock.First(i => i.Spec.model == "Key");
            key.Take(player);
            var root = new GameObject("Test stall");
            root.SetActive(false);
            try
            {
                root.transform.position = player.transform.position;
                var stall = root.AddComponent<StallDoor>();
                stall.DoorLeaf = new GameObject("Leaf").transform;
                stall.DoorLeaf.SetParent(root.transform, false);
                stall.DoorColliderPivot = new GameObject("Pivot").transform;
                stall.DoorColliderPivot.SetParent(root.transform, false);
                var panel = stall.DoorColliderPivot.gameObject.AddComponent<BoxCollider>();
                root.SetActive(true);
                Assert.That(key.Use(player, stall, false));
                Assert.That(stall.State, Is.EqualTo(StallDoorState.Locked));
                Assert.That(panel.enabled);
                var cabinet = stock.First(i => i.Spec.model == "Laxative").PickupContainer;
                PlaceNear(cabinet);
                Assert.That(key.Use(player, cabinet, true));
                Assert.That(key.RemainingUses, Is.Zero);
                Assert.That(cabinet.IsOpen && key.Stored);
                var spare = PalaceItem.Grant(player, 0);
                spare.Take(player);
                PlaceNear(stall);
                Assert.That(spare.Use(player, stall, true));
                Assert.That(stall.State, Is.EqualTo(StallDoorState.Open));
                Assert.That(panel.enabled, Is.False);
                Assert.That(spare.Stored, Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static readonly string[] Doses = { "Laxative", "Relief" };

        [UnityTest]
        public IEnumerator PalaceItemsDoseChangesRealReleaseTimer([ValueSource(nameof(Doses))] string model)
        {
            var dose = UnityEngine.Object.FindObjectsByType<PalaceItem>(FindObjectsSortMode.None)
                .First(i => !i.Reward && i.Spec.model == model);
            dose.Take(player);
            Assert.That(dose.Use(player, null, false));
            Transit.Ready(player);
            float scale = model == "Laxative" ? 1.3f : .75f;
            var appearance = player.GetComponent<PlayerAppearance>();
            appearance.LowerPants();
            Assert.That(input.TryToilet(), Is.False, "Release must wait for the clothing animation.");
            yield return new WaitForSeconds(.75f);
            Assert.That(appearance.PantsReady, Is.True);
            Assert.That(input.TryToilet());
            Assert.That(input.IsToileting);
            Assert.That(input.ReleaseDuration, Is.EqualTo(PlayerInput.BowelSeconds / scale).Within(.001f));
        }

        [Test]
        public void PalaceItemsEffectsRenewCancelClampAndExpire()
        {
            var effects = new PalaceEffects();
            var config = PalaceItemConfig.Current;
            PalaceItemSpec Spec(string model) => config.items.Single(s => s.model == model);
            effects.Apply(Spec("Calm"), 0);
            Assert.That(effects.Move(1), Is.EqualTo(.85f).Within(.001));
            effects.Apply(Spec("Coffee"), 2);
            Assert.That(effects.Move(3), Is.EqualTo(1));
            effects.Apply(Spec("Laxative"), 3);
            effects.Apply(Spec("Laxative"), 6);
            Assert.That(effects.Release(15), Is.EqualTo(1.3f).Within(.001));
            Assert.That(effects.Release(16), Is.EqualTo(1));
            effects.Apply(Spec("Relief"), 17);
            Assert.That(effects.Release(18), Is.EqualTo(.75f));
            effects.Apply(new PalaceItemSpec { move = 5, release = -5, seconds = 1 }, 30);
            Assert.That(effects.Move(30), Is.EqualTo(config.maxScale));
            Assert.That(effects.Release(30), Is.EqualTo(config.minScale).Within(.001));
            Assert.That(effects.Move(31), Is.EqualTo(1));
        }

        [Test]
        public void PalaceItemsBathRefreshOnlyResetsItsOwnStateAndRewardsOnce()
        {
            manager.BeginRoundWithTasks(0, player, new[] { "BA-09", "BA-03", "BA-01", "BA-06", "BA-04" });
            var tub = (PalaceTaskObject)manager.GetObject("ba09_tub");
            var stain = tub.Visuals.Single().Target;
            int Rewards() => UnityEngine.Object.FindObjectsByType<PalaceItem>(FindObjectsSortMode.None)
                .Count(item => item.Reward && !item.Stored);
            foreach (string id in new[] { "BA-03", "BA-09" })
            {
                var definition = manager.GetDefinition(id);
                ExecuteSteps(id, definition, definition.Steps.Length);
            }
            Assert.That(stain.activeSelf, Is.False);
            Assert.That(Rewards(), Is.EqualTo(2));
            var unrelated = manager.GetDefinition("BA-03");
            var before = Snapshot(unrelated);
            for (int i = 0; i < 2; i++)
            {
                Assert.That(manager.ResetTask("BA-09"));
                manager.Refresh();
                Assert.That(tub.Value("DirtLevel"), Is.EqualTo(100));
                Assert.That(tub.Value("WaterLevel"), Is.Zero);
                Assert.That(stain.activeInHierarchy, Is.True);
                Assert.That(stain.GetComponentsInChildren<MeshRenderer>().Any(part => part.enabled && !part.forceRenderingOff), Is.True);
                var stainParts = stain.GetComponentsInChildren<MeshRenderer>();
                var stainBounds = stainParts[0].bounds;
                foreach (var part in stainParts) stainBounds.Encapsulate(part.bounds);
                Assert.That(Vector3.Distance(stainBounds.center, tub.transform.position), Is.LessThan(.4f));
                Assert.That(Snapshot(unrelated), Is.EquivalentTo(before));
                Assert.That(manager.GetTask("BA-03").Completed);
            }
            var bath = manager.GetDefinition("BA-09");
            ExecuteSteps("BA-09", bath, bath.Steps.Length);
            Assert.That(Rewards(), Is.EqualTo(2));
        }

        [Test]
        public void LateBathShutoffStillRequiresClosingTheTap()
        {
            const string id = "BA-09";
            AssignFiveIncluding(id);
            var definition = manager.GetDefinition(id);
            ExecuteSteps(id, definition, definition.Steps.Length - 1);
            manager.Advance(30f);
            Assert.That(manager.GetTask(id).Completed, Is.False);
            ExecuteAction(id, definition.Steps.Last());
            Assert.That(manager.GetTask(id).Completed, Is.True);
        }

        private void StandAtStationAndLook(string taskId, Component target)
        {
            var station = UnityEngine.Object.FindObjectsByType<PalaceTaskStation>(FindObjectsSortMode.None).First(value => value.TaskId == taskId);
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            var point = target.transform.position;
            player.transform.position = target is PalaceTaskTool tool
                ? new Vector3(point.x,tool.FloorY,point.z+1.05f)
                : new Vector3(point.x-.75f,station.FloorY,point.z);
            player.LookAt(((IInteractable)target).AimPoint);
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator TaskKeyboardPicksUpAndUsesDetergent()
        {
            const string id = "BA-01";
            AssignFiveIncluding(id);
            var detergent = manager.Supply(id,"detergent");
            var toilet = (PalaceTaskObject)manager.GetObject("ba01_toilet");
            var keyboard = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            var settings = UnityEngine.InputSystem.InputSystem.settings;
            var mode = settings.updateMode;
            var background = settings.backgroundBehavior;
            var editor = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var step = Time.captureDeltaTime;
            void Key(params UnityEngine.InputSystem.Key[] keys)
            {
                UnityEngine.InputSystem.InputSystem.Update();
                UnityEngine.InputSystem.LowLevel.InputState.Change(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState(keys));
                keyboard.MakeCurrent();
            }
            try
            {
                Time.captureDeltaTime = .04f;
                settings.updateMode = UnityEngine.InputSystem.InputSettings.UpdateMode.ProcessEventsManually;
                input.CaptureMouse = false;
                input.enabled = true;
                Key();
                yield return null;
                StandAtStationAndLook(id, detergent);
                Key(UnityEngine.InputSystem.Key.E);
                yield return null;
                var initial = $"pressed={keyboard.eKey.isPressed}, focus={input.Focus}, item={input.SelectedItem}, hint={input.HandHint}, pose={player.transform.position}";
                Key();
                yield return null;
                Assert.That(input.HeldItem, Is.SameAs(detergent), initial + $" release={input.Focus}, {input.HandHint}");
                StandAtStationAndLook(id, toilet);
                Key(UnityEngine.InputSystem.Key.F);
                yield return new WaitForSeconds(toilet.HoldDuration + .12f);
                Key();
                Assert.AreEqual(1, toilet.Value("AgentApplied"), input.FocusPrompt);
            }
            finally
            {
                input.enabled = false;
                settings.updateMode = mode;
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = editor;
                Time.captureDeltaTime = step;
                UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);
            }
        }

        [UnityTest]
        public IEnumerator PalaceTaskBA01CanBeDrivenThroughExistingPlayerInputAndInteractionRegistry()
        {
            const string taskId = "BA-01";
            AssignFiveIncluding(taskId);
            Assert.That(manager.ResetTask(taskId), Is.True);
            var toilet = (PalaceTaskObject)manager.GetObject("ba01_toilet");
            PalaceTaskTool Find(string toolId) => UnityEngine.Object.FindObjectsByType<PalaceTaskTool>(FindObjectsSortMode.None)
                .First(value => value.ToolId == toolId && value.OwnedBy(taskId) && !value.Installed);
            void Use(Component target)
            {
                StandAtStationAndLook(taskId, target);
                input.RefreshFocus();
                Assert.That(input.Focus, Is.SameAs(target), "Existing crosshair should target " + target.name);
                Assert.That(input.TryInteract(), Is.True, "Existing PlayerInput interaction failed for " + target.name);
            }

            var detergent = Find("detergent");
            Use(detergent);
            Assert.That(Item.FindCarriedBy(player), Is.SameAs(detergent));
            Use(toilet);
            Assert.That(toilet.Value("AgentApplied"), Is.EqualTo(1));
            ReleaseHeld();

            var brush = Find("toilet_brush");
            Use(brush);
            for (int i = 0; i < 3; i++) Use(toilet);
            Assert.That(toilet.Value("DirtLevel"), Is.EqualTo(0));
            ReleaseHeld();
            Use(toilet);
            Assert.That(toilet.Value("FlushSucceeded"), Is.EqualTo(1));
            manager.Refresh();
            Assert.That(manager.GetTask(taskId).Completed, Is.True);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PalaceTask_BA_01_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BA-01");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BA_03_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BA-03");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BA_04_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BA-04");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BA_05_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BA-05");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BA_06_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BA-06");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BA_07_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BA-07");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BA_08_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BA-08");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BA_09_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BA-09");
        }

        [UnityTest]
        public IEnumerator PalaceTask_KI_01_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("KI-01");
        }

        [UnityTest]
        public IEnumerator PalaceTask_KI_02_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("KI-02");
        }

        [UnityTest]
        public IEnumerator PalaceTask_KI_03_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("KI-03");
        }

        [UnityTest]
        public IEnumerator PalaceTask_KI_05_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("KI-05");
        }

        [UnityTest]
        public IEnumerator PalaceTask_KI_06_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("KI-06");
        }

        [UnityTest]
        public IEnumerator PalaceTask_KI_07_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("KI-07");
        }

        [UnityTest]
        public IEnumerator PalaceTask_DI_01_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("DI-01");
        }

        [UnityTest]
        public IEnumerator PalaceTask_DI_02_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("DI-02");
        }

        [UnityTest]
        public IEnumerator PalaceTask_DI_03_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("DI-03");
        }

        [UnityTest]
        public IEnumerator PalaceTask_DI_04_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("DI-04");
        }

        [UnityTest]
        public IEnumerator PalaceTask_DI_05_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("DI-05");
        }

        [UnityTest]
        public IEnumerator PalaceTask_DI_06_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("DI-06");
        }

        [UnityTest]
        public IEnumerator PalaceTask_DI_07_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("DI-07");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BE_01_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BE-01");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BE_02_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BE-02");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BE_03_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BE-03");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BE_04_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BE-04");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BE_05_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BE-05");
        }

        [UnityTest]
        public IEnumerator PalaceTask_BE_06_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("BE-06");
        }

        [UnityTest]
        public IEnumerator PalaceTask_HA_01_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("HA-01");
        }

        [UnityTest]
        public IEnumerator PalaceTask_HA_02_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("HA-02");
        }

        [UnityTest]
        public IEnumerator PalaceTask_HA_03_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("HA-03");
        }

        [UnityTest]
        public IEnumerator PalaceTask_HA_04_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("HA-04");
        }

        [UnityTest]
        public IEnumerator PalaceTask_HA_05_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("HA-05");
        }

        [UnityTest]
        public IEnumerator PalaceTask_HA_06_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("HA-06");
        }

        [UnityTest]
        public IEnumerator PalaceTask_WG_01_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("WG-01");
        }

        [UnityTest]
        public IEnumerator PalaceTask_HA_07_CompletesAndPassesFiveChecks()
        {
            yield return RunTaskChecks("HA-07");
        }
    }
}
#endif
