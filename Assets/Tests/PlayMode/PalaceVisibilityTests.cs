#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Player;
using NatureCalls.Tasks;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NatureCalls.Tests
{
    public sealed class PalaceVisibilityTests
    {
        private PalaceVisibility visibility;
        private UnityEngine.Camera eye;

        [UnitySetUp]
        public IEnumerator Load()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Palace.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
            visibility = Object.FindFirstObjectByType<PalaceVisibility>();
            var world = Object.FindFirstObjectByType<Playground>();
            world.Camera.Brain.enabled = false;
            eye = world.Camera.Output;
            eye.aspect = 1.6f;
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            PalaceVisibility.Suspended = false;
            Match.End();
            var scene = SceneManager.GetSceneByPath("Assets/Scenes/Palace.unity");
            if (!scene.isLoaded) yield break;
            if (SceneManager.sceneCount == 1) SceneManager.CreateScene("Runtime test cleanup");
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        private void Look(Vector3 from, float yaw)
        {
            eye.transform.SetPositionAndRotation(from, Quaternion.Euler(5, yaw, 0));
            visibility.Refresh();
        }

        // Fails when a new aperture is cut in a wall without an entry under "Door apertures".
        [Test]
        public void EverySurfaceInSightLiesInARoomThatIsDrawn()
        {
            Assert.That(visibility && visibility.enabled, Is.True);
            Assert.That(visibility.RoomCount, Is.EqualTo(33));
            Assert.That(visibility.PortalCount, Is.GreaterThanOrEqualTo(51));
            var spots = visibility.transform.Cast<Transform>().Where(room => room.Find("Floor") && room.Find("Ceiling"))
                .Select(room => room.Find("Floor").GetComponent<Renderer>().bounds).Select(floor => new Vector3(floor.center.x, floor.max.y + 1.5f, floor.center.z))
                .Concat(visibility.transform.Find("Door apertures").Cast<Transform>().Select(door => door.position + new Vector3(.15f, 1.5f, .15f)));
            int rays = 0;
            foreach (var spot in spots)
                for (int turn = 0; turn < 8; turn++)
                {
                    Look(spot, turn * 45);
                    for (int x = 1; x < 24; x++)
                        for (int y = 1; y < 12; y += 2)
                        {
                            var ray = eye.ViewportPointToRay(new Vector3(x / 24f, y / 12f, 0));
                            if (!Physics.Raycast(ray, out var hit, 60, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                            int room = visibility.RoomAt(hit.point - ray.direction * .05f);
                            if (room < 0) continue;
                            rays++;
                            Assert.That((visibility.Visible & 1UL << room) != 0, Is.True, $"{visibility.RoomName(room)} is in sight from {spot} at {turn * 45} but not drawn ({hit.collider.name}).");
                        }
                }
            Assert.That(rays, Is.GreaterThan(10000));
        }

        [Test]
        public void HiddenRoomsRestWhileUsableThingsStayAndEverythingReturns()
        {
            Look(new Vector3(-25, 3.35f, 10), 270);
            Assert.That(visibility.HiddenPieces, Is.GreaterThan(1000), "A guest room facing its outer wall hides most of the palace.");
            Assert.That(visibility.LampsOff, Is.Positive);
            foreach (var item in Object.FindObjectsByType<Item>(FindObjectsSortMode.None))
                foreach (var renderer in item.GetComponentsInChildren<Renderer>(true)) Assert.That(visibility.Manages(renderer), Is.False, item.name);
            foreach (var task in Object.FindObjectsByType<PalaceTaskObject>(FindObjectsSortMode.None).Where(task => task.Source))
                foreach (var renderer in task.Source.GetComponentsInChildren<Renderer>(true)) Assert.That(visibility.Manages(renderer), Is.False, task.Source.name);
            Assert.That(Object.FindObjectsByType<PlanarMirror>(FindObjectsSortMode.None).Any(mirror => mirror.Occluded), Is.True);

            PalaceVisibility.Suspended = true;
            visibility.Refresh();
            Assert.That(visibility.HiddenPieces, Is.Zero);
            Assert.That(visibility.GetComponentsInChildren<Renderer>(true).Any(renderer => renderer.forceRenderingOff && visibility.Manages(renderer)), Is.False);
            Assert.That(Object.FindObjectsByType<PlanarMirror>(FindObjectsSortMode.None).Any(mirror => mirror.Occluded), Is.False);
        }

        [UnityTest]
        public IEnumerator SceneryThatIsMovedComesBackIntoView()
        {
            Look(new Vector3(-25, 3.35f, 10), 270);
            var moved = visibility.GetComponentsInChildren<Renderer>().First(renderer => renderer.forceRenderingOff && visibility.Manages(renderer));
            moved.transform.position += Vector3.up * .5f;
            for (int i = 0; i < 35; i++) { visibility.Refresh(); yield return null; }
            Assert.That(moved.forceRenderingOff, Is.False);
        }
    }
}
#endif
