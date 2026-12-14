#if UNITY_EDITOR
using System.Collections;
using NatureCalls.Map;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NatureCalls.Tests
{
    public sealed class SpaceWallDamagePreviewTests : SpaceSceneTests
    {
        [UnityTest]
        public IEnumerator OnlyTheLocalWallSectionChangesState()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var preview = GameObject.Find("C high wall preview").GetComponent<SpaceWallDamagePreview>();
            Assert.That(preview, Is.Not.Null);
            Assert.That(preview.Intact.activeInHierarchy, Is.True);
            Assert.That(preview.Broken.activeInHierarchy, Is.False);
            Assert.That(preview.Intact.GetComponentInChildren<Collider>(), Is.Not.Null);
            Assert.That(preview.Broken.GetComponentInChildren<Collider>(true), Is.Not.Null);
            var ray = new Ray(new Vector3(-2f, 3.55f, -6.8f), Vector3.left);
            Assert.That(Physics.Raycast(ray, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), Is.True, "intact wall should cover the opening");
            var unrelated = GameObject.Find("Toilet capsules");
            Assert.That(unrelated, Is.Not.Null);
            preview.SetBroken(true);
            Assert.That(preview.Intact.activeInHierarchy, Is.False);
            Assert.That(preview.Broken.activeInHierarchy, Is.True);
            Assert.That(Physics.Raycast(ray, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), Is.False, "broken wall should have an actual through opening");
            Assert.That(unrelated.activeInHierarchy, Is.True);
            preview.SetBroken(false);
            Assert.That(preview.Intact.activeInHierarchy, Is.True);
            Assert.That(preview.Broken.activeInHierarchy, Is.False);
            Match.End();
        }

        [UnityTest]
        public IEnumerator AdditionalCabinsHaveIndependentRealOpenings()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            foreach (var spec in new[] { ("A", -7.4f), ("D", 5.4f) })
            {
                var preview = GameObject.Find(spec.Item1 + " high wall preview").GetComponent<SpaceWallDamagePreview>();
                var ray = new Ray(new Vector3(spec.Item2, 3.55f, -2f), Vector3.back);
                Assert.That(Physics.Raycast(ray, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), Is.True, spec.Item1 + " intact wall");
                preview.SetBroken(true);
                Assert.That(Physics.Raycast(ray, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), Is.False, spec.Item1 + " through opening");
                preview.SetBroken(false);
                Assert.That(Physics.Raycast(ray, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), Is.True, spec.Item1 + " restored wall");
            }
            Match.End();
        }
    }
}
#endif
