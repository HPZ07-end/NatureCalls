#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NatureCalls.Map;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NatureCalls.Tests
{
    public sealed class SpaceFurnitureLayoutTests : SpaceSceneTests
    {
        [UnityTest]
        public IEnumerator FurnitureCountsAndMirrorsStayAwayFromDamagePoints()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var holder = GameObject.Find("Cabin furniture preview").transform;
            Assert.That(holder.Find("D bed"), Is.Not.Null);
            Assert.That(holder.Cast<Transform>().Count(item => item.name.Contains("mirror")), Is.EqualTo(6));
            Assert.That(holder.Cast<Transform>().Count(item => item.name.Contains("desk")), Is.EqualTo(2));
            Assert.That(holder.Cast<Transform>().Count(item => item.name.Contains("chair")), Is.EqualTo(2));
            var capsules = GameObject.Find("Toilet capsules").transform;
            Assert.That(capsules.Find("Toilet capsule D1").gameObject.activeSelf, Is.True);
            Assert.That(capsules.Find("Toilet capsule D2").gameObject.activeSelf, Is.False);
            foreach (var name in new[] { "A", "C", "D" })
            {
                var damage = GameObject.Find(name + " high wall preview").GetComponent<SpaceWallDamagePreview>();
                var patch = damage.Intact.GetComponentInChildren<Renderer>();
                foreach (var mirror in new[] { holder.Find(name + " mirror"), holder.Find(name + " mirror 2") })
                {
                    Assert.That(mirror, Is.Not.Null);
                    var renderers = mirror.GetComponentsInChildren<Renderer>();
                    Assert.That(renderers.Any(item => item.bounds.Intersects(patch.bounds)), Is.False, mirror.name + " overlaps damage patch");
                }
            }
            Match.End();
        }
    }
}
#endif
