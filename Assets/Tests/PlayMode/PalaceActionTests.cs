#if UNITY_EDITOR
using System.Collections;
using System.IO;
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
using PlayerInput=NatureCalls.Input.PlayerInput;

namespace NatureCalls.Tests
{
    public sealed class PalaceActionTests
    {
        private Playground world;
        private Movement player;
        private PlayerInput input;
        private InteractionContext Context=>new(player,0,false,null);
        [UnitySetUp]
        public IEnumerator Load()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Palace.unity",new LoadSceneParameters(LoadSceneMode.Single));yield return null;
            world=Object.FindFirstObjectByType<Playground>();player=world.OfflinePlayer;input=player.GetComponent<PlayerInput>();input.enabled=false;
            Directory.CreateDirectory("Artifacts/PalaceActions");
        }
        [UnityTearDown]
        public IEnumerator Unload()
        {
            Match.End();var scene=SceneManager.GetSceneByPath("Assets/Scenes/Palace.unity");
            if(!scene.isLoaded)yield break;if(SceneManager.sceneCount==1)SceneManager.CreateScene("Action test cleanup");
            yield return SceneManager.UnloadSceneAsync(scene);
        }
        private void Place(Vector3 p,Vector3 target)
        {
            var controller=player.GetComponent<CharacterController>();controller.enabled=false;player.transform.position=p;player.LookAt(target);controller.enabled=true;Physics.SyncTransforms();
        }
        [UnityTest]
        public IEnumerator LiftingTheTableReleasesItsTeaService()
        {
            var table=Object.FindObjectsByType<PlaceableItem>(FindObjectsSortMode.None)
                .First(t=>t.name=="DiningTable" && t.transform.parent.name=="State dining");
            var cups=Object.FindObjectsByType<PlaceableItem>(FindObjectsSortMode.None)
                .Where(t=>t.name=="Teacup" && Vector3.Distance(t.transform.position,table.transform.position)<1.6f).ToArray();
            Assert.That(cups.Length,Is.EqualTo(6));
            var settings=Object.FindObjectsByType<PlaceableItem>(FindObjectsSortMode.None)
                .Where(t=>t.name=="Service" && Vector3.Distance(t.transform.position,table.transform.position)<1.8f).ToArray();
            Assert.That(settings.Length,Is.EqualTo(6),"Every chair at this table has one loose setting.");
            foreach(var setting in settings)
                Assert.That(setting.GetComponent<BoxCollider>().sharedMaterial.bounciness,Is.InRange(.08f,.25f));
            Place(table.transform.position+Vector3.right*1.04f,table.AimPoint);
            Assert.That(table.Pickup(player),Is.True);
            yield return new WaitForSeconds(.6f);
            foreach(var piece in settings)
            {
                Assert.That(piece.GetComponent<Rigidbody>().useGravity,Is.True);
                Assert.That(piece.transform.position.y,Is.LessThan(PalaceBuilderFloor+.65f));
            }
            foreach(var cup in cups)
            {
                Assert.That(cup.GetComponent<Rigidbody>().useGravity,Is.True);
                Assert.That(cup.transform.position.y,Is.LessThan(PalaceBuilderFloor+.35f));
            }
        }

        [UnityTest]
        public IEnumerator DisplayBaysRespectBodyAndSupport()
        {
            var shelves=Object.FindObjectsByType<PalaceShelf>(FindObjectsSortMode.None);
            Assert.That(shelves.Length,Is.EqualTo(4));
            var appearance=player.GetComponent<PlayerAppearance>();
            var posture=player.GetComponent<Posture>();
            foreach(var shelf in shelves)
            {
                var cup=shelf.GetComponent<PlaceableItem>();
                var feet=shelf.Home+Vector3.forward*.64f;
                feet.y=PalaceBuilderFloor;
                Place(feet,shelf.Home);
                appearance.SetBodyType(PlayerBodyType.Balanced);
                posture.Set(PostureState.Standing);
                Assert.That(cup.CanPickup(player),Is.False,shelf.Bay.ToString());
                if(shelf.Bay==PalaceShelf.Kind.Stool)
                {
                    var stool=Object.FindFirstObjectByType<StepStool>();
                    stool.transform.position=feet-Vector3.up*.04f;
                    Place(feet+Vector3.up*.18f,shelf.Home);
                    Assert.That(StepStool.FindSupport(player,out _),Is.True);
                }
                else if(shelf.Bay==PalaceShelf.Kind.Tall)appearance.SetBodyType(PlayerBodyType.Tall);
                else
                {
                    posture.Set(PostureState.Squatting);
                    if(shelf.Bay==PalaceShelf.Kind.Swift)
                    {
                        Assert.That(cup.CanPickup(player),Is.False);
                        appearance.SetBodyType(PlayerBodyType.Swift);
                    }
                }
                Assert.That(cup.CanPickup(player),Is.True,shelf.Bay.ToString());
                // Sweep the player's actual right hand from its resting position.
                bool reached=false;
                Vector3 shoulder=default;float length=0;
                for(int i=0;i<5 && !reached;i++)
                {
                    var at=new Vector3(shelf.Home.x+.23f,player.transform.position.y,shelf.Home.z+.29f+.08f*i);
                    Place(at,at+Vector3.back+Vector3.up*1.65f);
                    yield return null;
                    appearance.TryGetArm(false,out shoulder,out length);
                    var gait=new NatureCalls.Input.GaitControls();
                    for(int dy=0;dy<48 && !reached;dy++)
                    {
                        gait.UpdateHand(gait.Right,new NatureCalls.Input.Button(true,dy==0,false),
                            new Vector2(0,10),Context,null,true,out _);
                        reached=gait.Right.Target==cup;
                    }
                }
                Assert.That(reached,Is.True,$"{shelf.Bay} shoulder {shoulder} arm {length} cup {shelf.Home}");
                Assert.That(cup.Pickup(player),Is.True);
                Assert.That(cup.Drop(player,feet+Vector3.up+Vector3.forward),Is.True);
                Assert.That(cup.GetComponent<Rigidbody>().useGravity,Is.True);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator GaitFallBlocksMovementWaitsForClearanceAndRetainsItem()
        {
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.transform.position=new Vector3(0,30,0);floor.transform.localScale=new Vector3(10,.2f,10);
            Place(new Vector3(0,30.1f,0),new Vector3(0,31,6));
            for(int i=0;i<6;i++){player.Move(Vector2.zero,.02f);yield return null;}
            var paper=Object.FindFirstObjectByType<PaperRoll>();paper.ApplySharedPickup(player);
            var gait=player.GetComponent<Gait>();
            Assert.That(gait,Is.Not.Null);
            for(int step=0;step<7;step++)
            { int side=step%2==0?-1:1;gait.Tick(side,true,false,.01f);gait.Tick(side*2,true,false,.14f);gait.Tick(0,true,true,step%2==0?.15f:.55f); }
            Assert.That(gait.Falling,Is.False);
            Assert.That(gait.Balance,Is.Zero);
            gait.State.Impact(100);
            gait.Tick(0,false,true,.01f);
            Assert.That(gait.Falling,Is.True);
            var at=player.transform.position;
            player.Move(Vector2.one,.2f);Assert.That(Vector3.Distance(Vector3.ProjectOnPlane(player.transform.position-at,Vector3.up),Vector3.zero),Is.LessThan(.001f));
            Assert.That(player.Jump(),Is.False);Assert.That(input.TryToilet(),Is.False);
            var blocker=GameObject.CreatePrimitive(PrimitiveType.Cube);blocker.transform.position=player.transform.position+Vector3.up*1.6f;blocker.transform.localScale=new Vector3(1,.2f,1);Physics.SyncTransforms();
            for(int i=0;i<300;i++)gait.Tick(0,false,true,.01f);
            Assert.That(gait.Falling,Is.True);Assert.That(gait.FallSeconds,Is.EqualTo(1.05f));
            Object.Destroy(blocker);yield return null;Physics.SyncTransforms();
            foreach(var body in new[]{PlayerBodyType.Swift,PlayerBodyType.Balanced,PlayerBodyType.Tall})
            {
                player.GetComponent<PlayerAppearance>().SetBodyType(body);yield return null;
                Assert.That(float.IsFinite(player.Body.position.y),Is.True);
                var cameraGo=new GameObject("Gait inspection camera");var camera=cameraGo.AddComponent<UnityEngine.Camera>();camera.CopyFrom(world.Camera.Output);camera.enabled=false;camera.cullingMask|=1<<NatureCalls.Camera.CameraController.LocalBodyLayer;
                camera.transform.position=player.transform.position+new Vector3(-2.8f,1.6f,-2.8f);camera.transform.LookAt(player.transform.position+Vector3.up*.6f);Capture(camera,"gait-fall-"+body);Object.Destroy(cameraGo);
                Assert.That(paper.PickedUpBy,Is.SameAs(player));
            }
            for(int i=0;i<76;i++)gait.Tick(0,false,true,.01f);
            Assert.That(gait.Falling,Is.False);Assert.That(gait.Balance,Is.Zero);Object.Destroy(floor);
        }
        [UnityTest]
        public IEnumerator SitLieAndBathUseIndependentBodyPosesAndRestoreControl()
        {
            var appearance=player.GetComponent<PlayerAppearance>();
            foreach(var body in new[]{PlayerBodyType.Swift,PlayerBodyType.Balanced,PlayerBodyType.Tall})
            {
                appearance.SetBodyType(body);yield return null;
                foreach(string name in new[]{"Armchair","Bed","Bath"})
                {
                    var start=Vector3.zero;
                    // Some armchairs face a tea table and are entered from the side. This walks straight in, so it needs a free one.
                    var seat=Object.FindObjectsByType<FurnitureSeat>(FindObjectsSortMode.None).First(s=>
                    {
                        if(s.name!=name)return false;
                        start=s.Anchor.position+s.transform.forward*(name=="Bed"?2.3f:name=="Bath"?1.5f:1.1f);start.y=PalaceBuilderFloor;
                        Place(start,s.Anchor.position);
                        return s.CanInteract(Context);
                    });
                    Assert.That(seat.Perform(Context),Is.True,name+" enter");yield return new WaitForSeconds(.85f);
                    var expected=name=="Bed"?PostureState.Lying:PostureState.Seated;
                    Assert.That(player.GetComponent<Posture>().State,Is.EqualTo(expected));
                    Assert.That(player.GetComponent<PlayerNeeds>().Toileting,Is.False,"Furniture does not start toileting.");
                    Assert.That(input.TryToilet(),Is.False);Assert.That(player.Jump(),Is.False);
                    var position=player.transform.position;player.Move(Vector2.one,.3f);Assert.That(player.transform.position,Is.EqualTo(position));
                    var animator=appearance.ActiveAnimator;
                    var hips=PlayerAppearance.FindBone(animator,HumanBodyBones.Hips);
                    Assert.That(Vector3.Distance(hips.position,seat.Anchor.position),Is.LessThan(.025f));
                    if(name!="Bed")
                    {
                        var upper=PlayerAppearance.FindBone(animator,HumanBodyBones.RightUpperLeg);var lower=PlayerAppearance.FindBone(animator,HumanBodyBones.RightLowerLeg);
                        Assert.That(Vector3.Dot((lower.position-upper.position).normalized,player.transform.forward),Is.GreaterThan(.9f),"Thigh is seated, not an idle standing pose.");
                    }
                    else
                    {
                        var head=PlayerAppearance.FindBone(animator,HumanBodyBones.Head);
                        var torso=(head.position-hips.position).normalized;
                        Assert.That(Mathf.Abs(Vector3.Dot(torso,Vector3.up)),Is.LessThan(.35f),"Body lies horizontally.");
                        Assert.That(Vector3.Dot(torso,seat.Anchor.forward),Is.GreaterThan(.85f),"Head is next to the headboard.");
                        Assert.That(Vector3.Dot(appearance.Body.forward,Vector3.up),Is.GreaterThan(.9f),"Face is above the mattress.");
                    }
                    CapturePose(seat,$"{body}-{name}");
                    Assert.That(input.TryInteract(),Is.True,"E stands up without needing to look back at the seat.");
                    yield return new WaitForSeconds(.75f);
                    Assert.That(player.GetComponent<Posture>().State,Is.EqualTo(PostureState.Standing));
                    Assert.That(player.GetComponent<CharacterController>().enabled,Is.True);
                    Assert.That(Vector3.Distance(player.transform.position,start),Is.LessThan(.01f));
                    Assert.That(seat.Occupant,Is.Null);
                }
            }
        }
        [UnityTest]
        public IEnumerator BedEdgeSitsAndSharesOccupancyWithTheLyingSurface()
        {
            var bed=Object.FindObjectsByType<FurnitureSeat>(FindObjectsSortMode.None).First(s=>s.name=="Bed");
            var edge=bed.GetComponentsInChildren<FurnitureSeat>().Single(s=>s.EdgeSitting);
            var start=edge.Anchor.position+edge.transform.forward*.8f;start.y=PalaceBuilderFloor;
            Place(start,edge.AimPoint);
            Assert.That(edge.Perform(Context),Is.True);yield return new WaitForSeconds(.85f);
            Assert.That(player.GetComponent<Posture>().State,Is.EqualTo(PostureState.Seated));
            Assert.That(bed.Perform(Context),Is.False,"One bed cannot be occupied through both targets.");
            CapturePose(edge,"bed-edge-seated");
            Assert.That(edge.Perform(Context),Is.True);yield return new WaitForSeconds(.75f);
            Assert.That(edge.Occupant,Is.Null);Assert.That(player.GetComponent<Posture>().State,Is.EqualTo(PostureState.Standing));
        }

        [Test]
        public void PalacePlantersAndThronesClearTheirNeighbours()
        {
            var boxes = GameObject.Find("Palace").GetComponentsInChildren<BoxCollider>();
            var props = boxes.Where(box => box.name is "OrangeryPot" or "Throne").ToArray();
            Assert.AreEqual(19, props.Length);
            foreach (var prop in props)
            {
                var bounds = prop.bounds;
                bounds.Expand(-.01f);
                foreach (var other in boxes)
                {
                    if (other == prop || !other.enabled || other.isTrigger ||
                        other.name != "Wall" && !props.Contains(other)) continue;
                    Assert.IsFalse(bounds.Intersects(other.bounds),
                        $"{prop.name} {bounds.center} intersects {other.name} {other.bounds.center}");
                }
            }
        }

        [UnityTest]
        public IEnumerator CabinetsMoveActualPanelsAndTapControlsWater()
        {
            foreach(var cabinet in Object.FindObjectsByType<HingedContainer>(FindObjectsSortMode.None))
            {
                var point=cabinet.transform.position+cabinet.transform.forward*.8f;point.y=cabinet.transform.position.y+.04f;
                Place(point,cabinet.AimPoint);
                if (cabinet.Locked)
                {
                    Assert.IsFalse(cabinet.Perform(Context), "Ordinary interaction must respect the lock");
                    cabinet.ApplyShared(0, new SharedFacilityValue(0));
                }
                Assert.That(cabinet.Hinges.All(h=>h.GetComponentsInChildren<MeshRenderer>().Length>0),Is.True,"Door mesh parts exist.");
                Assert.That(cabinet.Perform(Context),Is.True,cabinet.name+" feet="+player.transform.position+" box="+cabinet.Shape.bounds+" distance="+Vector3.Distance(player.ViewOrigin,cabinet.Shape.ClosestPoint(player.ViewOrigin)));yield return new WaitForSeconds(.5f);
                Assert.That(cabinet.Hinges.All(h=>Quaternion.Angle(h.localRotation,Quaternion.identity)>100),Is.True);
                Assert.That(cabinet.Perform(Context),Is.True,cabinet.name+" feet="+player.transform.position+" box="+cabinet.Shape.bounds+" distance="+Vector3.Distance(player.ViewOrigin,cabinet.Shape.ClosestPoint(player.ViewOrigin)));yield return new WaitForSeconds(.5f);
                Assert.That(cabinet.Hinges.All(h=>Quaternion.Angle(h.localRotation,Quaternion.identity)<1),Is.True);
            }
            var tap=Object.FindObjectsByType<FixtureSwitch>(FindObjectsSortMode.None).First(s=>s.Sink!=null && !s.Sink.IsBroken);
            var position=tap.Sink.transform.position+tap.Sink.transform.forward*.72f;position.y=PalaceBuilderFloor;
            Place(position,tap.AimPoint);Assert.That(tap.Perform(Context),Is.True);yield return null;
            Assert.That(tap.IsOn,Is.True);Assert.That(tap.Effect.activeSelf,Is.True);
            var bucket=Object.FindFirstObjectByType<Bucket>();bucket.Take(player);
            WaterAction.Advance(tap.Sink,Context,0);for(int n=0;n<300;n++){Object.FindFirstObjectByType<PlumbingSystem>().Step(.01f);WaterAction.Advance(tap.Sink,Context,.01f);}Assert.That(bucket.WaterLitres,Is.EqualTo(3).Within(.01f));
            Assert.That(tap.Perform(Context),Is.True);yield return null;Assert.That(tap.Effect.activeSelf,Is.False);
            Assert.That(tap.Sink.Perform(Context),Is.False,"Closed tap cannot supply water.");
        }
        [UnityTest]
        public IEnumerator PalaceFirstCSeatsWithoutStartingReliefAndKeepsPhysicalFlushing()
        {
            var toilet=Object.FindFirstObjectByType<Toilet>();
            var front=toilet.TargetCenter+toilet.SittingRotation*Vector3.forward*.8f;front.y=PalaceBuilderFloor;Place(front,toilet.TargetCenter);
            Assert.That(Toilet.AtPlayer(player),Is.SameAs(toilet));
            Assert.That(input.TryToilet(),Is.True);
            yield return new WaitForSeconds(.85f);
            Assert.That(player.GetComponent<Posture>().State,Is.EqualTo(PostureState.Seated));Assert.That(toilet.IsOccupied,Is.True);
            Assert.That(player.GetComponent<PlayerNeeds>().Toileting,Is.False);
            Assert.That(toilet.Stand(player),Is.True);yield return new WaitForSeconds(.75f);
            toilet.AddBowlStool();
            var flush=Object.FindObjectsByType<ToiletFlushButton>(FindObjectsSortMode.None).Single(f=>f.Toilet==toilet);
            var p=flush.AimPoint+toilet.transform.forward*.55f;p.y=PalaceBuilderFloor;Place(p,flush.AimPoint);
            Assert.That(flush.Perform(Context),Is.True);Assert.That(toilet.BowlStools,Is.Zero);Assert.That(toilet.FlushCount,Is.GreaterThan(0));
            var key=flush.transform.Find("Flush enamel");
            yield return new WaitForSeconds(.08f);
            Assert.That(key.localPosition.z,Is.LessThan(-.005f));
            yield return new WaitForSeconds(.4f);
            Assert.That(key.localPosition,Is.EqualTo(Vector3.zero));
        }
        [UnityTest]
        public IEnumerator OneHeldItemIsAttachedToHandAndRenderedInTheMirror()
        {
            var flower=Object.FindObjectsByType<PlaceableItem>(FindObjectsSortMode.None).First(p=>p.name=="Flowers");
            var point=flower.transform.position+Vector3.forward*.7f;point.y=PalaceBuilderFloor;Place(point,flower.AimPoint);
            Assert.That(flower.Pickup(player),Is.True);
            var second=Object.FindObjectsByType<PlaceableItem>(FindObjectsSortMode.None).First(p=>p!=flower);
            Assert.That(second.Pickup(player),Is.False);Assert.That(Item.CountCarriedBy(player),Is.EqualTo(1));
            var mirror=Object.FindObjectsByType<PlanarMirror>(FindObjectsSortMode.None).First(m=>m.transform.parent.name=="Wardrobe");
            point=mirror.Surface.transform.position-mirror.Surface.transform.forward*1.65f;point.y=PalaceBuilderFloor;Place(point,mirror.Surface.bounds.center);
            yield return null;yield return null;yield return null;
            var visual=flower.GetComponent<HeldItemVisual>();Assert.That(visual.Visual,Is.Not.Null);
            Assert.That(visual.Visual.transform.parent,Is.EqualTo(player.GetComponent<PlayerAppearance>().GetHandBone(false)));
            Assert.That(mirror.RenderReflection(),Is.True);
            Assert.That((mirror.ReflectionCamera.cullingMask & (1<<NatureCalls.Camera.CameraController.LocalBodyLayer))!=0,Is.True);
            Assert.That(visual.Visual.GetComponentsInChildren<Renderer>().Any(r=>GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(mirror.ReflectionCamera),r.bounds)),Is.True,"Hand-held object is inside the reflected camera frustum.");
            float peak=0;
            for(float until=Time.time+.9f;Time.time<until;)
            {
                peak=Mathf.Max(peak,Quaternion.Angle(Quaternion.identity,visual.Visual.transform.localRotation));
                yield return null;
            }
            Assert.That(peak,Is.GreaterThan(.2f));
            Assert.That(Quaternion.Angle(Quaternion.identity,visual.Visual.transform.localRotation),Is.LessThan(.15f));
            SaveTexture(mirror.ReflectionCamera.targetTexture,"mirror-held-flower");
            Capture(world.Camera.Output,"mirror-first-person");
            Place(new Vector3(0,PalaceBuilderFloor,12),new Vector3(0,PalaceBuilderFloor,16));
            Assert.That(flower.Place(player),Is.True,"F placement releases the hand.");yield return null;
            Assert.That(Item.CountCarriedBy(player),Is.Zero);Assert.That(visual.Visual,Is.Null);
        }
        private void CapturePose(FurnitureSeat seat,string label)
        {
            var go=new GameObject("Action inspection camera");var camera=go.AddComponent<UnityEngine.Camera>();camera.CopyFrom(world.Camera.Output);camera.enabled=false;
            camera.cullingMask|=1<<NatureCalls.Camera.CameraController.LocalBodyLayer;
            camera.transform.position=seat.Anchor.position+seat.transform.right*2.6f+seat.transform.forward*1.4f+Vector3.up*1.1f;
            if(seat.EdgeSitting){camera.transform.position=seat.Anchor.position+seat.transform.forward*1.3f+Vector3.up*1.2f;camera.fieldOfView=75;}
            if(seat.name=="Bath")camera.transform.position=seat.Anchor.position-seat.transform.right*1.8f+seat.transform.forward*.7f+Vector3.up*1.4f;
            camera.transform.LookAt(seat.Anchor.position+Vector3.up*.25f);Capture(camera,label);Object.Destroy(go);
        }
        private static void Capture(UnityEngine.Camera camera,string name)
        {
            var texture=RenderTexture.GetTemporary(960,540,24);var old=camera.targetTexture;
            camera.targetTexture=texture;camera.Render();SaveTexture(texture,name);camera.targetTexture=old;RenderTexture.ReleaseTemporary(texture);
        }
        private static void SaveTexture(RenderTexture texture,string name)
        {
            var previous=RenderTexture.active;RenderTexture.active=texture;var image=new Texture2D(texture.width,texture.height,TextureFormat.RGB24,false);
            image.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0);image.Apply();File.WriteAllBytes("Artifacts/PalaceActions/"+name+".png",image.EncodeToPNG());RenderTexture.active=previous;Object.Destroy(image);
        }
        private const float PalaceBuilderFloor=1.84f;
        [UnityTest]
        public IEnumerator RepairToolsAreInsideSeparateCabinetsAndRequireOpening()
        {
            var tools=Object.FindObjectsByType<Item>(FindObjectsSortMode.None).Where(i=>i is Wrench || i is Plunger || i is Screwdriver).ToArray();
            Assert.That(tools.Length,Is.EqualTo(3));
            Assert.That(tools.Select(i=>i.PickupContainer).Distinct().Count(),Is.EqualTo(3));
            foreach(var tool in tools)
            {
                var cabinet=tool.PickupContainer;Assert.That(cabinet,Is.Not.Null);
                Assert.That(tool.transform.IsChildOf(cabinet.transform),Is.True);
                var feet=cabinet.transform.TransformPoint(new Vector3(0,0,.85f));feet.y=PalaceBuilderFloor;
                Place(feet,tool.AimPoint);Assert.That(tool.CanPickup(player),Is.False,"Closed cabinet: "+tool.name);
                Assert.That(cabinet.Perform(Context),Is.True);yield return new WaitForSeconds(.6f);
                var cameraObject=new GameObject("Cabinet inspection camera");var camera=cameraObject.AddComponent<UnityEngine.Camera>();
                camera.cullingMask&=~(1<<NatureCalls.Camera.CameraController.LocalBodyLayer);
                camera.transform.position=cabinet.transform.TransformPoint(new Vector3(0,.65f,1.8f));camera.transform.LookAt(cabinet.transform.TransformPoint(new Vector3(0,.5f,0)));
                Capture(camera,"cabinet-"+tool.GetType().Name);Object.Destroy(cameraObject);
                Place(feet,tool.AimPoint);Assert.That(tool.CanPickup(player),Is.True,tool.name);
                Assert.That(InteractionRegistry.Resolve(Context,player.ViewRay),Is.SameAs(tool),"Open cabinet must allow targeting "+tool.name);
                Assert.That(input.TryInteract(),Is.True);Assert.That(tool.PickedUpBy,Is.SameAs(player));
                Assert.That(tool.Throw(player,Vector3.forward),Is.True);yield return null;
                Assert.That(cabinet.Perform(Context),Is.True);
                var dropped=tool.transform.position;var nearby=dropped-Vector3.forward*.5f;nearby.y=PalaceBuilderFloor;
                Place(nearby,dropped);Assert.That(tool.Pickup(player),Is.True,"Dropped tool stays available after its original cabinet closes.");
                tool.Store(dropped);
            }
        }
        [UnityTest]
        public IEnumerator EveryMovableObjectCanBePickedAndPlacedAndCurtainsAndLightsSwitch()
        {
            foreach(var item in Object.FindObjectsByType<PlaceableItem>(FindObjectsSortMode.None))
            {
                if(item.TryGetComponent<PalaceShelf>(out var bay))
                {
                    player.GetComponent<PlayerAppearance>().SetBodyType(bay.Bay==PalaceShelf.Kind.Swift ? PlayerBodyType.Swift : PlayerBodyType.Tall);
                    player.GetComponent<Posture>().Set(bay.Bay is PalaceShelf.Kind.Swift or PalaceShelf.Kind.Crouch ? PostureState.Squatting : PostureState.Standing);
                }
                var original=item.transform.position;var rotation=item.transform.rotation;
                var start=original+Vector3.forward*.65f;start.y=item.transform.parent!=null && item.transform.parent.name=="Entrance hall"?.04f:PalaceBuilderFloor;
                Place(start,item.AimPoint);Assert.That(item.Pickup(player),Is.True,item.name+" pickup");
                player.GetComponent<Posture>().Set(PostureState.Standing);
                Place(new Vector3(0,PalaceBuilderFloor,10),new Vector3(5,PalaceBuilderFloor,10));
                Assert.That(item.Place(player),Is.True,item.name+" placement on clear floor");yield return null;
                item.Store(original);item.ApplySharedRest(original,rotation);
            }
            var curtain=Object.FindFirstObjectByType<Curtain>();Assert.That(curtain,Is.Not.Null);
            var p=curtain.transform.position+curtain.transform.forward*.7f;p.y=curtain.transform.position.y-.66f+.04f;Place(p,curtain.AimPoint);
            var left=curtain.transform.Find("Left curtain");
            var right=curtain.transform.Find("Right curtain");
            Assert.That(left.localScale.x,Is.LessThan(.5f),"Open silk bunches at the jamb.");
            Assert.That(curtain.Perform(Context),Is.True);yield return new WaitForSeconds(1);Assert.That(curtain.Drawn,Is.True);
            Assert.That(left.localScale.x,Is.EqualTo(1).Within(.01f));
            Assert.That(right.localPosition.x,Is.EqualTo(0).Within(.01f));
            Assert.That(curtain.Perform(Context),Is.True);yield return new WaitForSeconds(1);Assert.That(curtain.Drawn,Is.False);
            Assert.That(left.localScale.x,Is.EqualTo(.4f).Within(.01f));
            Assert.That(right.localPosition.x,Is.EqualTo(.6f).Within(.01f));
            var light=Object.FindObjectsByType<FixtureSwitch>(FindObjectsSortMode.None).First(s=>s.Label=="灯");
            p=light.transform.position+Vector3.right*.5f;p.y=light.transform.position.y-1.2f+.04f;Place(p,light.AimPoint);
            Assert.That(light.Perform(Context),Is.True);yield return null;Assert.That(light.Effect.activeSelf,Is.False);
            Assert.That(light.EmissiveParts.All(r=>!r.enabled),Is.True);
        }
    }
}
#endif
