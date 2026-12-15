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
        [Test]
        public void SpaceSettlementRequiresAirAndEveryPlayerAtTimeout()
        {
            Assert.AreEqual(SpaceOutcome.Playing, SpaceResult.Evaluate(1, 1, 4, .1));
            Assert.AreEqual(SpaceOutcome.CrewDown, SpaceResult.Evaluate(30, 0, 4, 120));
            Assert.AreEqual(SpaceOutcome.OutOfAir, SpaceResult.Evaluate(0, 4, 4, 120));
            Assert.AreEqual(SpaceOutcome.OutOfAir, SpaceResult.Evaluate(0, 4, 4, 0));
            Assert.AreEqual(SpaceOutcome.RescueIncomplete, SpaceResult.Evaluate(1, 3, 4, 0));
            Assert.AreEqual(SpaceOutcome.Survived, SpaceResult.Evaluate(.1f, 4, 4, 0));
        }

        [UnityTest]
        public IEnumerator SoloIncapacitationEndsPracticeAndFreezesClock()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var round = Object.FindFirstObjectByType<SpacePracticeRound>();
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            player.GetComponent<SpacePracticeNeeds>().ApplyDamage(100);
            yield return null;
            Assert.AreEqual(SpaceOutcome.CrewDown, round.Result.Outcome);
            var remaining = round.Remaining;
            yield return null;
            Assert.AreEqual(remaining, round.Remaining);
            Match.End();
        }

        [UnityTest]
        public IEnumerator AutomaticWarningsFollowRoundClockAndImpactPrecedesLeak()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var round = Object.FindFirstObjectByType<SpacePracticeRound>();
            round.enabled = false;
            void At(float elapsed) => round.Advance(round.Remaining - (SpacePracticeRound.Duration - elapsed));
            At(89);
            Assert.That(round.Radiation, Is.EqualTo(SpacePracticeRound.RadiationStage.Idle));
            foreach (float time in new[] { 90f, 390f, 510f })
            {
                At(time);
                Assert.That(round.Radiation, Is.EqualTo(SpacePracticeRound.RadiationStage.Warning));
                At(time + 25);
                Assert.That(round.Radiation, Is.EqualTo(SpacePracticeRound.RadiationStage.Idle));
                if (time != 90) continue;
                At(240);
                Assert.That(round.Meteor, Is.EqualTo(SpacePracticeRound.MeteorStage.Warning));
                At(259);
                Assert.That(round.LeakCount, Is.Zero);
                At(260);
                Assert.That(round.LeakCount, Is.EqualTo(1));
            }
            At(600);
            Assert.That(round.Remaining, Is.Zero);
            Match.End();
        }

        [UnityTest]
        public IEnumerator ManualWarningSkipsNearbySlotAndExistingBreachBlocksImpact()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var round = Object.FindFirstObjectByType<SpacePracticeRound>();
            round.enabled = false;
            round.Advance(50);
            Assert.That(round.StartRadiation(), Is.True);
            round.Advance(41);
            Assert.That(round.Radiation, Is.EqualTo(SpacePracticeRound.RadiationStage.Idle));
            Assert.That(SpaceWallDamagePreview.TryTriggerRandom(out _), Is.True);
            round.Advance(150);
            Assert.That(round.Meteor, Is.EqualTo(SpacePracticeRound.MeteorStage.Idle));
            Assert.That(round.LeakCount, Is.EqualTo(1));
            Match.End();
        }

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
