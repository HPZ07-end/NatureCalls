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
        [Test]
        public void LowHealthPulseLeavesAimClear()
        {
            Assert.Zero(SpaceAudio.Distress(40));
            Assert.Zero(SpaceAudio.Distress(0));
            Assert.Greater(SpaceAudio.Distress(5), SpaceAudio.Distress(35));
            Assert.Zero(SpaceEventEffects.EdgeMask(.75f, -.75f));
            Assert.AreEqual(1f, SpaceEventEffects.EdgeMask(-1, 0));
            float peak = SpaceEventEffects.EdgeStrength(1, .06f);
            Assert.LessOrEqual(peak, .26f);
            Assert.Greater(peak, SpaceEventEffects.EdgeStrength(1, .7f));
            Assert.Greater(peak, SpaceEventEffects.EdgeStrength(0, .06f));
        }

        [UnityTest]
        public IEnumerator ManeuverHitsSolidFittingOnlyOnce()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var round = Object.FindFirstObjectByType<SpacePracticeRound>();
            var pilot = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var needs = pilot.GetComponent<SpacePracticeNeeds>();
            var controller = pilot.GetComponent<CharacterController>();
            controller.enabled = false;
            pilot.transform.position = Vector3.up * 50;
            controller.enabled = true;
            var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.transform.position = pilot.transform.position + Vector3.right * 2;
            panel.transform.localScale = new Vector3(.15f, 6, 6);
            Physics.SyncTransforms();
            float before = needs.Health;
            round.Advance(round.Remaining - SpacePracticeRound.Duration + 45f);
            yield return new WaitForSeconds(1.2f);
            Assert.AreEqual(before - 5f, needs.Health);
            Object.Destroy(panel);
        }

        [Test]
        public void AirWarningWaitsForQuietAndRearmsAfterRecovery()
        {
            bool warned = false;
            Assert.IsFalse(SpaceAudio.WarnAir(30, false, ref warned));
            Assert.IsFalse(SpaceAudio.WarnAir(29, true, ref warned));
            Assert.IsTrue(SpaceAudio.WarnAir(28, false, ref warned));
            Assert.IsFalse(SpaceAudio.WarnAir(34, false, ref warned));
            Assert.IsFalse(SpaceAudio.WarnAir(15, false, ref warned));
            Assert.IsFalse(SpaceAudio.WarnAir(35, true, ref warned));
            Assert.IsTrue(SpaceAudio.WarnAir(29, false, ref warned));
        }

        [Test]
        public void LeakHasLimitedReachAndSpeed()
        {
            Assert.AreEqual(0f, SpaceLeakPull.Speed(5));
            Assert.AreEqual(1.6f, SpaceLeakPull.Speed(1));
            Assert.Less(SpaceLeakPull.Speed(4), SpaceLeakPull.Speed(2));
        }

        [Test]
        public void PowerProtectsOccupantsAndFiltersOnlyPollution()
        {
            var grid = new SpacePower();
            Assert.AreEqual(7, grid.Mask);
            Assert.IsNotNull(grid.Transfer(SpaceDevice.A, SpaceDevice.Purifier, 0, 1, false));
            Assert.IsNull(grid.Transfer(SpaceDevice.A, SpaceDevice.Purifier, 0, 0, false));
            Assert.AreEqual(22, grid.Mask);
            Assert.AreEqual(.84f, SpacePracticeRound.AirRate(grid.Filter(4), 1, 2), .0001f);
            Assert.IsNotNull(grid.Transfer(SpaceDevice.C, SpaceDevice.Oxygen, 14.99, 0, false));
            Assert.IsNull(grid.Transfer(SpaceDevice.C, SpaceDevice.Oxygen, 15, 0, false));
            Assert.AreEqual(28, grid.Mask);
            Assert.IsNotNull(grid.Transfer(SpaceDevice.Oxygen, SpaceDevice.A, 30, 0, true));
            Assert.IsNotNull(grid.Transfer(SpaceDevice.D, (SpaceDevice)255, 30, 0, false));
            Assert.IsNull(grid.Transfer(SpaceDevice.Purifier, SpaceDevice.A, 30, 0, false));
            Assert.AreEqual(4, grid.Filter(4));
        }

        [UnityTest]
        public IEnumerator PilotRoutesPowerAtBConsole()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var panel = SpacePowerConsole.Current;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var input = player.GetComponent<NatureCalls.Input.PlayerInput>();
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position += panel.transform.position - Vector3.forward - player.ViewOrigin;
            controller.enabled = true;
            Physics.SyncTransforms();
            TestAim.AimAt(player, panel);
            input.RefreshFocus();
            Assert.AreSame(panel, input.Focus);
            Assert.IsFalse(panel.Select(player, SpaceDevice.A));
            Assert.IsTrue(input.TryInteract());
            Assert.IsTrue(panel.IsOpenFor(player));
            yield return new WaitForSeconds(.5f);
            Assert.IsTrue(panel.Opened);
            Assert.IsTrue(panel.Select(player, SpaceDevice.A));
            panel.Close();
            Assert.IsFalse(panel.IsOpenFor(player));
            Assert.AreEqual(SpaceDevice.None, panel.Selected);
            Assert.AreEqual(7, panel.Grid.Mask);
            yield return new WaitForSeconds(.5f);
            Assert.IsEmpty(panel.GetComponentsInChildren<SpacePowerSwitch>());
            TestAim.AimAt(player, panel);
            Assert.IsTrue(input.TryInteract());
            yield return new WaitForSeconds(.5f);
            var switches = panel.GetComponentsInChildren<SpacePowerSwitch>();
            Assert.AreEqual(5, switches.Length);
            foreach (var device in new[] { SpaceDevice.A, SpaceDevice.Purifier })
            {
                var key = switches.Single(k => k.Device == device);
                TestAim.AimAt(player, key);
                input.RefreshFocus();
                Assert.AreSame(key, input.Focus);
                Assert.IsTrue(input.TryInteract());
            }
            panel.Close();
            Assert.AreEqual(22, panel.Grid.Mask);
            Assert.AreEqual(15, panel.Cooldown);
        }

        [TestCase(45, 1, 0)]
        [TestCase(185, 0, -1)]
        [TestCase(325, -1, 0)]
        public void ManeuverUsesSharedClock(int start, int x, int z)
        {
            double at = SpacePracticeRound.Duration - start;
            Assert.That(SpaceManeuver.At(at + 10.1).Seconds, Is.Zero);
            Assert.That(SpaceManeuver.At(at + 10).Pending, Is.True);
            Assert.That(SpaceManeuver.At(at + 5.1).VoiceDue, Is.False);
            Assert.That(SpaceManeuver.At(at + 5).VoiceDue, Is.True);
            Assert.That(SpaceManeuver.At(at).Active, Is.True);
            Assert.That(SpaceManeuver.At(at).Speed, Is.Zero);
            Assert.That(SpaceManeuver.At(at - .5).Speed, Is.EqualTo(7f));
            Assert.That(SpaceManeuver.At(at).Direction, Is.EqualTo(new Vector3(x, 0, z)));
            Assert.That(SpaceManeuver.At(at - 2.9).Seconds, Is.EqualTo(1));
            Assert.That(SpaceManeuver.At(at - 3).Seconds, Is.Zero);
        }

        [Test]
        public void SpaceBroadcastsFitWarningWindows()
        {
            foreach (var cue in new[] { "Maneuver", "Meteor", "Radiation", "Splat", "Burn" })
            {
                var clip = Resources.Load<AudioClip>("Audio/Space/Generated/" + cue);
                Assert.That(clip, Is.Not.Null, cue);
                Assert.That(clip.length, Is.InRange(.5f, 5f), cue);
            }
        }

        [UnityTest]
        public IEnumerator ManeuverPushesFreePilotButGripStopsDrift()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var world = Object.FindFirstObjectByType<Playground>();
            var player = world.OfflinePlayer;
            var round = world.GetComponent<SpacePracticeRound>();
            round.AdvanceTo(45);
            var start = player.transform.position;
            yield return new WaitForSeconds(.2f);
            Assert.That(player.transform.position.x, Is.GreaterThan(start.x + .1f));
            var flight = player.GetComponent<SpaceHandrailFlight>() ?? player.gameObject.AddComponent<SpaceHandrailFlight>();
            Assert.IsTrue(flight.Grab(Object.FindFirstObjectByType<SpaceHandrail>()));
            var fixedAt = player.transform.position;
            yield return new WaitForSeconds(.2f);
            Assert.That(Vector3.Distance(player.transform.position, fixedAt), Is.LessThan(.01f));
            Assert.That(player.GetComponent<SpacePracticeNeeds>().Health, Is.EqualTo(100f));
        }

        [UnityTest]
        public IEnumerator SpaceHandsSwitchCancelAndReleaseIndependently()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var input = player.GetComponent<NatureCalls.Input.PlayerInput>();
            var plate = Object.FindObjectsByType<SpaceRepairItem>(FindObjectsSortMode.None).Single(i => i.name == "Steel plate");
            var hammer = Object.FindObjectsByType<SpaceRepairItem>(FindObjectsSortMode.None).Single(i => i.name == "Hammer");
            hammer.ApplySharedPickup(player, NatureCalls.Player.HandSide.Right);
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = plate.AimPoint - Vector3.forward * .8f - Vector3.up * 1.3f;
            controller.enabled = true;
            Physics.SyncTransforms();
            TestAim.AimAt(player, plate);
            Assert.That(input.TryInteract(), Is.True);
            Assert.That(input.HeldItem, Is.EqualTo(plate));
            Assert.That(input.ItemInHand(false), Is.EqualTo(hammer));
            var press = new NatureCalls.Input.Intent { Interact = true, HoldInteraction = true };
            input.TickSpaceThrow(ref press);
            Assert.That(press.Interact, Is.True, "facility or pickup E must not start a throw");
            controller.enabled = false;
            player.transform.position = Vector3.up * 50;
            controller.enabled = true;
            Physics.SyncTransforms();
            yield return null;
            input.RefreshFocus();
            Assert.That(input.Focus, Is.Null);
            input.TickSpaceThrow(ref press);
            Assert.That(input.ToggleActiveHand(), Is.False);
            var cancel = new NatureCalls.Input.Intent { Release = true };
            input.TickSpaceThrow(ref cancel);
            Assert.That(input.ToggleActiveHand(), Is.True);
            Assert.That(input.HeldItem, Is.EqualTo(hammer));
            var tap = new NatureCalls.Input.Intent { Interact = true, InteractionReleased = true };
            input.TickSpaceThrow(ref tap);
            Assert.That(hammer.PickedUpBy, Is.Null);
            Assert.That(plate.PickedUpBy, Is.EqualTo(player));
            Assert.That(input.ToggleActiveHand(), Is.True);
            var charge = new NatureCalls.Input.Intent { Interact = true, HoldInteraction = true };
            input.TickSpaceThrow(ref charge);
            for (int frame = 0; frame < 200 && !input.SpaceThrowCharging; frame++)
            {
                var hold = new NatureCalls.Input.Intent { HoldInteraction = true };
                input.TickSpaceThrow(ref hold);
            }
            Assert.That(input.SpaceThrowCharging, Is.True);
            var release = new NatureCalls.Input.Intent { InteractionReleased = true };
            input.TickSpaceThrow(ref release);
            Assert.That(plate.InFlight, Is.True);
            Match.End();
        }

        [UnityTest]
        public IEnumerator OxygenStationShowsThenProcessesUrineWithoutOverfilling()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var round = Object.FindFirstObjectByType<SpacePracticeRound>(); round.enabled = false;
            var station = Object.FindFirstObjectByType<SpaceOxygenStation>();
            Assert.That(station, Is.Not.Null);
            var hardware = station.transform.Find("Filter assembly");
            Assert.That(hardware, Is.Not.Null);
            Assert.That(hardware.GetComponentsInChildren<Collider>().Any(c => c.enabled), Is.False);
            Assert.That(station.Button.enabled, Is.True);
            var obstacles = Object.FindObjectsByType<SpaceHandrail>(FindObjectsSortMode.None).SelectMany(rail => rail.GetComponentsInChildren<Collider>())
                .Concat(GameObject.Find("Toilet capsules").GetComponentsInChildren<Collider>())
                .Concat(GameObject.Find("D bed").GetComponentsInChildren<Collider>())
                .Where(collider => collider.enabled && !collider.isTrigger).ToArray();
            foreach (var own in station.GetComponentsInChildren<Collider>())
            foreach (var obstacle in obstacles)
                Assert.That(Physics.ComputePenetration(own, own.transform.position, own.transform.rotation, obstacle, obstacle.transform.position, obstacle.transform.rotation, out _, out _), Is.False, own.name + " overlaps " + obstacle.name);
            Assert.That(round.StartOxygenProduction(), Is.False, "cannot produce with no urine or full air");
            round.Advance(100f);
            round.AddCollectedUrine(100f);
            Assert.IsFalse(round.StartOxygenProduction(), "power is required even with urine and air capacity");
            Assert.IsNull(round.Power.Transfer(SpaceDevice.A, SpaceDevice.Oxygen, 100, 0, false));
            Assert.That(round.AvailableOxygen, Is.EqualTo(20f).Within(.01f));
            round.Advance(1f);
            Assert.That(round.AvailableOxygen, Is.EqualTo(20f).Within(.01f), "oxygen potential depends on urine, not the air level");
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false; player.transform.position = station.AimPoint + Vector3.forward - Vector3.up * 1.5f; controller.enabled = true;
            Physics.SyncTransforms();
            var input = player.GetComponent<NatureCalls.Input.PlayerInput>();
            TestAim.AimAt(player, station);
            Assert.That(station.CanInteract(new InteractionContext(player, 0, false, null)), Is.True, "station should be in reach");
            input.RefreshFocus();
            Assert.That(input.Focus, Is.SameAs(station), "station is aimed at");
            Assert.That(input.TryInteract(), Is.True, "E opens preview");
            Assert.That(station.Confirming, Is.True);
            Assert.That(input.TryInteract(), Is.True, "E confirms production");
            Assert.That(round.OxygenProcessing, Is.True);
            yield return null;
            Assert.IsTrue(round.GetComponent<SpaceEventEffects>().Producing);
            Assert.That(round.CollectedUrine, Is.EqualTo(100f));
            round.Advance(3f);
            Assert.That(round.OxygenProcessing, Is.False);
            yield return null;
            Assert.IsFalse(round.GetComponent<SpaceEventEffects>().Producing);
            Assert.That(round.CollectedUrine, Is.EqualTo(48f).Within(.02f));
            Assert.That(round.Air, Is.EqualTo(100f).Within(.02f));
            Assert.That(round.StartOxygenProduction(), Is.False, "full air leaves remaining urine untouched");
            round.Advance(100f);
            Assert.That(round.StartOxygenProduction(), Is.True);
            round.Advance(3f);
            Assert.That(round.CollectedUrine, Is.EqualTo(0f).Within(.01f), "all urine is consumed when its oxygen fits");
            Match.End();
        }
        [UnityTest]
        public IEnumerator AedCabinetOpensBeforeDeviceCanBePickedUp()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var cabinet = GameObject.Find("AED wall cabinet").GetComponent<HingedContainer>();
            var aed = cabinet.GetComponentInChildren<SpaceAED>();
            var controller = player.GetComponent<CharacterController>();
            var input = player.GetComponent<NatureCalls.Input.PlayerInput>();
            controller.enabled = false; player.transform.position = cabinet.Shape.bounds.center + Vector3.back * .85f - Vector3.up * 1.5f; controller.enabled = true;
            Physics.SyncTransforms();
            Assert.That(cabinet.IsOpen, Is.False);
            Assert.That(aed.CanPickup(player), Is.False);
            TestAim.AimAt(player, cabinet);
            Assert.That(input.TryInteract(), Is.True, "aim and press E to open cabinet");
            Assert.That(cabinet.IsOpen, Is.True);
            yield return new WaitForSeconds(.5f);
            TestAim.AimAt(player, aed);
            Assert.That(input.TryInteract(), Is.True, "aim and press E to pick up AED");
            Assert.That(aed.PickedUpBy, Is.SameAs(player));
            var panel = cabinet.Hinges[0].GetComponentInChildren<BoxCollider>();
            player.LookAt(panel.bounds.center);
            Assert.That(input.TryInteract(), Is.True, "aim at the open door and press E to close it");
            Assert.That(cabinet.IsOpen, Is.False);
            Match.End();
        }
        [UnityTest]
        public IEnumerator AedCabinetHasDeviceAndDoesNotOverlapShelterOrHandrails()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var cabinet = GameObject.Find("AED wall cabinet");
            Assert.That(cabinet, Is.Not.Null);
            Assert.That(cabinet.transform.Find("AED device placeholder/Handle top"), Is.Not.Null);
            var obstacles = Object.FindObjectsByType<SpaceHandrail>(FindObjectsSortMode.None)
                .SelectMany(rail => rail.GetComponentsInChildren<Collider>()).Where(c => !c.isTrigger)
                .Concat(GameObject.Find("Emergency shelter").GetComponentsInChildren<Collider>().Where(c => !c.isTrigger)).ToArray();
            foreach (var own in cabinet.GetComponentsInChildren<Collider>())
            foreach (var obstacle in obstacles)
                Assert.That(Physics.ComputePenetration(own, own.transform.position, own.transform.rotation, obstacle, obstacle.transform.position, obstacle.transform.rotation, out _, out _), Is.False, own.name + " overlaps " + obstacle.name);
            Match.End();
        }
        [UnityTest]
        public IEnumerator ZeroHealthStopsLocalMovementAndInteraction()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            player.SetControl(true);
            var needs = player.GetComponent<SpacePracticeNeeds>();
            needs.ApplyDamage(SpacePracticeNeeds.MaximumHealth);
            Assert.That(needs.Incapacitated, Is.True);
            Assert.That(player.Immobile, Is.True);
            var marker = player.transform.Find("Space emergency marker");
            Assert.That(marker, Is.Not.Null, "zero health shows an emergency marker");
            Assert.That(marker.GetComponentsInChildren<Renderer>(), Has.Length.EqualTo(2));
            Assert.That(marker.gameObject.layer, Is.Not.EqualTo(NatureCalls.Camera.CameraController.LocalBodyLayer));
            var before = player.transform.position;
            player.MoveZeroGravity(Vector2.up, 1f, 1f);
            Assert.That(Vector3.Distance(before, player.transform.position), Is.LessThan(.001f));
            Assert.That(player.GetComponent<NatureCalls.Input.PlayerInput>().TryInteract(), Is.False);
            yield return null;
            Assert.That(needs.Health, Is.Zero);
            Match.End();
        }
        [UnityTest]
        public IEnumerator MeteorOnlyLeaksAfterImpactAndRequiresClosedShelter()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var needs = player.GetComponent<SpacePracticeNeeds>(); needs.enabled = false;
            var round = Object.FindFirstObjectByType<SpacePracticeRound>(); round.enabled = false;
            var shelter = GameObject.Find("Emergency shelter");
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false; player.transform.position = shelter.transform.TransformPoint(new Vector3(4, 1, 0)); controller.enabled = true;
            var initialAir = round.Air;
            Assert.That(round.StartMeteor(), Is.True);
            Assert.That(round.StartRadiation(), Is.False, "events do not overlap");
            round.Advance(SpacePracticeRound.MeteorWarningSeconds);
            Assert.That(round.Meteor, Is.EqualTo(SpacePracticeRound.MeteorStage.Impact));
            Assert.That(round.LeakCount, Is.Zero, "no break during warning");
            round.Advance(2);
            Assert.That(round.LeakCount, Is.Zero, "no leak during impact");
            Assert.That(needs.Health, Is.EqualTo(SpacePracticeNeeds.MaximumHealth - 6).Within(.01f));
            controller.enabled = false; player.transform.position += shelter.transform.TransformPoint(new Vector3(0, 1.35f, 0)) - player.ViewOrigin; controller.enabled = true;
            shelter.GetComponent<Door>().SetOpen(false);
            Assert.That(round.IsSheltered(player), Is.True);
            round.Advance(3);
            Assert.That(needs.Health, Is.EqualTo(SpacePracticeNeeds.MaximumHealth - 6).Within(.01f));
            Assert.That(round.LeakCount, Is.EqualTo(1));
            Assert.That(round.MeteorResult, Does.Contain("舱损坏"));
            Assert.That(round.Air, Is.EqualTo(initialAir - 2f).Within(.01f), "leak begins only after impact");
            var air = round.Air;
            round.Advance(2);
            Assert.That(round.Air, Is.EqualTo(air - 1.2f).Within(.01f));
            Match.End();
        }
        [UnityTest]
        public IEnumerator RadiationRequiresPlayerInsideAndDoorClosed()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var world = Object.FindFirstObjectByType<Playground>();
            var player = world.OfflinePlayer;
            var needs = player.GetComponent<SpacePracticeNeeds>(); needs.enabled = false;
            var round = Object.FindFirstObjectByType<SpacePracticeRound>(); round.enabled = false;
            var shelter = GameObject.Find("Emergency shelter");
            var door = shelter.GetComponent<Door>();
            Assert.That(round.StartRadiation(), Is.True);
            Assert.That(round.StartRadiation(), Is.False);
            round.Advance(SpacePracticeRound.RadiationWarningSeconds);
            Assert.That(round.Radiation, Is.EqualTo(SpacePracticeRound.RadiationStage.Storm));
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position += shelter.transform.TransformPoint(new Vector3(0, 1.35f, 0)) - player.ViewOrigin;
            controller.enabled = true;
            door.SetOpen(true);
            Assert.That(round.IsSheltered(player), Is.False, "open door is unsafe");
            float health = needs.Health;
            round.Advance(2);
            Assert.That(needs.Health, Is.EqualTo(health - 4).Within(.01f));
            door.SetOpen(false);
            Assert.That(round.IsSheltered(player), Is.True, "closed door and inside are safe");
            health = needs.Health;
            round.Advance(2);
            Assert.That(needs.Health, Is.EqualTo(health).Within(.01f));
            controller.enabled = false; player.transform.position = shelter.transform.TransformPoint(new Vector3(4, 1, 0)); controller.enabled = true;
            Assert.That(round.IsSheltered(player), Is.False, "closed door alone does not protect players outside");
            round.Advance(6);
            Assert.That(round.Radiation, Is.EqualTo(SpacePracticeRound.RadiationStage.Idle));
            Assert.That(needs.Health, Is.EqualTo(health - 12).Within(.01f));
            Match.End();
        }
        [UnityTest]
        public IEnumerator InitialVacuumDoesNotOverlapOtherTools()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            Physics.SyncTransforms();
            var vacuum = Object.FindFirstObjectByType<SpaceVacuum>();
            var brush = Object.FindFirstObjectByType<SpaceBrush>();
            var cabinet = vacuum.PickupContainer;
            Assert.AreSame(cabinet, brush.PickupContainer);
            var brushShape = brush.GetComponent<Collider>();
            Assert.IsTrue(cabinet.Shape.bounds.Contains(brushShape.bounds.min));
            Assert.IsTrue(cabinet.Shape.bounds.Contains(brushShape.bounds.max));
            foreach (var other in Physics.OverlapSphere(brushShape.bounds.center, brushShape.bounds.extents.x, ~0, QueryTriggerInteraction.Ignore))
                Assert.AreSame(brushShape, other, other.name);
            Assert.That(GameObject.Find("Hammer fittings"), Is.Not.Null);
            var shape = vacuum.GetComponent<Collider>();
            Assert.That(vacuum.PickupContainer.Shape.bounds.Contains(shape.bounds.center), Is.True, "vacuum must start inside cabinet");
            foreach (var item in Object.FindObjectsByType<SpaceRepairItem>(FindObjectsSortMode.None).Where(item => item != vacuum))
            {
                var other = item.GetComponent<Collider>();
                Assert.That(Physics.ComputePenetration(shape, shape.transform.position, shape.transform.rotation, other, other.transform.position, other.transform.rotation, out _, out _), Is.False, item.name);
            }
            Match.End();
        }
        [UnityTest]
        public IEnumerator ToolCannotBePlacedInsideSolidObstacle()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var tool = Object.FindFirstObjectByType<SpaceVacuum>();
            var obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obstacle.transform.position = new Vector3(100, 100, 100);
            Physics.SyncTransforms();
            Assert.That(tool.CanRestAt(obstacle.transform.position, Quaternion.identity), Is.False);
            Assert.That(tool.CanRestAt(obstacle.transform.position + Vector3.right * 3, Quaternion.identity), Is.True);
            Object.Destroy(obstacle);
            Match.End();
        }
        [UnityTest]
        public IEnumerator VacuumCanBeChargedAndShortDropUsesVisiblePosition()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            player.SetControl(true);
            var vacuum = Object.FindFirstObjectByType<SpaceVacuum>();
            vacuum.ApplySharedPickup(player);
            yield return null;
            var visual = vacuum.GetComponent<HeldItemVisual>();
            Assert.That(visual.TryGetSpaceDropPose(out var position, out var rotation), Is.True);
            var input = player.GetComponent<NatureCalls.Input.PlayerInput>();
            var drop = typeof(NatureCalls.Input.PlayerInput).GetMethod("TryThrowCarriedItem", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.That((bool)drop.Invoke(input, null), Is.True);
            Assert.That(Vector3.Distance(vacuum.transform.position, position), Is.LessThan(.01f));
            Assert.That(Quaternion.Angle(vacuum.transform.rotation, rotation), Is.LessThan(.1f));
            Assert.That(vacuum.GetComponent<Rigidbody>().isKinematic, Is.True);
            yield return new WaitForFixedUpdate();
            vacuum.ApplySharedPickup(player);
            Assert.That(vacuum.LaunchInZeroGravity(player, new Vector3(100, 100, 100), Vector3.right, .5f), Is.True);
            Assert.That(vacuum.GetComponent<Rigidbody>().useGravity, Is.False);
            yield return new WaitForSeconds(.2f);
            Assert.That(vacuum.transform.position.x, Is.GreaterThan(100.1f), $"velocity={vacuum.GetComponent<Rigidbody>().linearVelocity}, kinematic={vacuum.GetComponent<Rigidbody>().isKinematic}");
            yield return new WaitForSeconds(1.2f);
            Assert.That(vacuum.transform.position.x, Is.GreaterThan(101f));
            Assert.That(vacuum.GetComponent<Rigidbody>().isKinematic, Is.True);
            Match.End();
        }
        [UnityTest]
        public IEnumerator LocalSpaceToolsShowInFirstPersonAndDisappearWhenDropped()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            player.SetControl(true);
            var tools = Object.FindObjectsByType<SpaceRepairItem>(FindObjectsSortMode.None).Cast<Item>().ToArray();
            Assert.That(tools, Has.Length.EqualTo(4));
            foreach (var tool in tools)
            {
                tool.ApplySharedPickup(player);
                yield return null;
                var view = tool.GetComponent<HeldItemVisual>().Visual;
                Assert.That(view, Is.Not.Null, tool.name);
                Assert.That(view.GetComponentsInChildren<MeshRenderer>().All(renderer => renderer.gameObject.layer == 0), Is.True, tool.name);
                var offset = Quaternion.Inverse(player.ViewRotation) * (view.transform.position - player.ViewOrigin);
                Assert.That(offset.z, Is.InRange(.3f, 1f), tool.name);
                tool.ApplySharedRest(tool.transform.position, tool.transform.rotation);
                yield return null;
                Assert.That(tool.GetComponent<HeldItemVisual>().Visual, Is.Null, tool.name);
            }
            Match.End();
        }
        [UnityTest]
        public IEnumerator ThrowStrengthControlsDistanceInEmptySpace()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var item = Object.FindObjectsByType<SpaceRepairItem>(FindObjectsSortMode.None).Single(value => value.name == "Hammer");
            var start = new Vector3(100, 100, 100);
            item.ApplySharedPickup(player);
            Assert.That(item.LaunchInZeroGravity(player, start, Vector3.right, 0), Is.True);
            yield return new WaitForSeconds(1.3f);
            float shortDistance = Vector3.Distance(item.transform.position, start);
            Assert.That(item.GetComponent<Rigidbody>().isKinematic, Is.True);
            Assert.That(shortDistance, Is.InRange(.5f, .9f), "A weak throw should stop nearby in empty space.");
            item.ApplySharedPickup(player);
            Assert.That(item.LaunchInZeroGravity(player, start, Vector3.right, 1), Is.True);
            yield return new WaitForSeconds(1.3f);
            float longDistance = Vector3.Distance(item.transform.position, start);
            Assert.That(item.GetComponent<Rigidbody>().isKinematic, Is.True);
            Assert.That(longDistance, Is.GreaterThan(shortDistance + 3f), "A full throw should travel farther.");
            Assert.That(longDistance, Is.LessThan(7.4f));
            Match.End();
        }

        [UnityTest]
        public IEnumerator SteelPlateCollidesWithActualHandrail()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var container = GameObject.Find("Engineering props preview").GetComponentInChildren<HingedContainer>();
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
            var container = GameObject.Find("Engineering props preview").GetComponentInChildren<HingedContainer>();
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
            var container = GameObject.Find("Engineering props preview").GetComponentInChildren<HingedContainer>();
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
            var container = GameObject.Find("Engineering props preview").GetComponentInChildren<HingedContainer>();
            var items = Object.FindObjectsByType<SpaceRepairItem>(FindObjectsSortMode.None).Where(item => item is not SpaceVacuum && item is not SpaceBrush).OrderBy(item => item.name == "Hammer" ? 0 : 1).ToArray();
            Assert.That(items, Has.Length.EqualTo(2));
            Assert.That(container.OpenAngle, Is.EqualTo(90f));
            Assert.That(container.Hinges.All(hinge => Quaternion.Angle(hinge.localRotation, Quaternion.identity) < .1f), Is.True, "doors start closed");
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = container.Shape.bounds.center + Vector3.back * .7f + Vector3.down * 1.2f;
            controller.enabled = true;
            Physics.SyncTransforms();
            var ctx = new InteractionContext(player, 0, false, null);
            Assert.That(items[0].CanPickup(player), Is.False, "closed cabinet must block the hammer");
            Assert.That(items[1].PickupContainer, Is.Null, "plate is stored outside the cabinet");
            controller.enabled = false; player.transform.position = items[1].AimPoint + Vector3.down; controller.enabled = true;
            Assert.That(items[1].CanPickup(player), Is.True, "plate can be picked up while cabinet is closed");
            controller.enabled = false; player.transform.position = container.Shape.bounds.center + Vector3.back * .7f + Vector3.down * 1.2f; controller.enabled = true;
            Assert.That(container.Perform(ctx), Is.True);
            Assert.That(container.IsOpen, Is.True);
            controller.enabled = false;
            player.transform.position = items[0].AimPoint + Vector3.back * .5f + Vector3.down;
            controller.enabled = true;
            Assert.That(items[0].Pickup(player), Is.True);
            Assert.That(items[1].Pickup(player), Is.False, "the same hand cannot take two tools");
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
