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
            var cabinet = Object.FindFirstObjectByType<HingedContainer>();
            var controller = player.GetComponent<CharacterController>();
            Assert.That(repair, Is.Not.Null);
            controller.enabled = false; player.transform.position = cabinet.Shape.bounds.center + Vector3.back * .7f + Vector3.down * 1.2f; controller.enabled = true;
            Assert.That(cabinet.Perform(new InteractionContext(player, 0, false, null)), Is.True);
            var plate = repair.Plate;
            var target = repair.HitArea.bounds.center;
            var visualOffset = plate.AimPoint - plate.transform.position;
            plate.ApplySharedRest(target + Vector3.forward * 1.1f + Vector3.right * .35f - visualOffset, plate.transform.rotation);
            controller.enabled = false; player.transform.position = repair.Hammer.AimPoint + Vector3.down; controller.enabled = true;
            Assert.That(repair.Hammer.Pickup(player), Is.True);
            repair.Preview.SetBroken(true);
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
            round.Advance(1000f);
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
            var cabinet = Object.FindFirstObjectByType<HingedContainer>();
            controller.enabled = false; player.transform.position = cabinet.Shape.bounds.center + Vector3.back * .7f + Vector3.down * 1.2f; controller.enabled = true;
            Assert.That(cabinet.Perform(new InteractionContext(player, 0, false, null)), Is.True);
            var hammer = repairs[0].Hammer;
            controller.enabled = false; player.transform.position = hammer.AimPoint + Vector3.down; controller.enabled = true;
            Assert.That(hammer.Pickup(player), Is.True);
            var plate = repairs[0].Plate;
            var tick = typeof(PlayerInput).GetMethod("TickHeldInteraction", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            foreach (var repair in repairs)
            {
                var target = repair.HitArea.bounds.center;
                var inside = repair.name.StartsWith("C ") ? Vector3.right : Vector3.forward;
                plate.ApplySharedRest(target + inside, plate.transform.rotation);
                Physics.SyncTransforms();
                var offset = plate.AimPoint - plate.transform.position;
                plate.ApplySharedRest(target + inside * .5f + Vector3.up * .4f - offset, plate.transform.rotation);
                repair.Preview.SetBroken(true);
                controller.enabled = false; player.transform.position = target + inside * 1.15f - Vector3.up * 1.65f; controller.enabled = true;
                Physics.SyncTransforms();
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
