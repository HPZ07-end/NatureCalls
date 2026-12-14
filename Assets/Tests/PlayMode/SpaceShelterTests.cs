#if UNITY_EDITOR
using System.Collections;
using NatureCalls.Facility;
using NatureCalls.Map;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.Tests
{
    public sealed class SpaceShelterTests : SpaceSceneTests
    {
        [UnityTest]
        public IEnumerator DoorCanOpenAndPlayerCanEnterAndLeave()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var shelter = GameObject.Find("Emergency shelter");
            Assert.That(shelter, Is.Not.Null);
            var door = shelter.GetComponent<Door>();
            var controller = player.GetComponent<CharacterController>();
            var trace = player.gameObject.AddComponent<SpaceCollisionTrace>();
            controller.enabled = false;
            player.transform.SetPositionAndRotation(shelter.transform.position + new Vector3(0f, .12f, -2.1f), Quaternion.identity);
            controller.enabled = true;
            Physics.SyncTransforms();
            TestAim.AimAt(player, door);
            Assert.That(player.GetComponent<PlayerInput>().TryInteract(), Is.True, "open shelter door");
            Assert.That(door.IsOpen, Is.True);
            var start = player.transform.position;
            for (int i = 0; i < 14; i++) player.MoveZeroGravity(Vector2.up, 0, .05f);
            Debug.Log("SHELTER_TEST_HITS|" + string.Join(",", trace.Hits));
            Assert.That(player.transform.position.z, Is.GreaterThan(start.z + 1.2f), "enter shelter");
            for (int i = 0; i < 14; i++) player.MoveZeroGravity(Vector2.down, 0, .05f);
            Assert.That(player.transform.position.z, Is.LessThan(start.z + .35f), "leave shelter");
            Match.End();
        }
    }
}
#endif
