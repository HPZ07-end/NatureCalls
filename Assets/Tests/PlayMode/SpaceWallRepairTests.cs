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
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.Tests
{
    public sealed class SpaceWallRepairTests : SpaceSceneTests
    {
        [UnityTest]
        public IEnumerator PlateNearBreakAndHammerHoldCompletesRepair()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var round = Object.FindFirstObjectByType<SpacePracticeRound>();
            Assert.That(round, Is.Not.Null);
            round.enabled = false;
            var initialAir = round.Air;
            round.Advance(10f);
            Assert.That(round.Air, Is.EqualTo(initialAir - 1f).Within(.01f), "intact cabin uses only the baseline air rate");
            var input = player.GetComponent<PlayerInput>(); input.CaptureMouse = false;
            var repair = GameObject.Find("C high wall preview").GetComponent<SpaceWallRepair>();
            var cabinet = GameObject.Find("Engineering props preview").GetComponentInChildren<HingedContainer>();
            var controller = player.GetComponent<CharacterController>();
            Assert.That(repair, Is.Not.Null);
            controller.enabled = false; player.transform.position = cabinet.Shape.bounds.center + Vector3.back * .7f + Vector3.down * 1.2f; controller.enabled = true;
            Assert.That(cabinet.Perform(new InteractionContext(player, 0, false, null)), Is.True);
            var plate = repair.Plate;
            var target = repair.HitArea.bounds.center;
            repair.Preview.SetBroken(true);
            plate.Take(player);
            controller.enabled = false; player.transform.position = target + Vector3.right * 1.15f - Vector3.up * 1.65f; controller.enabled = true;
            Physics.SyncTransforms();
            Assert.That(repair.AlignPlate(new InteractionContext(player, 0, false, null)), Is.True);
            controller.enabled = false; player.transform.position = repair.Hammer.AimPoint + Vector3.down; controller.enabled = true;
            Assert.That(repair.Hammer.Pickup(player), Is.True);
            var airBeforeLeak = round.Air;
            round.Advance(10f);
            Assert.That(round.LeakCount, Is.EqualTo(1));
            Assert.That(round.Air, Is.EqualTo(airBeforeLeak - 6f).Within(.01f), "a break adds air loss");
            controller.enabled = false; player.transform.position = target + Vector3.right * 1.15f - Vector3.up * 1.65f; controller.enabled = true;
            Physics.SyncTransforms();
            TestAim.AimAt(player, repair);
            input.RefreshFocus();
            Assert.That(input.Focus, Is.SameAs(repair), "aim at damaged wall");
            Assert.That(repair.Prompt(new InteractionContext(player, 0, false, null)), Does.Contain("维修"));
            var tick = typeof(PlayerInput).GetMethod("TickHeldInteraction", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            tick.Invoke(input, new object[] { repair, true, 1f });
            Assert.That(repair.Preview.Broken.activeInHierarchy, Is.True, "partial hold does not complete");
            yield return null;
            Assert.IsTrue(round.GetComponent<SpaceEventEffects>().HammerSparks);
            Assert.AreEqual(1, round.GetComponent<SpaceAudio>().StrikeCount);
            tick.Invoke(input, new object[] { repair, false, 0f });
            tick.Invoke(input, new object[] { repair, true, 2.1f });
            Assert.That(repair.Preview.Broken.activeInHierarchy, Is.True, "releasing resets progress");
            tick.Invoke(input, new object[] { repair, true, 1f });
            Assert.That(repair.Preview.Broken.activeInHierarchy, Is.False, "full hold completes repair");
            Assert.That(repair.InstalledPatch.activeInHierarchy, Is.True);
            Assert.That(plate.Stored, Is.True);
            var airAfterRepair = round.Air;
            round.Advance(10f);
            Assert.That(round.LeakCount, Is.Zero);
            Assert.That(round.Air, Is.EqualTo(airAfterRepair - 1f).Within(.01f), "repair stops the extra leak");
            Assert.That(round.Remaining, Is.EqualTo(SpacePracticeRound.Duration - 30f).Within(.1f));
            Match.End();
        }

        [UnityTest]
        public IEnumerator PrototypeClockStopsAtZeroWithoutApplyingOldMatchOutcome()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var round = Object.FindFirstObjectByType<SpacePracticeRound>();
            round.enabled = false;
            float start = round.Remaining;
            round.Advance(0);
            round.Advance(-1);
            Assert.AreEqual(start, round.Remaining);
            round.Advance(start - .5f);
            Assert.That(round.Remaining, Is.EqualTo(.5f).Within(.001f));
            round.Advance(1000f);
            round.Advance(1f);
            Assert.That(round.Remaining, Is.Zero);
            Assert.That(round.Air, Is.InRange(0f, SpacePracticeRound.MaximumAir));
            Assert.That(Match.Mode, Is.EqualTo(MatchMode.None), "temporary clock does not start or settle the old mode");
            Match.End();
        }

        [UnityTest]
        public IEnumerator RandomTriggerAndEachCabinRepair()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var repairs = Object.FindObjectsByType<SpaceWallRepair>(FindObjectsSortMode.None);
            Assert.That(repairs, Has.Length.EqualTo(3));
            for (int i = 0; i < 30; i++)
            {
                foreach (var item in repairs) item.Preview.SetBroken(false);
                Assert.That(SpaceWallDamagePreview.TryTriggerRandom(out var cabin), Is.True);
                Assert.That(new[] { "A", "C", "D" }, Does.Contain(cabin));
                Assert.That(repairs.Count(item => item.Preview.Broken.activeInHierarchy), Is.EqualTo(1));
                Assert.That(SpaceWallDamagePreview.TryTriggerRandom(out _), Is.False, "cannot create a second simultaneous break");
            }
            foreach (var item in repairs) item.Preview.SetBroken(false);
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var input = player.GetComponent<PlayerInput>(); input.CaptureMouse = false;
            var controller = player.GetComponent<CharacterController>();
            var cabinet = GameObject.Find("Engineering props preview").GetComponentInChildren<HingedContainer>();
            controller.enabled = false; player.transform.position = cabinet.Shape.bounds.center + Vector3.back * .7f + Vector3.down * 1.2f; controller.enabled = true;
            Assert.That(cabinet.Perform(new InteractionContext(player, 0, false, null)), Is.True);
            var hammer = repairs[0].Hammer;
            var plate = repairs[0].Plate;
            var tick = typeof(PlayerInput).GetMethod("TickHeldInteraction", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            foreach (var repair in repairs)
            {
                var target = repair.HitArea.bounds.center;
                var inside = repair.name.StartsWith("C ") ? Vector3.right : Vector3.forward;
                repair.Preview.SetBroken(true);
                hammer.ApplySharedRest(hammer.transform.position, hammer.transform.rotation);
                plate.Take(player);
                controller.enabled = false; player.transform.position = target + inside * 1.15f - Vector3.up * 1.65f; controller.enabled = true;
                Physics.SyncTransforms();
                Assert.That(repair.AlignPlate(new InteractionContext(player, 0, false, null)), Is.True);
                hammer.Take(player);
                TestAim.AimAt(player, repair); input.RefreshFocus();
                Assert.That(input.Focus, Is.SameAs(repair), repair.name + " should be aimable");
                tick.Invoke(input, new object[] { repair, true, 3.1f });
                Assert.That(repair.Preview.Broken.activeInHierarchy, Is.False, repair.name + " repaired");
                Assert.That(repair.InstalledPatch.activeInHierarchy, Is.True, repair.name + " patch visible");
                Assert.That(plate.Stored, Is.True);
                tick.Invoke(input, new object[] { null, false, 0f });
            }
            Assert.That(SpaceWallDamagePreview.TryTriggerRandom(out _), Is.False, "used plate is not replenished");
            Match.End();
        }
    }
}
#endif
