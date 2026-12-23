#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NatureCalls.Facility;
using NatureCalls.Map;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NatureCalls.Tests
{
    public sealed class MapCatalogRulesTests
    {
        [Test]
        public void TimedMapsPublishTheirLengthAndSupportZoomAndClothing()
        {
            var catalog = Resources.Load<MapCatalog>("MapCatalog");
            foreach (var mode in new[] { RoundMode.Palace, RoundMode.Prison, RoundMode.Space })
            {
                var entry = Enumerable.Range(0, catalog.Count).Select(i => catalog[i])
                    .Single(map => map.Rules && map.Rules.Round == mode);
                Assert.AreEqual(mode == RoundMode.Prison ? 490 : 600, entry.RoundSeconds, entry.ScenePath);
                Assert.IsTrue(entry.Rules.OverviewCamera, entry.ScenePath);
                if (mode == RoundMode.Prison) Assert.AreEqual(490, entry.Rules.PrisonSettings.Duration);
            }
            Assert.AreEqual(600, PalaceRound.Duration);
            Assert.AreEqual(600, SpacePracticeRound.Duration);
        }

    }

    public sealed class OverviewCollisionTests
    {
        [UnityTest] public IEnumerator PalaceOverviewStopsAtWalls() => Check("Palace");
        [UnityTest] public IEnumerator PrisonOverviewStopsAtWalls() => Check("Prison");

        private static IEnumerator Check(string scene)
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode($"Assets/Scenes/{scene}.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var world = Object.FindFirstObjectByType<Playground>();
            var rig = world.Camera;
            var player = world.OfflinePlayer;
            player.GetComponent<NatureCalls.Input.PlayerInput>().enabled = false;
            player.SetControl(false);
            var origin = new Vector3(0, 40, 0);
            player.transform.SetPositionAndRotation(origin, Quaternion.identity);
            var back = new GameObject("Back wall").AddComponent<BoxCollider>();
            back.transform.position = origin + new Vector3(0, 2, -.65f);
            back.size = new Vector3(8, 4, .1f);
            var side = new GameObject("Side wall").AddComponent<BoxCollider>();
            side.transform.position = origin + new Vector3(-.65f, 2, 0);
            side.size = new Vector3(.1f, 4, 8);
            Physics.SyncTransforms();
            player.SetPitch(78);
            player.GetComponent<NatureCalls.Input.PlayerInput>().AdjustCameraZoom(-8);
            float elapsed = 0;
            while (elapsed < 1.2f)
            {
                player.transform.rotation = Quaternion.Euler(0, Mathf.Min(90, elapsed * 90), 0);
                yield return null;
                elapsed += Mathf.Min(Time.unscaledDeltaTime, .05f);
                var delta = rig.Eye.position - origin;
                Assert.That(Mathf.Min(delta.x, delta.z), Is.GreaterThanOrEqualTo(-.6f + rig.CameraRadius - .005f));
                Assert.That(Physics.Linecast(player.ViewOrigin, rig.Eye.position, out _, 1, QueryTriggerInteraction.Ignore), Is.False);
            }
            Assert.That(rig.Output.cullingMask & (1 << NatureCalls.Camera.CameraController.LocalBodyLayer), Is.Not.Zero);
            var focus = rig.Output.WorldToViewportPoint(origin + Vector3.up * .8f);
            Assert.That(focus.z, Is.Positive);
            Assert.That(focus.y, Is.InRange(.1f, .9f));
            side.transform.position = origin + new Vector3(-.13f, 2, 0);
            Physics.SyncTransforms();
            yield return null;
            Assert.That(rig.Eye.position.x, Is.GreaterThan(-.08f));
            side.enabled = back.enabled = false;
            yield return new WaitForSecondsRealtime(.65f);
            Assert.That(rig.Eye.position.x, Is.LessThan(-1f));
        }

        [UnityTest] public IEnumerator PrisonPaperSupports() => CheckSupports("Prison", 2);
        [UnityTest] public IEnumerator PalacePaperSupports() => CheckSupports("Palace", 1);

        private static IEnumerator CheckSupports(string scene, int expected)
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode($"Assets/Scenes/{scene}.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var rolls = Object.FindObjectsByType<PaperRoll>(FindObjectsSortMode.None);
            Assert.That(rolls.Length, Is.EqualTo(expected));
            foreach (var roll in rolls)
            {
                var tray = roll.transform.parent.Find("Paper stand/Tray").GetComponent<MeshRenderer>();
                var bottom = roll.GetComponentsInChildren<MeshRenderer>().Min(r => r.bounds.min.y);
                Assert.That(bottom, Is.EqualTo(tray.bounds.max.y).Within(.002f));
                var position = roll.transform.position;
                var rotation = roll.transform.rotation;
                roll.ApplySharedPickup(player);
                Assert.That(tray && tray.enabled && !tray.transform.IsChildOf(roll.transform), Is.True);
                roll.ApplySharedRest(position, rotation);
            }
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Match.End();
            var scene = SceneManager.GetActiveScene();
            SceneManager.CreateScene("Overview cleanup");
            yield return SceneManager.UnloadSceneAsync(scene);
        }
    }
}
#endif
