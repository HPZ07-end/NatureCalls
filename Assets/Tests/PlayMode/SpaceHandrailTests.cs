#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NatureCalls.Map;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.Tests
{
    public sealed class SpaceHandrailTests : SpaceSceneTests
    {
        [UnityTest]
        public IEnumerator EveryHandrailHasAReachableInteraction()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var rails = Object.FindObjectsByType<SpaceHandrail>(FindObjectsSortMode.None);
            Assert.That(rails, Has.Length.EqualTo(14));
            var models = new System.Collections.Generic.HashSet<Renderer>();
            var parts = new System.Collections.Generic.List<Renderer>();
            foreach (var target in rails.Cast<NatureCalls.Facility.IInteractable>()
                .Concat(Object.FindObjectsByType<CabinDoorTransit>(FindObjectsSortMode.None)))
            {
                parts.Clear();
                NatureCalls.UI.TargetOutline.Collect(target, parts);
                Assert.IsNotEmpty(parts, target.Target.name);
                foreach (var part in parts) Assert.IsTrue(models.Add(part), target.Target.name);
            }
            Assert.That(rails.All(item => item.Panel != null && item.Panel.enabled && item.Panel.isTrigger), Is.True);
            var controller = player.GetComponent<CharacterController>();
            foreach (var rail in rails)
            {
                controller.enabled = false;
                player.transform.position = rail.Panel.bounds.center + Vector3.down * 1.4f;
                controller.enabled = true;
                Physics.SyncTransforms();
                var context = new NatureCalls.Facility.InteractionContext(player, 0, false, null);
                Assert.That(rail.Perform(context), Is.True, rail.name);
                player.GetComponent<SpaceHandrailFlight>().Cancel();
            }
            Match.End();
        }
        [UnityTest]
        public IEnumerator ShortAndFullChargeTravelDifferentDistancesInOpenSpace()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var rail = Object.FindFirstObjectByType<SpaceHandrail>();
            var flight = player.gameObject.AddComponent<SpaceHandrailFlight>();
            var controller = player.GetComponent<CharacterController>();
            float Run(float charge)
            {
                controller.enabled = false;
                player.transform.SetPositionAndRotation(new Vector3(5f, 1f, -1.6f), Quaternion.identity);
                controller.enabled = true;
                player.LookAt(player.ViewOrigin + Vector3.right * 10f);
                Physics.SyncTransforms();
                Assert.That(flight.Grab(rail), Is.True);
                player.LookAt(player.ViewOrigin + Vector3.right * 10f);
                flight.ChargeFor(charge);
                var start = player.transform.position;
                flight.Launch();
                for (int i = 0; i < 150 && flight.Flying; i++) flight.Advance(.02f);
                return player.transform.position.x - start.x;
            }
            Assert.That(Run(0f), Is.EqualTo(1f).Within(.15f));
            Assert.That(Run(1.5f), Is.EqualTo(5f).Within(.15f));
            Match.End();
        }

        [UnityTest]
        public IEnumerator GrabChargeLaunchAndStopAtWall()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var handrail = Object.FindFirstObjectByType<SpaceHandrail>();
            Assert.That(handrail, Is.Not.Null);
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = handrail.Panel.bounds.center + Vector3.back * .8f + Vector3.down * 1.4f;
            controller.enabled = true;
            Physics.SyncTransforms();
            TestAim.AimAt(player, handrail);
            Assert.That(player.GetComponent<PlayerInput>().TryInteract(), Is.True);
            var flight = player.GetComponent<SpaceHandrailFlight>();
            Assert.That(flight.Holding, Is.True);
            flight.ChargeFor(1.5f);
            Assert.That(flight.Charge, Is.EqualTo(1).Within(.001f));
            yield return null;
            var sound = Object.FindFirstObjectByType<SpaceAudio>();
            var charge = sound.transform.Find("Space audio charge").GetComponent<AudioSource>();
            Assert.AreEqual(1, sound.GripCount);
            Assert.Greater(charge.volume, 0);
            Assert.Greater(charge.pitch, 2);
            player.LookAt(player.ViewOrigin + Vector3.forward * 5f);
            var start = player.transform.position;
            flight.Launch();
            for (int i = 0; i < 100 && flight.Flying; i++) flight.Advance(.02f);
            Assert.That(flight.Flying, Is.False);
            Assert.That(player.transform.position.z, Is.GreaterThan(start.z));
            Assert.That(player.transform.position.z, Is.LessThan(3.3f));
            yield return new WaitForSeconds(.2f);
            Assert.AreEqual(0, charge.volume);
            Match.End();
        }
    }
}
#endif
