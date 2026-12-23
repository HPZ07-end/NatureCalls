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
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.Tests
{
    public sealed class SpaceMapV2CapsuleTests : SpaceSceneTests
    {
        [UnityTest]
        public IEnumerator SpacePantsGestureKeepsAimAndBlocksDressedRelief()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var input = player.GetComponent<PlayerInput>();
            var appearance = player.GetComponent<PlayerAppearance>();
            var needs = player.GetComponent<SpacePracticeNeeds>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var settings = InputSystem.settings;
            var mode = settings.updateMode;
            var background = settings.backgroundBehavior;
            var editor = settings.editorInputBehaviorInPlayMode;
            settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            void Mouse(Vector2 delta, bool left, bool right)
            {
                InputSystem.Update();
                var state = new MouseState { delta = delta };
                if (left) state = state.WithButton(MouseButton.Left);
                if (right) state = state.WithButton(MouseButton.Right);
                InputState.Change(mouse, state);
                mouse.MakeCurrent();
            }
            try
            {
                input.CaptureMouse = false;
                Transit.Ready(player);
                Assert.IsFalse(needs.Relieve());
                var pitch = player.Pitch;
                Mouse(Vector2.zero, true, true); yield return null;
                Mouse(Vector2.down * 80, true, true); yield return null;
                Mouse(Vector2.zero, false, false); yield return new WaitForSeconds(.75f);
                Assert.IsTrue(appearance.PantsLowered);
                Assert.That(appearance.PantsAmount, Is.GreaterThan(.95f));
                Assert.IsTrue(appearance.Trousers != null);
                Assert.AreEqual(pitch, player.Pitch);
                Mouse(Vector2.zero, true, true); yield return null;
                Mouse(Vector2.up * 80, true, true); yield return null;
                Mouse(Vector2.zero, false, false); yield return new WaitForSeconds(.75f);
                Assert.IsFalse(appearance.PantsLowered);
                Assert.AreEqual(0, appearance.PantsAmount);
                Assert.IsFalse(needs.Relieve());
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                settings.updateMode = mode;
                settings.backgroundBehavior = background;
                settings.editorInputBehaviorInPlayMode = editor;
                Match.End();
            }
        }

        [UnityTest]
        public IEnumerator WasteHitsRepairWallFloorAndCeilingWithoutDoubleCounting()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            foreach (var name in new[] { "A high wall preview", "C high wall preview", "D high wall preview", "Cabin collisions", "Beveled shelter shell" })
            {
                var surfaces = GameObject.Find(name).GetComponentsInChildren<Collider>()
                    .Where(c => c.enabled && !c.isTrigger).ToArray();
                Assert.That(surfaces, Is.Not.Empty, name);
                foreach (var surface in surfaces) Assert.That(SpaceWasteBounce.IsSurface(surface.transform), Is.True, surface.name);
            }
            foreach (var direction in new[] { Vector3.forward, Vector3.up, Vector3.down })
            {
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.transform.SetParent(GameObject.Find("A high wall preview").transform, false);
                wall.transform.position = Vector3.up * 50;
                var waste = SpaceWaste.Spawn(player, false, StoolKind.Soft, 4);
                var body = waste.GetComponentInChildren<Rigidbody>();
                body.position = wall.transform.position - direction * .85f;
                var piece = body.GetComponent<SpaceWasteBounce>();
                piece.StartDrifting(direction * 2);
                for (int i = 0; i < 30 && !piece.Attached; i++) yield return new WaitForFixedUpdate();
                Assert.That(piece.Attached, Is.True, direction.ToString());
                Assert.That(waste.AttachedStoolArea, Is.EqualTo(waste.Portion.Area));
                Assert.That(waste.FloatingStoolArea, Is.Zero);
                Assert.That(waste.RemainingStoolArea, Is.EqualTo(waste.Portion.Area));
                Object.Destroy(wall);
                Object.Destroy(waste.gameObject);
                yield return null;
            }
            Match.End();
        }

        [UnityTest]
        public IEnumerator BrushCleansAttachedStoolAndPreservesAuthor()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var brush = Object.FindFirstObjectByType<SpaceBrush>();
            Assert.That(brush, Is.Not.Null);
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = new Vector3(0, 50, 0);
            controller.enabled = true;
            brush.ApplySharedPickup(player);
            player.enabled = false;
            var waste = SpaceWaste.Spawn(player, false, StoolKind.Soft, 4);
            var piece = waste.GetComponentsInChildren<Rigidbody>()[0].transform;
            var point = player.ViewOrigin + player.ViewRotation * Vector3.forward * 1.2f;
            piece.GetComponent<SpaceWasteBounce>().Attach(point, -(player.ViewRotation * Vector3.forward), Mess.Now);
            Physics.SyncTransforms();
            Assert.That(waste.Portion.Author, Is.EqualTo(StoolOutput.AuthorOf(player)));
            Assert.That(brush.PickedUpBy, Is.EqualTo(player));
            Assert.That(Physics.SphereCastAll(player.ViewRay, .12f, 3f, ~0, QueryTriggerInteraction.Collide).Any(h => h.collider.transform == piece), Is.True, "Brush ray must reach the stain");
            Assert.That(brush.CleaningPrompt(player), Does.Contain("长按 F 清理"));
            var ray = player.ViewRay;
            Assert.That(brush.TryClean(player, ray, null), Is.False);
            Assert.That(brush.CleaningPrompt(player), Does.Contain("继续按住 F"));
            yield return new WaitForSeconds(.15f);
            brush.TryClean(player, ray, null);
            Assert.That(piece.GetComponent<SpaceWasteBounce>().CleaningProgress(player, out float fraction), Is.True);
            Assert.That(fraction, Is.GreaterThan(0));
            var rotor = brush.GetComponent<HeldItemVisual>().Visual.transform.Find(SpaceCleaningModel.Rotor);
            var sound = GameObject.Find("Space audio brush").GetComponent<AudioSource>();
            Assert.That(sound.clip, Is.Not.Null);
            Assert.That(sound.volume, Is.GreaterThan(0));
            var initial = rotor.localRotation;
            yield return new WaitForSeconds(.08f);
            Assert.That(Quaternion.Angle(initial, rotor.localRotation), Is.GreaterThan(.1f));
            yield return new WaitForSeconds(.4f);
            Assert.That(sound.volume, Is.Zero.Within(.001f));
            float deadline = Time.time + 12;
            while (waste && waste.RemainingStoolArea > 0 && Time.time < deadline)
            {
                brush.TryClean(player, ray, null);
                yield return new WaitForSeconds(.1f);
            }
            Assert.That(waste && waste.RemainingStoolArea <= .00001f, Is.True,
                "held=" + (brush.PickedUpBy == player) + " piece=" + piece.position + " ray=" + ray + " hits=" + string.Join(",", Physics.SphereCastAll(ray, .12f, 3f, ~0, QueryTriggerInteraction.Collide).OrderBy(h => h.distance).Select(h => h.collider.name)));
            Match.End();
        }

        [UnityTest]
        public IEnumerator AttachedUrineRequiresSustainedCleaningAndIsNotCollected()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var round = Object.FindFirstObjectByType<SpacePracticeRound>();
            var waste = SpaceWaste.Spawn(player, true, StoolKind.Soft, 100);
            var piece = waste.GetComponentsInChildren<Rigidbody>()[0].transform;
            piece.GetComponent<SpaceWasteBounce>().Attach(piece.position, Vector3.forward, Mess.Now);
            Assert.That(waste.Share(piece), Is.Zero);
            Assert.That(piece.GetComponent<SpaceWasteBounce>().Pollution, Is.EqualTo(.375f).Within(.01f));
            var dry = waste.GetComponentsInChildren<SpaceWasteBounce>()[1];
            dry.Attach(dry.transform.position, Vector3.up, Mess.Now - Portion.DrySeconds);
            Assert.That(dry.Pollution, Is.Zero);
            Assert.That(waste.SuctionPiece(piece, player), Is.False);
            float deadline = Time.time + 8;
            bool cleaned = false;
            while (!cleaned && Time.time < deadline)
            {
                yield return new WaitForSeconds(.1f);
                cleaned = waste.SuctionPiece(piece, player);
            }
            Assert.That(cleaned, Is.True);
            Assert.That(round.CollectedUrine, Is.Zero);
            Match.End();
        }

        [UnityTest]
        public IEnumerator LooseStoolCleaningSubtractsOnlyTheCleanedPiece()
        {
            Match.End();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/SpaceMapV2Prototype.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<Playground>().OfflinePlayer;
            var waste = SpaceWaste.Spawn(player, false, StoolKind.Loose, 1);
            var pieces = waste.GetComponentsInChildren<Rigidbody>();
            var total = waste.Portion.Area;
            Assert.That(pieces, Has.Length.EqualTo(3));
            var other = new Author(waste.Portion.Author.Id + 1);
            var rows = new System.Collections.Generic.List<Standing>
            {
                new() { Author = waste.Portion.Author, Slot = 0 },
                new() { Author = other, Slot = 1 }
            };
            var groups = new[] { waste, SpaceWaste.Spawn(player, true, StoolKind.Soft, 100),
                SpaceWaste.Spawn(player, false, StoolKind.Hard, 1) };
            Standings.CalculateSpace(groups, rows);
            Assert.That(rows[0].Author, Is.EqualTo(other));
            Assert.That(rows[0].Tiles, Is.Zero);
            Assert.That(rows[1].Tiles * Standings.SpaceAreaUnit, Is.EqualTo(.078).Within(.00001));
            Assert.That(waste.SuctionPiece(pieces[0].transform, player), Is.True);
            Assert.That(waste.RemainingStoolArea, Is.EqualTo(total * 2f / 3f).Within(.00001f));
            Standings.CalculateSpace(groups, rows);
            Assert.That(rows[1].Tiles * Standings.SpaceAreaUnit, Is.EqualTo(.062).Within(.00001));
            Assert.That(waste.SuctionPiece(pieces[0].transform, player), Is.False);
            Assert.That(waste.RemainingStoolArea, Is.EqualTo(total * 2f / 3f).Within(.00001f));
            Assert.That(waste.SuctionPiece(pieces[1].transform, player), Is.True);
            Assert.That(waste.SuctionPiece(pieces[2].transform, player), Is.True);
            Assert.That(waste.RemainingStoolArea, Is.EqualTo(0).Within(.00001f));
            Match.End();
        }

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
            Assert.That(space.Urinate(), Is.False, "Clothing blocks voluntary relief");
            player.GetComponent<PlayerAppearance>().LowerPants();
            yield return new WaitForSeconds(.75f);
            Assert.That(space.Urinate(), Is.True);
            Assert.That(round.CollectedUrine, Is.EqualTo(30).Within(.001f));
            Assert.That(space.Urinate(), Is.False, "empty bladder cannot add urine");
            Assert.That(space.Relieve(), Is.False, "Capsule entry cannot bypass the outlet threshold.");
            var outfit = player.GetComponent<PlayerAppearance>();
            outfit.SetPants(false);
            yield return new WaitForSeconds(.75f);
            Transit.Ready(player);
            Assert.That(outfit.PantsAmount, Is.Zero);
            Assert.That(space.Relieve(), Is.False, "Dressed");
            outfit.SetPants(true);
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
            Assert.That(space.Urinate(), Is.False, "Clothing blocks voluntary relief");
            player.GetComponent<PlayerAppearance>().LowerPants();
            yield return new WaitForSeconds(.75f);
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
            var outfit = player.GetComponent<PlayerAppearance>();
            outfit.SetPants(false);
            yield return new WaitForSeconds(.75f);
            Transit.Ready(player);
            Assert.That(outfit.PantsAmount, Is.Zero);
            Assert.That(space.Relieve(), Is.False, "Dressed");
            outfit.SetPants(true);
            Assert.That(space.Relieve(), Is.False, "Still lowering");
            yield return new WaitForSeconds(.75f);
            Assert.That(space.Relieve(), Is.True);
            Assert.That(needs.Bowel, Is.Zero);
            space.Advance((100f - space.Bladder) * SpacePracticeNeeds.BladderFullSeconds / 100f);
            Assert.That(space.UrineCountdown, Is.EqualTo(10));
            space.Advance(9.9f);
            Assert.That(space.UrineCountdown, Is.EqualTo(1));
            Assert.That(space.Accidents, Is.Zero);
            space.Advance(.2f);
            Assert.That(space.Accidents, Is.EqualTo(1));
            Assert.That(space.UrineCountdown, Is.Zero);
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
            var stool = waste.Single(item => !item.IsUrine);
            Assert.That(stool.Portion.Present, Is.True);
            Assert.That(stool.Portion.Author, Is.EqualTo(StoolOutput.AuthorOf(player)));
            Assert.That(stool.Portion.Amount, Is.EqualTo(needs.ReleasedAmount));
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
            var round = Object.FindFirstObjectByType<SpacePracticeRound>();
            float stored = round.CollectedUrine;
            var stool = SpaceWaste.Spawn(player, false, StoolKind.Soft, 1);
            Assert.That(stool.RemainingStoolArea, Is.GreaterThan(0));
            stool.GetComponentInChildren<Rigidbody>().position = player.ViewRay.GetPoint(1.5f);
            Physics.SyncTransforms();
            Assert.That(vacuum.TrySuction(player), Is.True);
            Assert.That(stool.RemainingStoolArea, Is.Zero);
            Assert.That(round.CollectedUrine, Is.EqualTo(stored));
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
            var waste = SpaceWaste.Spawn(player, true, StoolKind.Soft, 100);
            var pieces = waste.GetComponentsInChildren<Rigidbody>();
            Assert.That(round.WastePieceCount, Is.EqualTo(3));
            float before = round.Air;
            round.Advance(10);
            Assert.That(round.Air, Is.EqualTo(before - 4f).Within(.01f));
            Assert.That(waste.SuctionPiece(pieces[0].transform, player), Is.True);
            Assert.That(round.WastePieceCount, Is.EqualTo(2));
            before = round.Air;
            round.Advance(10);
            Assert.That(round.Air, Is.EqualTo(before - 3.25f).Within(.01f));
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
