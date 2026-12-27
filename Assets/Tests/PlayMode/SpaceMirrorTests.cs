#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NatureCalls.Camera;
using NatureCalls.Facility;
using NatureCalls.Map;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NatureCalls.Tests
{
    public sealed class SpaceMirrorTests : SpaceSceneTests
    {
        [UnityTest]
        public IEnumerator SixMirrorsFaceTheirCabinsAndRender()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var world = Object.FindFirstObjectByType<Playground>();
            var mirrors = Object.FindObjectsByType<PlanarMirror>(FindObjectsSortMode.None);
            Assert.That(mirrors, Has.Length.EqualTo(6));
            var original = mirrors.Single(item => item.name == "C mirror reflection prototype");
            var rounded = original.Surface.GetComponent<MeshFilter>().sharedMesh;
            foreach (var mirror in mirrors)
            {
                Assert.That(mirror.Surface.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(rounded), mirror.name);
                var panel = mirror.Surface.transform;
                var normal = -panel.forward;
                var expected = mirror.name.StartsWith("C ") ? Vector3.right : Vector3.forward;
                Assert.That(Vector3.Dot(normal, expected), Is.GreaterThan(.99f), mirror.name + " faces away from cabin");
                world.Camera.Output.transform.SetPositionAndRotation(panel.position + normal * 1.5f, Quaternion.LookRotation(-normal, Vector3.up));
                Assert.That(mirror.UpdateView(), Is.True, mirror.name);
                Assert.That(mirror.RenderReflection(), Is.True, mirror.name);
            }
            Match.End();
        }
        [UnityTest]
        public IEnumerator CMirrorReflectsFromCabinSide()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var world = Object.FindFirstObjectByType<Playground>();
            var player = world.OfflinePlayer;
            var mirror = GameObject.Find("C mirror reflection prototype").GetComponent<PlanarMirror>();
            Assert.That(mirror.ViewerCamera, Is.SameAs(world.Camera.Output));
            var panel = mirror.Surface.transform;
            var normal = -panel.forward;
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = panel.position + normal * 1.6f - Vector3.up * 1.2f;
            controller.enabled = true;
            player.LookAt(panel.position);
            yield return null;
            yield return null;
            Assert.That(mirror.UpdateView(), Is.True, "mirror should face the player on the cabin side");
            Assert.That(mirror.ReflectionCamera.targetTexture, Is.Not.Null);
            Assert.That(mirror.ReflectionCamera.cullingMask & (1 << CameraController.LocalBodyLayer), Is.Not.Zero);
            Assert.That(mirror.RenderReflection(), Is.True, "reflection render request should succeed");
            Match.End();
        }
    }
}
#endif
