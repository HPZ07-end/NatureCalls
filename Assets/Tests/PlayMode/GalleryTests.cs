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
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.Tests
{
    public sealed class GalleryTests
    {
        private const string ScenePath = "Assets/Scenes/Gallery.unity";

        [UnityTest]
        public IEnumerator GalleryHasWalkableRoomEntrancesAndVisibleCeilings()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var world = Object.FindFirstObjectByType<Playground>();
            Assert.That(world.Spawns.Length, Is.EqualTo(4));
            var player = world.OfflinePlayer;
            Assert.That(player, Is.Not.Null);
            Assert.That(Object.FindObjectsByType<Toilet>(FindObjectsSortMode.None), Has.Length.EqualTo(4));
            Assert.That(Object.FindObjectsByType<Urinal>(FindObjectsSortMode.None), Has.Length.EqualTo(2));
            var gallery = GameObject.Find("Gallery").transform;
            var directory = Path.Combine(Application.dataPath, "..", "Artifacts", "GalleryPreview");
            Directory.CreateDirectory(directory);
            foreach (var name in new[] { "Rococo", "Impressionism", "Expressionism", "PopArt" })
            {
                var room = gallery.Find(name);
                Assert.That(room.Find("Ceiling").GetComponent<MeshRenderer>().enabled, Is.True, name);
                Place(player, room.TransformPoint(new Vector3(0, .035f, -.75f)), room.forward);
                var controller = player.GetComponent<CharacterController>();
                for (int i = 0; i < 18; ++i) controller.Move(room.forward * .11f);
                Assert.That(room.InverseTransformPoint(player.transform.position).z, Is.GreaterThan(1.14f), name);
                Assert.That(Physics.Raycast(player.ViewOrigin, Vector3.up, out var hit, 4f), Is.True, name);
                Assert.That(hit.transform.name, Is.EqualTo("Ceiling"), name);
                player.LookAt(room.TransformPoint(new Vector3(0, 1.55f, name == "PopArt" ? 4.9f : 6.35f)));
                yield return null;
                yield return null;
                Capture(world.Camera.Output, Path.Combine(directory, name + ".png"));
                var camera = world.Camera.Output;
                var oldPosition = camera.transform.position;
                var oldRotation = camera.transform.rotation;
                var hidden = new[] { "Ceiling", "Front left", "Front right", "Doorway header" }
                    .Select(piece => room.Find(piece).GetComponent<Renderer>())
                    .Concat(gallery.GetComponentsInChildren<Renderer>().Where(renderer => renderer.enabled &&
                        (!renderer.transform.IsChildOf(room) || name == "Rococo" &&
                            (renderer.name is "Bath ceiling" or "Dressing ceiling" or "WC ceiling"))))
                    .ToArray();
                foreach (var renderer in hidden) renderer.enabled = false;
                try
                {
                    float depth = name == "PopArt" ? 5.75f : name == "Rococo" ? 9.45f : 7.7f;
                    camera.transform.position = room.TransformPoint(new Vector3(0, name == "PopArt" ? 8.1f : name == "Rococo" ? 12.75f : 10.5f, -1.2f));
                    camera.transform.LookAt(room.TransformPoint(new Vector3(0, .35f, depth * .47f)));
                    Capture(camera, Path.Combine(directory, name + "-layout.png"));
                    if (name == "Rococo")
                    {
                        var screen = room.GetComponentInChildren<FoldingScreen>();
                        var closed = screen.ReadShared(0);
                        screen.ApplyShared(0,new SharedFacilityValue(1));
                        try { Capture(camera,Path.Combine(directory,"Rococo-layout-open.png")); }
                        finally { screen.ApplyShared(0,closed); }
                    }
                }
                finally
                {
                    camera.transform.SetPositionAndRotation(oldPosition, oldRotation);
                    foreach (var renderer in hidden) renderer.enabled = true;
                }
            }
        }

        [UnityTest]
        public IEnumerator GalleryPalaceDoorwayAndBathScreensSlideAndTheDoorwayCanBeFastened()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var world = Object.FindFirstObjectByType<Playground>();
            var player = world.OfflinePlayer;
            var input = player.GetComponent<PlayerInput>();
            var park = GameObject.Find("Impressionism").transform;
            var cloth = park.GetComponentInChildren<ClothStrip>();
            Place(player, park.TransformPoint(new Vector3(-3.36f,.045f,2.47f)), -park.right);
            TestAim.AimAt(player, cloth);
            Assert.That(input.TryInteract(), Is.True);
            Assert.That(cloth.PickedUpBy, Is.SameAs(player));

            var palace = GameObject.Find("Rococo").transform;
            var curtain = palace.GetComponentInChildren<Curtain>();
            var doorway = palace.Find("Dressing room/Dressing doorway lintel");
            Assert.That(curtain.transform.position.z,Is.EqualTo(doorway.position.z).Within(.02f));
            Assert.That(Mathf.Abs(curtain.transform.position.x-doorway.position.x),Is.LessThan(.20f));
            var atCurtain = new Vector3(curtain.transform.position.x,.045f,curtain.transform.position.z) - palace.right*.56f;
            Place(player, atCurtain, palace.right);
            TestAim.AimAt(player, curtain);
            Assert.That(input.TryInteract(), Is.True);
            Assert.That(cloth.Stored && curtain.TieRibbon.activeSelf, Is.True);
            Assert.That(input.TryInteract(), Is.True);
            Assert.That(cloth.PickedUpBy, Is.SameAs(player));
            Assert.That(curtain.TieRibbon.activeSelf, Is.False);
            Place(player, palace.TransformPoint(new Vector3(0,.045f,1.3f)), palace.forward);
            Assert.That(input.TryAction(), Is.True, "F sets the cloth on a stable surface.");
            Assert.That(cloth.PickedUpBy, Is.Null);

            Place(player, atCurtain, palace.right);
            TestAim.AimAt(player, curtain);
            Assert.That(input.TryInteract(), Is.True);
            Assert.That(curtain.Drawn, Is.True);
            Assert.That(curtain.Slide.IsMoving, Is.True);
            Assert.That(input.TryInteract(), Is.True);
            Assert.That(curtain.Drawn, Is.False);

            var screen = palace.GetComponentInChildren<FoldingScreen>();
            Place(player, palace.TransformPoint(new Vector3(0,.045f,6.9f)), palace.forward);
            TestAim.AimAt(player, screen);
            Assert.That(screen.IsOpen, Is.False);
            foreach (float side in new[] { -1.28f,0,1.28f })
            {
                var start = palace.TransformPoint(new Vector3(side,1f,7.48f));
                Assert.That(Physics.RaycastAll(start,palace.forward,.48f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide)
                    .Any(hit => hit.collider.transform != screen.transform && hit.collider.transform.IsChildOf(screen.transform)),
                    Is.True,$"The closed screen must cover the bath opening at x={side}.");
            }
            Assert.That(input.TryInteract(), Is.True);
            Assert.That(screen.IsOpen, Is.True);
            Assert.That(screen.IsMoving, Is.True);
            var left = screen.transform.Find("Left sliding panel");
            var right = screen.transform.Find("Right sliding panel");
            float leftClosed = left.localPosition.x;
            float rightClosed = right.localPosition.x;
            yield return new WaitForSeconds(.30f);
            Assert.That(screen.IsMoving, Is.True);
            Assert.That(left.localPosition.x, Is.LessThan(leftClosed-.05f));
            Assert.That(right.localPosition.x, Is.GreaterThan(rightClosed+.05f));
            Assert.That(left.localRotation,Is.EqualTo(Quaternion.identity));
            Assert.That(right.localRotation,Is.EqualTo(Quaternion.identity));
            yield return new WaitForSeconds(.70f);
            Assert.That(screen.IsMoving, Is.False);
            var centre = palace.TransformPoint(new Vector3(0,1.0f,7.5f));
            Assert.That(Physics.RaycastAll(centre,palace.forward,.49f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide)
                .Any(hit => hit.collider.transform != screen.transform && hit.collider.transform.IsChildOf(screen.transform)), Is.False);

            Place(player,palace.TransformPoint(new Vector3(.10f,.045f,5.75f)),palace.forward);
            player.LookAt(palace.TransformPoint(new Vector3(.12f,1.11f,8.24f)));
            yield return null;
            yield return null;
            var directory = Path.Combine(Application.dataPath,"..","Artifacts","GalleryPreview");
            Directory.CreateDirectory(directory);
            Capture(world.Camera.Output,Path.Combine(directory,"Rococo-bath-open.png"));

            Place(player,palace.TransformPoint(new Vector3(0,.045f,6.9f)),palace.forward);
            TestAim.AimAt(player,screen);
            Assert.That(input.TryInteract(), Is.True);
            Assert.That(screen.IsOpen, Is.False);
            yield return new WaitForSeconds(1f);
            Assert.That(left.localPosition.x, Is.EqualTo(leftClosed).Within(.002f));
            Assert.That(right.localPosition.x, Is.EqualTo(rightClosed).Within(.002f));
        }

        [UnityTest]
        public IEnumerator GalleryPalaceHasCollectibleVanityPropsAndAnAccessibleDressingRoom()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var world = Object.FindFirstObjectByType<Playground>();
            var player = world.OfflinePlayer;
            var input = player.GetComponent<PlayerInput>();
            var palace = GameObject.Find("Rococo").transform;
            var foyer = palace.Find("Floor").GetComponent<BoxCollider>().bounds.size;
            Assert.That(foyer.x, Is.EqualTo(foyer.z).Within(.005f));
            var bath = palace.Find("Bath alcove");
            var tub = bath.Find("RococoBathtub").GetComponent<BoxCollider>().bounds;
            var sideWalls = bath.GetComponentsInChildren<BoxCollider>().Where(box => box.name == "Bath alcove side")
                .OrderBy(box => box.bounds.center.x).ToArray();
            Assert.That(tub.min.x, Is.EqualTo(sideWalls[0].bounds.max.x).Within(.012f));
            Assert.That(tub.max.x, Is.EqualTo(sideWalls[1].bounds.min.x).Within(.012f));
            Assert.That(tub.max.z, Is.EqualTo(bath.Find("Bath back wall").GetComponent<Collider>().bounds.min.z).Within(.012f));
            Assert.That(tub.min.z, Is.EqualTo(palace.Find("Floor").GetComponent<Collider>().bounds.max.z).Within(.012f));

            var vanity = palace.Find("West vanity");
            var bottles = vanity.GetComponentsInChildren<PlaceableItem>();
            Assert.That(bottles, Has.Length.EqualTo(5));
            var basinParts = vanity.GetComponentsInChildren<MeshRenderer>();
            var lip = basinParts.Single(renderer => renderer.name.StartsWith("Jade basin lip"));
            var bowl = basinParts.Single(renderer => renderer.name.StartsWith("Jade basin bowl"));
            var drain = basinParts.Single(renderer => renderer.name.StartsWith("Recessed waste aperture"));
            Assert.That(lip.bounds.max.y, Is.InRange(1.02f,1.05f));
            Assert.That(lip.bounds.max.y - bowl.bounds.min.y, Is.GreaterThan(.18f));
            Assert.That(drain.bounds.center.y, Is.EqualTo(bowl.bounds.min.y).Within(.04f));
            var mirror = vanity.GetComponentInChildren<PlanarMirror>();
            player.GetComponent<PlayerAppearance>().SetBodyType(PlayerBodyType.Balanced);
            Place(player, palace.TransformPoint(new Vector3(-2.56f,.045f,2.53f)), -palace.right);
            player.LookAt(new Vector3(mirror.Surface.bounds.center.x,player.ViewOrigin.y,player.ViewOrigin.z));
            yield return null;
            yield return null;
            var eyeInMirror = new Vector3(mirror.Surface.bounds.center.x,player.ViewOrigin.y,player.ViewOrigin.z);
            Assert.That(eyeInMirror.y, Is.InRange(mirror.Surface.bounds.min.y+.05f,mirror.Surface.bounds.max.y-.05f));
            var viewportPoint = world.Camera.Output.WorldToViewportPoint(eyeInMirror);
            Assert.That(viewportPoint.z,Is.GreaterThan(0));
            Assert.That(viewportPoint.x,Is.InRange(.1f,.9f));
            Assert.That(viewportPoint.y,Is.InRange(.1f,.9f));
            Assert.That(mirror.UpdateView(),Is.True);
            var directory = Path.Combine(Application.dataPath,"..","Artifacts","GalleryPreview");
            Directory.CreateDirectory(directory);
            Capture(world.Camera.Output,Path.Combine(directory,"Rococo-balanced-mirror.png"));
            Place(player, palace.TransformPoint(new Vector3(-1.40f,.045f,2.18f)), -palace.right);
            player.LookAt(vanity.TransformPoint(new Vector3(0,1.27f,-.11f)));
            yield return null;
            yield return null;
            Capture(world.Camera.Output,Path.Combine(directory,"Rococo-vanity.png"));
            Place(player, palace.TransformPoint(new Vector3(-2.93f,.045f,2.48f)), -palace.right);
            player.LookAt(lip.bounds.center);
            yield return null;
            yield return null;
            Capture(world.Camera.Output,Path.Combine(directory,"Rococo-basin.png"));
            foreach (var bottle in bottles)
            {
                var rest = bottle.transform.position;
                var rotation = bottle.transform.rotation;
                var feet = new Vector3(rest.x,.045f,rest.z) + palace.right*.82f;
                Place(player,feet,-palace.right);
                TestAim.AimAt(player,bottle);
                Assert.That(input.TryInteract(), Is.True, bottle.name);
                Assert.That(bottle.PickedUpBy,Is.SameAs(player),bottle.name);
                bottle.ApplySharedRest(rest,rotation);
            }

            Place(player,palace.TransformPoint(new Vector3(1.30f,.045f,1.91f)),palace.right);
            var controller = player.GetComponent<CharacterController>();
            for (int i = 0; i < 13; i++) controller.Move(palace.right*.109f);
            Assert.That(palace.InverseTransformPoint(player.transform.position).x,Is.GreaterThan(2.53f));
            var toolbox = palace.GetComponentInChildren<Toolbox>();
            TestAim.AimAt(player,toolbox);
            Assert.That(input.TryInteract(),Is.True);
            Assert.That(Item.FindCarriedBy(player),Is.SameAs(toolbox.Wrench));
        }

        [UnityTest]
        public IEnumerator GalleryValveIsolatesItsRoomAndBucketCanFillAndPour()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var input = player.GetComponent<PlayerInput>();
            var park = GameObject.Find("Impressionism").transform;
            var bucket = park.GetComponentInChildren<Bucket>();
            Place(player, park.TransformPoint(new Vector3(-3.34f,.045f,1.46f)), -park.right);
            TestAim.AimAt(player, bucket);
            Assert.That(input.TryInteract(), Is.True);
            Assert.That(bucket.PickedUpBy, Is.SameAs(player));

            var mosaic = GameObject.Find("PopArt").transform;
            var valve = mosaic.GetComponentInChildren<WaterValve>();
            var sink = mosaic.GetComponentInChildren<Sink>();
            var toilet = mosaic.GetComponentInChildren<Toilet>();
            Assert.That(sink.ConnectedPipe, Is.SameAs(valve.Pipe));
            Assert.That(toilet.ConnectedPipe, Is.SameAs(valve.Pipe));
            Place(player, mosaic.TransformPoint(new Vector3(.41f,.045f,4.52f)), mosaic.forward);
            TestAim.AimAt(player, valve);
            Assert.That(input.TryInteract(), Is.True);
            Assert.That(valve.Open, Is.False);
            Assert.That(park.GetComponentInChildren<Pipe>().HasSupply, Is.True);
            var context = new InteractionContext(player, 0, false, null);
            Assert.That(sink.CanInteract(context), Is.False);
            Assert.That(toilet.GetComponentInChildren<ToiletFlushButton>().CanInteract(context), Is.False);
            Assert.That(input.TryInteract(), Is.True);
            Assert.That(valve.Open, Is.True);

            Place(player, mosaic.TransformPoint(new Vector3(-.72f,.045f,4.42f)), mosaic.forward);
            TestAim.AimAt(player, sink);
            Assert.That(input.TryInteract(), Is.True);
            Assert.That(bucket.HasWater, Is.True);
            Place(player, mosaic.TransformPoint(new Vector3(.36f,.045f,2.93f)), -mosaic.forward);
            Assert.That(input.TryAction(), Is.True);
            Assert.That(bucket.HasWater, Is.False);
            Assert.That(Object.FindObjectsByType<Mess>(FindObjectsSortMode.None).Any(m => m.Kind == MessKind.Puddle), Is.True);
            Assert.That(input.TryAction(), Is.True, "F places the empty bucket.");
            Assert.That(bucket.PickedUpBy, Is.Null);
        }

        [UnityTest]
        public IEnumerator GalleryToiletsCanBeReachedUsedAndFlushed()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var world = Object.FindFirstObjectByType<Playground>();
            var player = world.OfflinePlayer;
            var input = player.GetComponent<PlayerInput>();
            var fixtures = Object.FindObjectsByType<Toilet>(FindObjectsSortMode.None);
            Assert.That(fixtures, Has.Length.EqualTo(4));
            foreach (var fixture in fixtures)
            {
                var stall = fixture.GetComponentInParent<StallDoor>();
                bool palaceStall = stall != null && stall.name == "Palace toilet compartment";
                var front = fixture.Anchor.forward;
                var controller = player.GetComponent<CharacterController>();
                if (stall != null)
                {
                    if (palaceStall)
                    {
                        var leafWidth = stall.DoorColliderPivot.GetComponent<BoxCollider>().size.x;
                        Assert.That(leafWidth,Is.InRange(.99f,1.08f));
                        Assert.That(stall.DoorLeaf.GetComponentsInChildren<Transform>().Count(part => part.name == "RococoWcPull"),
                            Is.EqualTo(2));
                        var preview = Path.Combine(Application.dataPath,"..","Artifacts","GalleryPreview");
                        Directory.CreateDirectory(preview);
                        Place(player,stall.transform.TransformPoint(new Vector3(-.12f,.045f,-2.10f)),-front);
                        player.LookAt(stall.transform.TransformPoint(new Vector3(0,1.13f,-.11f)));
                        yield return null;
                        yield return null;
                        Capture(world.Camera.Output,Path.Combine(preview,"Rococo-wc-closed.png"));
                    }
                    Place(player, stall.transform.TransformPoint(new Vector3(0, .045f, -.55f)), -front);
                    if (stall.State != StallDoorState.Open)
                    {
                        TestAim.AimAt(player,stall);
                        Assert.That(input.TryInteract(),Is.True);
                        Assert.That(stall.State,Is.EqualTo(StallDoorState.Open));
                    }
                    for (int step = 0; step < 13; step++) controller.Move(-front * .11f);
                    Assert.That(StallDoor.Containing(player), Is.SameAs(stall));
                }
                else Place(player, fixture.transform.position + front * .64f + Vector3.up * .045f, -front);

                Transit.Ready(player);
                Assert.That(input.TryToilet(), Is.True);
                Assert.That(fixture.Occupant, Is.SameAs(player), fixture.transform.parent.name);
                Assert.That(input.CancelAim(), Is.True);
                Assert.That(fixture.IsOccupied, Is.False);
                var flush = fixture.GetComponentInChildren<ToiletFlushButton>();
                Assert.That(flush, Is.Not.Null, fixture.transform.parent.name);
                if (palaceStall)
                {
                    var preview = Path.Combine(Application.dataPath,"..","Artifacts","GalleryPreview");
                    Place(player,stall.transform.TransformPoint(new Vector3(-.18f,.045f,-.58f)),-front);
                    player.LookAt(stall.transform.TransformPoint(new Vector3(.22f,.86f,1.56f)));
                    yield return null;
                    yield return null;
                    Capture(world.Camera.Output,Path.Combine(preview,"Rococo-wc-open.png"));
                    Place(player,stall.transform.TransformPoint(new Vector3(0,.045f,-.55f)),-front);
                    for (int step = 0; step < 17; step++) controller.Move(-front * .11f);
                    Assert.That(flush.CanInteract(new InteractionContext(player,0,false,null)),Is.True,
                        $"Flush distance: {Vector3.Distance(player.transform.position,flush.AimPoint):F2} m");
                }
                TestAim.AimAt(player, flush);
                Assert.That(input.TryInteract(), Is.True, $"{fixture.transform.parent.name} focus: {input.Focus?.Target?.name}");
                Assert.That(fixture.FlushCount, Is.EqualTo(1));
                if (palaceStall)
                {
                    Place(player,stall.transform.TransformPoint(new Vector3(0,.045f,.94f)),-front);
                    var paper = stall.GetComponentInChildren<PaperRoll>();
                    Assert.That(paper,Is.Not.Null);
                    var rest = paper.transform.position;
                    var rotation = paper.transform.rotation;
                    TestAim.AimAt(player,paper);
                    Assert.That(input.TryInteract(),Is.True);
                    Assert.That(paper.PickedUpBy,Is.SameAs(player));
                    paper.ApplySharedRest(rest,rotation);
                }
            }
        }

        [UnityTest]
        public IEnumerator GalleryPalaceUsesLocalPigmentMaterialsForDryDirtAndWetTraces()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var world = Object.FindFirstObjectByType<Playground>();
            var palace = GameObject.Find("Rococo").transform;
            var palette = palace.GetComponent<PaintedMessAppearance>();
            var dryPoint = palace.TransformPoint(new Vector3(-2.70f,.01f,3.23f));
            var wetPoint = palace.TransformPoint(new Vector3(-2.72f,.01f,3.85f));
            var puddlePoint = palace.TransformPoint(new Vector3(-2.54f,.01f,4.28f));

            Assert.That(AddAndReadPigment(world,MessKind.Dropping,dryPoint),Is.SameAs(palette.DryPigment));
            Assert.That(AddAndReadPigment(world,MessKind.LooseStool,wetPoint),Is.SameAs(palette.WetPigment));
            Assert.That(AddAndReadPigment(world,MessKind.Puddle,puddlePoint),Is.SameAs(palette.PuddlePigment));
            Assert.That(AddAndReadPigment(world,MessKind.Puddle,palace.TransformPoint(new Vector3(0,.01f,-1.4f))),
                Is.SameAs(MessArt.Current.Urine));
            world.AddMess(MessKind.Puddle,puddlePoint+palace.forward*.30f);
            yield return null;
            yield return null;
            var trails = Object.FindFirstObjectByType<PuddleTrails>();
            var wetTrail = trails.GetComponentsInChildren<LineRenderer>().Single(line => line.enabled);
            Assert.That(wetTrail.sharedMaterial,Is.SameAs(palette.PuddlePigment));

            var directory = Path.Combine(Application.dataPath,"..","Artifacts","GalleryPreview");
            Directory.CreateDirectory(directory);
            Place(world.OfflinePlayer,palace.TransformPoint(new Vector3(-2.35f,.045f,2.10f)),palace.forward);
            world.OfflinePlayer.LookAt(Vector3.Lerp(dryPoint,puddlePoint,.46f));
            yield return null;
            yield return null;
            Capture(world.Camera.Output,Path.Combine(directory,"Rococo-pigment-near.png"));
        }

        private static Material AddAndReadPigment(Playground world, MessKind kind, Vector3 point)
        {
            var mess = world.Messes[world.AddMess(kind,point)];
            return mess.GetComponent<MessLook>().Look.GetComponentInChildren<Renderer>().sharedMaterial;
        }

        [UnityTest]
        public IEnumerator TallGetsHighPaperDirectlyAndSwiftMustPlaceAndClimbStool()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var world = Object.FindFirstObjectByType<Playground>();
            var player = world.OfflinePlayer;
            var input = player.GetComponent<PlayerInput>();
            var appearance = player.GetComponent<PlayerAppearance>();
            var room = GameObject.Find("Impressionism").transform;
            var paper = room.GetComponentsInChildren<PaperRoll>().Single(p => p.StandingReachFloor != null);
            var stool = room.GetComponentInChildren<StepStool>();
            var shelf = room.Find("High supplies");
            var reach = shelf.position - room.forward * .63f + Vector3.up * .045f;

            appearance.SetBodyType(PlayerBodyType.Tall);
            Place(player, reach, room.forward);
            TestAim.AimAt(player, paper);
            Assert.That(input.TryInteract(), Is.True, "Tall can collect from the floor.");
            Assert.That(paper.PickedUpBy, Is.SameAs(player));
            paper.ApplySharedRest(shelf.position - room.forward * .05f + Vector3.up * 2.10f, Quaternion.identity);
            Physics.SyncTransforms();

            appearance.SetBodyType(PlayerBodyType.Swift);
            TestAim.AimAt(player, paper);
            Assert.That(input.TryInteract(), Is.False, "Swift cannot collect from the floor.");
            Place(player, reach + Vector3.up * .46f, room.forward);
            TestAim.AimAt(player, paper);
            Assert.That(input.TryInteract(), Is.False, "Jump height alone does not bypass a high shelf.");

            Place(player, stool.transform.position - room.forward * .65f + Vector3.up * .04f, room.forward);
            TestAim.AimAt(player, stool);
            Assert.That(input.TryInteract(), Is.True, "E picks up the step stool.");
            Place(player, reach - room.forward * .90f, room.forward);
            Assert.That(input.TryAction(), Is.True, "F places the stool on the aisle floor.");
            Assert.That(stool.PickedUpBy, Is.Null);
            for (int i = 0; i < 5; i++) player.Move(Vector2.zero, .02f);
            Assert.That(player.Jump(), Is.True);
            for (int i = 0; i < 13; i++) player.Move(Vector2.up, .02f);
            for (int i = 0; i < 28; i++) player.Move(Vector2.zero, .02f);
            Assert.That(StepStool.FindSupport(player, out _), Is.True, $"Player must land on the stool at {stool.transform.position} (was {player.transform.position}).");
            TestAim.AimAt(player, paper);
            Assert.That(input.TryInteract(), Is.True);
            Assert.That(paper.PickedUpBy, Is.SameAs(player));
        }

        private static void Place(Movement player, Vector3 point, Vector3 facing)
        {
            var collider = player.GetComponent<CharacterController>();
            collider.enabled = false;
            player.transform.SetPositionAndRotation(point, Quaternion.LookRotation(facing));
            collider.enabled = true;
            Physics.SyncTransforms();
        }

        private static void Capture(UnityEngine.Camera camera, string path)
        {
            var target = RenderTexture.GetTemporary(960, 540, 24);
            var previous = RenderTexture.active;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(image);
            }
        }
    }
}
#endif
