#if UNITY_EDITOR
using System.Collections;
using System.Linq;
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
    public sealed class SpaceMapV2CapsuleTests : SpaceSceneTests
    {
        [UnityTest]
        public IEnumerator NeedsAndSafeReliefAreLocalToCapsule()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var needs = player.GetComponent<PlayerNeeds>();
            var space = player.GetComponent<SpacePracticeNeeds>();
            space.enabled = false;
            needs.SetVersusState(50, 60);
            Assert.That(space.Relieve(true), Is.False, "Outside a capsule must not count as safe relief.");
            Assert.That(needs.Bladder, Is.EqualTo(50));
            var shell = GameObject.Find("Toilet capsules").GetComponentsInChildren<MeshCollider>().First(item => item.name.StartsWith("Capsule_HollowShell"));
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position += shell.bounds.center - player.ViewOrigin;
            controller.enabled = true;
            Physics.SyncTransforms();
            Assert.That(space.InsideCapsule(), Is.True);
            Assert.That(space.Relieve(true), Is.True);
            Assert.That(needs.Bladder, Is.Zero);
            Assert.That(needs.Bowel, Is.EqualTo(60));
            Assert.That(space.Relieve(false), Is.True);
            Assert.That(needs.Bowel, Is.Zero);
            needs.SetVersusState(100, 0);
            space.Advance(9.9f);
            Assert.That(space.Accidents, Is.Zero);
            space.Advance(.2f);
            Assert.That(space.Accidents, Is.EqualTo(1));
            Assert.That(needs.Bladder, Is.Zero);
            Match.End();
        }

        [UnityTest]
        public IEnumerator DoorsRespondToAimAndDoNotOverlapCabinWalls()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var input = player.GetComponent<PlayerInput>();
            var doors = GameObject.Find("Toilet capsules").GetComponentsInChildren<Door>();
            Assert.That(doors, Has.Length.EqualTo(3));
            var walls = GameObject.Find("Cabin collisions").GetComponentsInChildren<Collider>()
                .Where(item => item.enabled && (item.name.Contains("Rectangular_Side") || item.name.Contains("Rectangular_End"))).ToArray();
            foreach (var door in doors)
            {
                Assert.That(door.IsOpen, Is.False, door.name);
                Assert.That(door.Panel.isTrigger, Is.False, door.name + " closed door must be solid");
                var shell = door.GetComponentsInChildren<MeshCollider>().First(item => item.name.StartsWith("Capsule_HollowShell"));
                var direction = Vector3.ProjectOnPlane(door.Panel.bounds.center - shell.bounds.center, Vector3.up).normalized;
                var position = door.Panel.bounds.center + direction * .85f;
                position.y = door.transform.position.y + .4f;
                var controller = player.GetComponent<CharacterController>();
                controller.enabled = false;
                player.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-direction));
                controller.enabled = true;
                Physics.SyncTransforms();
                TestAim.AimAt(player, door);
                Assert.That(input.TryInteract(), Is.True, door.name + " opening");
                Assert.That(door.IsOpen, Is.True, door.name);
                Assert.That(door.Panel.isTrigger, Is.False, door.name + " open door must be solid");
                var doorBounds = door.Leaf.GetComponentsInChildren<Renderer>().Select(item => item.bounds).ToArray();
                Assert.That(walls.Any(wall => doorBounds.Any(bounds => bounds.Intersects(wall.bounds))), Is.False, door.name + " overlaps cabin wall");
                var before = player.transform.position;
                for (var step = 0; step < 14; step++) player.MoveZeroGravity(Vector2.up, 0f, .05f);
                var advance = Vector3.Dot(player.transform.position - before, -direction);
                Assert.That(advance, Is.GreaterThan(.6f), door.name + " doorway blocks entry");
                controller.enabled = false;
                player.transform.position = before;
                controller.enabled = true;
                Physics.SyncTransforms();
                TestAim.AimAt(player, door);
                Assert.That(input.TryInteract(), Is.True, door.name + " closing");
                Assert.That(door.IsOpen, Is.False, door.name);
            }
            Match.End();
        }
    }
}
#endif
