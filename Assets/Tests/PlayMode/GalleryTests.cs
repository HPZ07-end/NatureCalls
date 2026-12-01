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
            Assert.That(Object.FindObjectsByType<Toilet>(FindObjectsSortMode.None), Has.Length.EqualTo(5));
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
                    .Concat(gallery.GetComponentsInChildren<Renderer>().Where(renderer => !renderer.transform.IsChildOf(room) && renderer.enabled))
                    .ToArray();
                foreach (var renderer in hidden) renderer.enabled = false;
                try
                {
                    float depth = name == "PopArt" ? 5.75f : 7.7f;
                    camera.transform.position = room.TransformPoint(new Vector3(0, name == "PopArt" ? 8.1f : 10.5f, -1.2f));
                    camera.transform.LookAt(room.TransformPoint(new Vector3(0, .35f, depth * .47f)));
                    Capture(camera, Path.Combine(directory, name + "-layout.png"));
                }
                finally
                {
                    camera.transform.SetPositionAndRotation(oldPosition, oldRotation);
                    foreach (var renderer in hidden) renderer.enabled = true;
                }
            }
        }

        [UnityTest]
        public IEnumerator GalleryClothCanFastenTheCurtainAndTheScreenCanBeMoved()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var input = player.GetComponent<PlayerInput>();
            var park = GameObject.Find("Impressionism").transform;
            var cloth = park.GetComponentInChildren<ClothStrip>();
            Place(player, park.TransformPoint(new Vector3(-3.36f,.045f,2.47f)), -park.right);
            TestAim.AimAt(player, cloth);
            Assert.That(input.TryInteract(), Is.True);
            Assert.That(cloth.PickedUpBy, Is.SameAs(player));

            var palace = GameObject.Find("Rococo").transform;
            var curtain = palace.GetComponentInChildren<Curtain>();
            Place(player, palace.TransformPoint(new Vector3(-1.71f,.045f,3.62f)), palace.forward);
            TestAim.AimAt(player, curtain);
            Assert.That(input.TryInteract(), Is.True);
            Assert.That(cloth.Stored && curtain.TieRibbon.activeSelf, Is.True);
            Assert.That(input.TryInteract(), Is.True);
            Assert.That(cloth.PickedUpBy, Is.SameAs(player));
            Assert.That(curtain.TieRibbon.activeSelf, Is.False);
            Place(player, palace.TransformPoint(new Vector3(0,.045f,1.3f)), palace.forward);
            Assert.That(input.TryAction(), Is.True, "F sets the cloth on a stable surface.");
            Assert.That(cloth.PickedUpBy, Is.Null);

            Place(player, palace.TransformPoint(new Vector3(-1.71f,.045f,3.62f)), palace.forward);
            TestAim.AimAt(player, curtain);
            Assert.That(input.TryInteract(), Is.True);
            Assert.That(curtain.Drawn, Is.True);
            Assert.That(input.TryInteract(), Is.True);
            Assert.That(curtain.Drawn, Is.False);

            var screen = palace.Find("Folding screen").GetComponent<PlaceableItem>();
            Place(player, palace.TransformPoint(new Vector3(3.31f,.045f,3.43f)), palace.right);
            TestAim.AimAt(player, screen);
            Assert.That(input.TryInteract(), Is.True);
            Assert.That(screen.PickedUpBy, Is.SameAs(player));
            Place(player, palace.TransformPoint(new Vector3(2.25f,.045f,1.45f)), palace.forward);
            Assert.That(input.TryAction(), Is.True);
            Assert.That(screen.PickedUpBy, Is.Null);
            Assert.That(palace.InverseTransformPoint(screen.transform.position).z, Is.LessThan(2.5f));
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
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var input = player.GetComponent<PlayerInput>();
            var fixtures = Object.FindObjectsByType<Toilet>(FindObjectsSortMode.None);
            Assert.That(fixtures, Has.Length.EqualTo(5));
            foreach (var fixture in fixtures)
            {
                var stall = fixture.GetComponentInParent<StallDoor>();
                var front = fixture.Anchor.forward;
                var controller = player.GetComponent<CharacterController>();
                if (stall != null)
                {
                    Place(player, stall.transform.TransformPoint(new Vector3(0, .045f, -.55f)), -front);
                    for (int step = 0; step < 13; step++) controller.Move(-front * .11f);
                    Assert.That(StallDoor.Containing(player), Is.SameAs(stall));
                }
                else Place(player, fixture.transform.position + front * .64f + Vector3.up * .045f, -front);

                Assert.That(input.TryToilet(), Is.True);
                Assert.That(fixture.Occupant, Is.SameAs(player), fixture.transform.parent.name);
                Assert.That(input.CancelAim(), Is.True);
                Assert.That(fixture.IsOccupied, Is.False);
                var flush = fixture.GetComponentInChildren<ToiletFlushButton>();
                Assert.That(flush, Is.Not.Null, fixture.transform.parent.name);
                TestAim.AimAt(player, flush);
                Assert.That(input.TryInteract(), Is.True, fixture.transform.parent.name);
                Assert.That(fixture.FlushCount, Is.EqualTo(1));
            }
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
