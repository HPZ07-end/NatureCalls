#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NatureCalls.Core;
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
        public IEnumerator UrineCollectionUsesActualAmountAndEachDropletOnlyOnce()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var round = Object.FindFirstObjectByType<SpacePracticeRound>(); round.enabled = false;
            var space = player.GetComponent<SpacePracticeNeeds>(); space.enabled = false;
            var needs = player.GetComponent<PlayerNeeds>();
            var controller = player.GetComponent<CharacterController>();
            var shell = GameObject.Find("Toilet capsules").GetComponentsInChildren<MeshCollider>().First(item => item.name.StartsWith("Capsule_HollowShell"));
            controller.enabled = false; player.transform.position += shell.bounds.center - player.ViewOrigin; controller.enabled = true;
            Physics.SyncTransforms();
            space.Advance((30f - space.Bladder) * SpacePracticeNeeds.BladderFullSeconds / 100f);
            Assert.That(space.Urinate(), Is.True);
            Assert.That(round.CollectedUrine, Is.EqualTo(30).Within(.001f));
            Assert.That(space.Urinate(), Is.False, "empty bladder cannot add urine");
            Assert.That(space.Relieve(), Is.False, "Capsule entry cannot bypass the outlet threshold.");
            Transit.Ready(player);
            Assert.That(space.Relieve(), Is.False, "Dressed");
            player.GetComponent<NatureCalls.Player.PlayerAppearance>().SetPants(true);
            Assert.That(space.Relieve(), Is.False, "Still lowering");
            yield return new WaitForSeconds(.75f);
            Assert.That(space.Relieve(), Is.True);
            Assert.That(round.CollectedUrine, Is.EqualTo(30).Within(.001f), "stool does not add urine");
            controller.enabled = false; player.transform.position = new Vector3(0, 2, 0); controller.enabled = true;
            space.Advance((40f - space.Bladder) * SpacePracticeNeeds.BladderFullSeconds / 100f);
            Assert.That(space.Urinate(), Is.True);
            Assert.That(round.CollectedUrine, Is.EqualTo(30).Within(.001f), "outside urine must be collected first");
            var waste = Object.FindFirstObjectByType<SpaceWaste>();
            var pieces = waste.GetComponentsInChildren<Rigidbody>();
            Assert.That(waste.SuctionPiece(pieces[0].transform, player), Is.True);
            Assert.That(round.CollectedUrine, Is.EqualTo(40).Within(.001f));
            Assert.That(waste.SuctionPiece(pieces[0].transform, player), Is.False, "cannot collect the same droplet twice");
            Assert.That(waste.SuctionPiece(pieces[1].transform, player), Is.True);
            Assert.That(round.CollectedUrine, Is.EqualTo(50).Within(.001f));
            Assert.That(waste.SuctionPiece(pieces[2].transform, player), Is.True);
            Assert.That(round.CollectedUrine, Is.EqualTo(70).Within(.001f));
            Match.End();
        }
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
            space.Advance((50f - space.Bladder) * SpacePracticeNeeds.BladderFullSeconds / 100f);
            Assert.That(space.Urinate(), Is.True, "Outside relief creates waste.");
            Assert.That(space.Health, Is.EqualTo(SpacePracticeNeeds.MaximumHealth), "Voluntary relief does not cause accident damage.");
            Assert.That(space.Bladder, Is.Zero);
            var waste = Object.FindFirstObjectByType<SpaceWaste>();
            Assert.That(waste, Is.Not.Null);
            Assert.That(waste.IsUrine, Is.True);
            var droplets = waste.GetComponentsInChildren<Rigidbody>();
            Assert.That(droplets, Has.Length.EqualTo(3));
            Assert.That(droplets.All(body => !body.useGravity && body.linearVelocity.sqrMagnitude > 0), Is.True);
            Assert.That(droplets[0].GetComponent<SphereCollider>().radius, Is.LessThan(droplets[2].GetComponent<SphereCollider>().radius));
            Assert.That(Vector3.Dot(droplets[0].linearVelocity.normalized, droplets[2].linearVelocity.normalized), Is.LessThan(.99f));
            Object.Destroy(waste.gameObject);
            yield return null;
            space.Advance((50f - space.Bladder) * SpacePracticeNeeds.BladderFullSeconds / 100f);
            var shell = GameObject.Find("Toilet capsules").GetComponentsInChildren<MeshCollider>().First(item => item.name.StartsWith("Capsule_HollowShell"));
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position += shell.bounds.center - player.ViewOrigin;
            controller.enabled = true;
            Physics.SyncTransforms();
            Assert.That(space.InsideCapsule(), Is.True);
            Assert.That(space.Urinate(), Is.True);
            Assert.That(space.Bladder, Is.Zero);
            Assert.That(needs.Transit.Urge, Is.Zero);
            Assert.That(GameObject.Find("Space capsule suction effect"), Is.Not.Null, "Inside relief starts the suction animation.");
            Assert.That(Object.FindFirstObjectByType<SpaceWaste>(), Is.Null, "Inside relief must not leave outside waste.");
            Assert.That(space.Relieve(), Is.False, "Capsule entry cannot bypass the outlet threshold.");
            Transit.Ready(player);
            Assert.That(space.Relieve(), Is.False, "Dressed");
            player.GetComponent<NatureCalls.Player.PlayerAppearance>().SetPants(true);
            Assert.That(space.Relieve(), Is.False, "Still lowering");
            yield return new WaitForSeconds(.75f);
            Assert.That(space.Relieve(), Is.True);
            Assert.That(needs.Bowel, Is.Zero);
            space.Advance((100f - space.Bladder) * SpacePracticeNeeds.BladderFullSeconds / 100f);
            space.Advance(9.9f);
            Assert.That(space.Accidents, Is.Zero);
            space.Advance(.2f);
            Assert.That(space.Accidents, Is.EqualTo(1));
            Assert.That(space.Health, Is.EqualTo(SpacePracticeNeeds.MaximumHealth), "Inside the capsule an accident is safely handled.");
            Assert.That(space.Bladder, Is.Zero);
            yield return new WaitForSeconds(1.5f);
            Assert.That(GameObject.Find("Space capsule suction effect"), Is.Null, "Suction visuals should disappear after the animation.");
            Match.End();
        }

        [UnityTest]
        public IEnumerator OutsideAccidentsCreateTheCorrectWaste()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false; player.transform.position = new Vector3(0, 2, 0); controller.enabled = true;
            var needs = player.GetComponent<PlayerNeeds>();
            var space = player.GetComponent<SpacePracticeNeeds>(); space.enabled = false;
            Assert.That(space.InsideCapsule(), Is.False);
            space.Advance((100f - space.Bladder) * SpacePracticeNeeds.BladderFullSeconds / 100f); space.Advance(9.9f);
            Assert.That(Object.FindObjectsByType<SpaceWaste>(FindObjectsSortMode.None), Is.Empty);
            space.Advance(.2f);
            var urineWaste = Object.FindObjectsByType<SpaceWaste>(FindObjectsSortMode.None).Single();
            Assert.That(urineWaste.IsUrine, Is.True);
            var round = Object.FindFirstObjectByType<SpacePracticeRound>();
            Assert.That(urineWaste.SuctionPiece(urineWaste.GetComponentsInChildren<Rigidbody>()[0].transform, player), Is.True);
            Assert.That(round.CollectedUrine, Is.EqualTo(25).Within(.01f), "a small droplet from a full accident is one quarter");
            Assert.That(space.Health, Is.EqualTo(SpacePracticeNeeds.MaximumHealth - SpacePracticeNeeds.AccidentDamage));
            Transit.Full(player);
            needs.Advance(5.1f);
            var waste = Object.FindObjectsByType<SpaceWaste>(FindObjectsSortMode.None);
            Assert.That(waste.Count(item => !item.IsUrine), Is.EqualTo(1));
            Assert.That(space.Health, Is.EqualTo(SpacePracticeNeeds.MaximumHealth - 2 * SpacePracticeNeeds.AccidentDamage));
            Match.End();
        }

        [UnityTest]
        public IEnumerator ThreeStoolKindsReuseExistingArtAndFloat()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var art = MessArt.Current;
            Assert.That(art, Is.Not.Null);
            foreach (var kind in new[] { StoolKind.Hard, StoolKind.Soft, StoolKind.Loose })
            {
                var waste = SpaceWaste.Spawn(player, false, kind);
                var filter = waste.GetComponentInChildren<MeshFilter>();
                var expected = kind == StoolKind.Hard ? art.HardPellets : art.SoftSquashed;
                if (kind != StoolKind.Loose) Assert.That(filter.sharedMesh, Is.SameAs(expected), kind.ToString());
                Assert.That(waste.GetComponentsInChildren<Rigidbody>(), Has.Length.EqualTo(kind == StoolKind.Loose ? 3 : 1));
                Assert.That(waste.GetComponentInChildren<Rigidbody>().useGravity, Is.False);
                Object.Destroy(waste.gameObject);
            }
            Match.End();
        }

        [UnityTest]
        public IEnumerator FloatingWasteBouncesWithoutLosingSpeed()
        {
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.transform.position = new Vector3(100, 100, 100);
            ball.transform.localScale = Vector3.one * .2f;
            var body = ball.AddComponent<Rigidbody>();
            body.useGravity = false; body.linearDamping = 0;
            ball.AddComponent<SpaceWasteBounce>().StartDrifting(Vector3.right * 2f);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = new Vector3(101, 100, 100);
            wall.transform.localScale = new Vector3(.1f, 3, 3);
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.8f);
            Assert.That(body.linearVelocity.x, Is.LessThan(0));
            Assert.That(body.linearVelocity.magnitude, Is.EqualTo(2f).Within(.02f));
            Object.Destroy(ball); Object.Destroy(wall);
        }

        [UnityTest]
        public IEnumerator VacuumCleansOnlyAimedWasteWithAnimation()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false; player.transform.position = new Vector3(100, 100, 100); controller.enabled = true;
            var vacuum = Object.FindFirstObjectByType<SpaceVacuum>();
            Assert.That(vacuum, Is.Not.Null);
            vacuum.ApplySharedPickup(player);
            var waste = SpaceWaste.Spawn(player, true, StoolKind.Soft);
            var pieces = waste.GetComponentsInChildren<Rigidbody>();
            pieces[0].position = player.ViewRay.GetPoint(2f);
            pieces[1].position = player.ViewRay.GetPoint(2f) + Vector3.right * 2f;
            pieces[2].position = player.ViewRay.GetPoint(2f) - Vector3.right * 2f;
            Physics.SyncTransforms();
            Assert.That(vacuum.TrySuction(player), Is.True);
            Assert.That(pieces[0].isKinematic, Is.True);
            yield return new WaitForSeconds(.8f);
            Assert.That(waste.GetComponentsInChildren<Rigidbody>(), Has.Length.EqualTo(2));
            Assert.AreEqual(1, Object.FindFirstObjectByType<SpaceAudio>().SlurpCount);
            Object.Destroy(waste.gameObject);
            Match.End();
        }

        [UnityTest]
        public IEnumerator WastePollutesAirUntilEachPieceIsSuctioned()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var round = Object.FindFirstObjectByType<SpacePracticeRound>();
            round.enabled = false;
            var waste = SpaceWaste.Spawn(player, true, StoolKind.Soft);
            var pieces = waste.GetComponentsInChildren<Rigidbody>();
            Assert.That(round.WastePieceCount, Is.EqualTo(3));
            float before = round.Air;
            round.Advance(10);
            Assert.That(round.Air, Is.EqualTo(before - 4f).Within(.01f));
            Assert.That(waste.SuctionPiece(pieces[0].transform, player), Is.True);
            Assert.That(round.WastePieceCount, Is.EqualTo(2));
            before = round.Air;
            round.Advance(10);
            Assert.That(round.Air, Is.EqualTo(before - 3f).Within(.01f));
            Assert.That(waste.SuctionPiece(pieces[1].transform, player), Is.True);
            Assert.That(waste.SuctionPiece(pieces[2].transform, player), Is.True);
            Assert.That(round.WastePieceCount, Is.Zero);
            before = round.Air;
            round.Advance(10);
            Assert.That(round.Air, Is.EqualTo(before - 1f).Within(.01f));
            Object.Destroy(waste.gameObject);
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
