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
    public sealed class SpaceEngineeringTests : SpaceSceneTests
    {
        [UnityTest]
        public IEnumerator SteelPlateCollidesWithActualHandrail()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var container = Object.FindFirstObjectByType<HingedContainer>();
            var plate = Object.FindObjectsByType<SpaceRepairItem>(FindObjectsSortMode.None).Single(item => item.name == "Steel plate");
            var rail = Object.FindObjectsByType<SpaceHandrail>(FindObjectsSortMode.None).First(item => item.Panel.bounds.center.z > 3f);
            Assert.That(rail.GetComponentsInChildren<BoxCollider>().Any(item => !item.isTrigger), Is.True);
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = container.Shape.bounds.center + Vector3.back * .7f + Vector3.down * 1.2f;
            controller.enabled = true;
            Assert.That(container.Perform(new InteractionContext(player, 0, false, null)), Is.True);
            controller.enabled = false;
            player.transform.position = plate.AimPoint + Vector3.down;
            controller.enabled = true;
            Assert.That(plate.Pickup(player), Is.True);
            var start = rail.Panel.bounds.center + Vector3.back * 1.5f;
            Assert.That(plate.LaunchInZeroGravity(player, start, Vector3.forward, .5f), Is.True);
            yield return new WaitForSeconds(1f);
            Assert.That(plate.GetComponent<Rigidbody>().isKinematic, Is.True, "plate should stop after colliding with the rail");
            Assert.That(plate.transform.position.z, Is.LessThan(rail.Panel.bounds.center.z + .1f));
            Match.End();
        }
        [UnityTest]
        public IEnumerator ChargedToolFliesWithoutGravityAndStopsAtWall()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var container = Object.FindFirstObjectByType<HingedContainer>();
            var item = Object.FindObjectsByType<SpaceRepairItem>(FindObjectsSortMode.None).Single(value => value.name == "Hammer");
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = container.Shape.bounds.center + Vector3.back * .7f + Vector3.down * 1.2f;
            controller.enabled = true;
            Assert.That(container.Perform(new InteractionContext(player, 0, false, null)), Is.True);
            controller.enabled = false;
            player.transform.position = item.AimPoint + Vector3.down * 1f;
            controller.enabled = true;
            Assert.That(item.Pickup(player), Is.True);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Throw test wall";
            wall.transform.position = new Vector3(8f, 2f, -1.5f);
            wall.transform.localScale = new Vector3(.2f, 3f, 3f);
            var start = new Vector3(5f, 2f, -1.5f);
            Assert.That(item.LaunchInZeroGravity(player, start, Vector3.right, 1f), Is.True);
            Assert.That(item.GetComponent<Rigidbody>().useGravity, Is.False);
            yield return new WaitForSeconds(1f);
            Assert.That(item.transform.position.x, Is.GreaterThan(start.x + .5f));
            Assert.That(item.transform.position.x, Is.LessThan(8f));
            Assert.That(item.GetComponent<Rigidbody>().isKinematic, Is.True);
            Object.Destroy(wall);
            Match.End();
        }
        [UnityTest]
        public IEnumerator SteelPlateCanBeSelectedByCrosshairAndReleasedWithoutImpulse()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var container = Object.FindFirstObjectByType<HingedContainer>();
            var plate = Object.FindObjectsByType<SpaceRepairItem>(FindObjectsSortMode.None).Single(item => item.name == "Steel plate");
            var controller = player.GetComponent<CharacterController>();
            var input = player.GetComponent<NatureCalls.Input.PlayerInput>();
            controller.enabled = false;
            player.transform.position = container.Shape.bounds.center + Vector3.back * .7f + Vector3.down * 1.2f;
            controller.enabled = true;
            Assert.That(container.Perform(new InteractionContext(player, 0, false, null)), Is.True);
            yield return new WaitForSeconds(.5f);
            controller.enabled = false;
            player.transform.position = plate.AimPoint + Vector3.forward * .9f + Vector3.down * 1.4f;
            controller.enabled = true;
            Physics.SyncTransforms();
            TestAim.AimAt(player, plate);
            input.RefreshFocus();
            Assert.That(input.Focus, Is.SameAs(plate), "crosshair should select the visible steel plate");
            Assert.That(input.TryInteract(), Is.True);
            var method = typeof(NatureCalls.Input.PlayerInput).GetMethod("TryThrowCarriedItem", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.That((bool)method.Invoke(input, null), Is.True);
            Assert.That(plate.GetComponent<Rigidbody>().isKinematic, Is.True);
            var start = plate.transform.position;
            yield return new WaitForSeconds(.5f);
            Assert.That(Vector3.Distance(start, plate.transform.position), Is.LessThan(.01f));
            Match.End();
        }
        [UnityTest]
        public IEnumerator CabinetAndSingleItemCarry()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var container = Object.FindFirstObjectByType<HingedContainer>();
            var items = Object.FindObjectsByType<SpaceRepairItem>(FindObjectsSortMode.None);
            Assert.That(items, Has.Length.EqualTo(2));
            Assert.That(container.OpenAngle, Is.EqualTo(90f));
            Assert.That(container.Hinges.All(hinge => Quaternion.Angle(hinge.localRotation, Quaternion.identity) < .1f), Is.True, "doors start closed");
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = container.Shape.bounds.center + Vector3.back * .7f + Vector3.down * 1.2f;
            controller.enabled = true;
            Physics.SyncTransforms();
            var ctx = new InteractionContext(player, 0, false, null);
            Assert.That(items.All(item => !item.CanPickup(player)), Is.True, "closed cabinet must block pickup");
            Assert.That(container.Perform(ctx), Is.True);
            Assert.That(container.IsOpen, Is.True);
            controller.enabled = false;
            player.transform.position = items[0].transform.position + Vector3.back * .5f;
            controller.enabled = true;
            Assert.That(items[0].Pickup(player), Is.True);
            Assert.That(items[1].Pickup(player), Is.False, "one item at a time");
            var input = player.GetComponent<NatureCalls.Input.PlayerInput>();
            var method = typeof(NatureCalls.Input.PlayerInput).GetMethod("TryThrowCarriedItem", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.That((bool)method.Invoke(input, null), Is.True);
            var rigidbody = items[0].GetComponent<Rigidbody>();
            Assert.That(rigidbody.useGravity, Is.False);
            var releasedPosition = items[0].transform.position;
            yield return new WaitForSeconds(.2f);
            Assert.That(Vector3.Distance(items[0].transform.position, releasedPosition), Is.LessThan(.05f));
            Match.End();
        }
    }
}
#endif
