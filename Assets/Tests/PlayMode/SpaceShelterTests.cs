#if UNITY_EDITOR
using System.Collections;
using NatureCalls.Facility;
using NatureCalls.Map;
using Hazard = NatureCalls.Network.Facilities.Hazard;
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
        public void SpaceSettlementRequiresAirAndOneActivePlayerAtTimeout()
        {
            Assert.AreEqual(SpaceOutcome.Survived, SpaceResult.Evaluate(1, 1, 4, 0));
            Assert.AreEqual(SpaceOutcome.CrewDown, SpaceResult.Evaluate(1, 0, 4, 0));
            Assert.AreEqual(SpaceOutcome.Playing, SpaceResult.Evaluate(1, 1, 4, .1));
            Assert.AreEqual(SpaceOutcome.CrewDown, SpaceResult.Evaluate(30, 0, 4, 120));
            Assert.AreEqual(SpaceOutcome.OutOfAir, SpaceResult.Evaluate(0, 4, 4, 120));
            Assert.AreEqual(SpaceOutcome.OutOfAir, SpaceResult.Evaluate(0, 4, 4, 0));
            Assert.AreEqual(SpaceOutcome.Survived, SpaceResult.Evaluate(1, 3, 4, 0));
            Assert.AreEqual(SpaceOutcome.Survived, SpaceResult.Evaluate(.1f, 4, 4, 0));
        }

        [UnityTest]
        public IEnumerator EachCabinPlaysTransitInBothDirections()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var sound = Object.FindFirstObjectByType<SpaceAudio>();
            var player = sound.GetComponent<Playground>().OfflinePlayer;
            var context = new InteractionContext(player, 0, false, null);
            foreach (var clip in new[] { "AirlockOpen", "AirlockClose", "LockerOpen", "LockerClose", "Transit" })
                Assert.IsNotNull(Resources.Load<AudioClip>("Audio/Space/Generated/" + clip), clip);
            int count = 0;
            foreach (var door in Object.FindObjectsByType<CabinDoorTransit>(FindObjectsSortMode.None))
            {
                var body = player.GetComponent<CharacterController>();
                body.enabled = false;
                player.transform.position = door.Outside.position;
                body.enabled = true;
                Physics.SyncTransforms();
                foreach (var destination in new[] { door.Inside, door.Outside })
                {
                    Assert.IsTrue(door.Perform(context), door.name);
                    Assert.Less(Vector3.Distance(player.transform.position, destination.position), .01f);
                    yield return null;
                    Assert.AreEqual(++count, sound.TransitCount);
                }
            }
            Assert.AreEqual(6, count);
            Assert.Zero(sound.DoorCount);
        }

        [UnityTest]
        public IEnumerator SpaceAudioFollowsWarningsStormImpactAndBreach()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var round = Object.FindFirstObjectByType<SpacePracticeRound>();
            round.enabled = false;
            var sound = round.GetComponent<SpaceAudio>();
            Assert.IsNull(sound.transform.Find("Space audio ambient"));
            var loop = sound.transform.Find("Space audio event").GetComponent<AudioSource>();
            var leak = sound.transform.Find("Space audio leak").GetComponent<AudioSource>();
            foreach (var path in new[] { "Ambient/StationHum",
                "Generated/WarningAlarm", "Generated/RadiationStorm", "Generated/AirLeak", "Generated/HullBreach",
                "Generated/MetalRumble", "Generated/MeteorImpact", "Generated/AllClear" })
            {
                var clip = Resources.Load<AudioClip>("Audio/Space/" + path);
                Assert.IsNotNull(clip, path);
                Assert.Greater(clip.length, 1, path);
            }
            Assert.IsTrue(round.StartRadiation());
            yield return null;
            Assert.AreEqual(SpaceAudio.Phase.Warning, sound.Current);
            var fx = round.GetComponent<SpaceEventEffects>();
            foreach (var cabin in "ABCD")
            {
                var lamp = round.transform.Find(cabin + " warning beacon");
                Debug.Log($"SPACE_BEACON {cabin} {lamp.position}");
                Assert.That(lamp.position.y, Is.InRange(4f, 7f));
                Assert.IsTrue(lamp.GetComponentInChildren<Light>().enabled);
            }
            Assert.AreSame(Resources.Load<AudioClip>("Audio/Space/Generated/WarningAlarm"), loop.clip);
            round.Advance(15);
            yield return null;
            Assert.AreEqual(SpaceAudio.Phase.Radiation, sound.Current);
            Assert.AreEqual(1f, fx.Interference);
            var player = round.GetComponent<Playground>().OfflinePlayer;
            var shelter = GameObject.Find("Emergency shelter");
            var door = shelter.GetComponent<Door>();
            var body = player.GetComponent<CharacterController>();
            body.enabled = false;
            player.transform.position += shelter.transform.TransformPoint(new Vector3(0, 1.35f, 0)) - player.ViewOrigin;
            body.enabled = true;
            door.SetOpen(false);
            yield return null;
            Assert.IsTrue(fx.Protected);
            Assert.Less(fx.Interference, .2f);
            int before = sound.DoorCount;
            door.SetOpen(true);
            yield return null;
            Assert.AreEqual(before + 1, sound.DoorCount);
            door.SetOpen(true);
            yield return null;
            Assert.AreEqual(before + 1, sound.DoorCount);
            Assert.IsFalse(fx.Protected);
            Assert.AreSame(Resources.Load<AudioClip>("Audio/Space/Generated/RadiationStorm"), loop.clip);
            round.Advance(10);
            yield return null;
            Assert.AreEqual(SpaceAudio.Phase.Quiet, sound.Current);
            Assert.IsTrue(round.StartMeteor());
            round.Advance(15);
            yield return null;
            Assert.AreEqual(SpaceAudio.Phase.Impact, sound.Current);
            Assert.Greater(fx.Shake, .5f);
            Assert.IsTrue(round.transform.Find("Impact sparks").GetComponent<MeshRenderer>().enabled);
            Assert.IsFalse(fx.Leaking);
            round.Advance(5);
            yield return null;
            Assert.AreEqual(SpaceAudio.Phase.Quiet, sound.Current);
            Assert.AreEqual(1f, leak.spatialBlend);
            var wall = System.Array.Find(Object.FindObjectsByType<SpaceWallRepair>(FindObjectsSortMode.None), w => w.Leaking);
            Assert.That(Vector3.Distance(wall.AimPoint, leak.transform.position), Is.LessThan(.01f));
            Assert.IsTrue(fx.Leaking);
            Assert.Zero(fx.Shake);
            Assert.Zero(fx.Interference);
            Assert.IsFalse(round.transform.Find("A warning beacon").GetComponentInChildren<Light>().enabled);
            wall.Preview.SetBroken(false);
            yield return null;
            Assert.IsFalse(fx.Leaking);
            Match.End();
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

        [Test]
        public void WarningSlotsStartExactlyOnceAtTheirScheduledSecond()
        {
            var schedule = new SpaceHazardSchedule();
            foreach (int second in new[] { 90, 240, 390, 510 })
            {
                double left = SpacePracticeRound.Duration - second;
                Assert.AreEqual(Hazard.None, schedule.TakeDue(second - .001, left + .001));
                Assert.AreEqual(second == 240 ? Hazard.Meteor : Hazard.Radiation, schedule.TakeDue(second, left));
                Assert.AreEqual(Hazard.None, schedule.TakeDue(second, left));
            }
        }

        [UnityTest]
        public IEnumerator StationMapReadsFourCabinFloors()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var hud = Object.FindFirstObjectByType<NatureCalls.UI.ObjectiveHud>();
            Assert.That(hud, Is.Not.Null);
            Assert.That(hud.ReadDecks(), Is.True);
            CollectionAssert.AreEqual(new float[]{45,105,185,255,325,405,525}, NatureCalls.UI.ObjectiveHud.Events(true));
            CollectionAssert.AreEqual(new float[]{105,255,405,525}, NatureCalls.UI.ObjectiveHud.Events(false));
            yield return null;
            Assert.IsNotNull(hud.transform.Find("Station clock/Clock/Timer"));
            Assert.That(Object.FindObjectsByType<CabinDoorTransit>(FindObjectsSortMode.None), Has.Length.EqualTo(3));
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
            void At(float elapsed) => round.AdvanceTo(elapsed);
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
