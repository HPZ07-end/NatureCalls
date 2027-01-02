using System.Collections;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using PlayerInput = NatureCalls.Input.PlayerInput;

/// <summary>Other fixtures predate StoolKind and expect a soft heap; they draw Soft unless a test forces another kind.</summary>
[SetUpFixture]
public sealed class StoolKindDefault
{
    [OneTimeSetUp] public void Force() { StoolOutput.Forced = StoolKind.Soft; PlayerInput.ReleaseScale = 0; } // settle the squat at once
    [OneTimeTearDown] public void Release() { StoolOutput.Forced = null; PlayerInput.ReleaseScale = 1f; }
}

namespace NatureCalls.Tests
{
    /// <summary>GLOSSARY Mess/StoolKind: the three floor forms, kicking, pickup cost, toilet load and loose inertia.</summary>
    public sealed class StoolTests
    {
        private Map.Playground world;
        private Movement player;
        private PlayerNeeds needs;

        [UnitySetUp] public IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync("Assets/Scenes/Playground.unity", LoadSceneMode.Additive);
            yield return null;
            world = Object.FindFirstObjectByType<Map.Playground>(); player = world.OfflinePlayer;
            player.GetComponent<PlayerInput>().enabled = false;
            needs = player.GetComponent<PlayerNeeds>(); needs.BeginRound(0);
        }
        [UnityTearDown] public IEnumerator Unload()
        {
            StoolOutput.Forced = StoolKind.Soft;
            world.StopPractice();
            yield return SceneManager.UnloadSceneAsync("Playground");
        }

        private Vector3 Ahead(float metres) => player.transform.position + player.transform.forward * metres;

        [Test] public void MessArtCatalogIsComplete()
        {
            var art = MessArt.Current;
            Assert.That(art, Is.Not.Null, "Run scripts/unity.py mess-art.");
            Assert.That(new[] { art.SoftSwirl, art.SoftSquashed, art.HardLog, art.HardPellets, art.LooseSplat, art.Vomit, art.UrinePuddle, art.ToiletSmear }, Has.None.Null);
            Assert.That(new[] { art.Stool, art.StoolDry, art.Loose, art.Urine, art.Stink, art.Sparkle, art.Splash }, Has.None.Null);
        }

        [Test] public void EachKindLandsInItsOwnForm()
        {
            int before = world.Messes.Count(m => m != null);
            StoolOutput.Floor(player, Ahead(1), StoolKind.Soft);
            var soft = world.Messes.Last();
            Assert.That(soft.Kind, Is.EqualTo(MessKind.Dropping));
            var look = soft.GetComponent<MessLook>();
            var mesh = look.Look.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(mesh == MessArt.Current.SoftSwirl || mesh == MessArt.Current.SoftSquashed, Is.True, "A soft heap.");
            Assert.IsNull(look.Odor);
            Assert.That(look.OdorWeight, Is.EqualTo(StoolRules.Odor(StoolKind.Soft)));

            StoolOutput.Floor(player, Ahead(2), StoolKind.Loose);
            var loose = world.Messes.Last();
            Assert.That(loose.Kind, Is.EqualTo(MessKind.LooseStool));
            Assert.That(loose.GetComponent<MessLook>().Look.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(MessArt.Current.LooseSplat));
            Assert.That(loose.GetComponent<MessLook>().OdorWeight, Is.LessThan(look.OdorWeight), "Soft smells strongest.");

            StoolOutput.Floor(player, Ahead(3), StoolKind.Hard);
            Assert.That(world.Messes.Count(m => m != null), Is.EqualTo(before + 2), "A hard stool is an item, not a mess entry.");
            var hard = StoolPool.Stools.Single(stool => stool.InPlay);
            Assert.IsNull(hard.GetComponentInChildren<Wisps>(true));
            Assert.That(Vector3.Distance(hard.transform.position, Ahead(3)), Is.LessThan(.1f));
            Assert.That(hard.DirtWeight, Is.EqualTo(StoolRules.DirtWeight(StoolKind.Hard)));
            Assert.That(DirtField.Sources, Has.Member(hard));
        }

        [UnityTest] public IEnumerator ManyDepositsShareTheirMaterialsWithoutOdourMeshes()
        {
            MeshRenderer Look(int index) => world.Messes[index].GetComponent<MessLook>().Look.GetComponent<MeshRenderer>();
            int Drop(ulong author, MessKind kind) => world.AddPortion(kind, Ahead(1 + author * .3f), -1, player,
                new Portion(new Author(author), kind == MessKind.LooseStool ? StoolKind.Loose : StoolKind.Soft, 6));
            int first = Drop(1, MessKind.Dropping), second = Drop(1, MessKind.Dropping), other = Drop(2, MessKind.Dropping), loose = Drop(1, MessKind.LooseStool);
            Assert.That(Look(second).sharedMaterial, Is.SameAs(Look(first).sharedMaterial), "Same player, same material: the deposits batch.");
            Assert.That(Look(other).sharedMaterial, Is.Not.SameAs(Look(first).sharedMaterial));
            Assert.That(Look(first).HasPropertyBlock(), Is.False);
            Assert.That(Look(first).shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.On));
            Assert.That(Look(loose).shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.Off), "Flat splats cast no shadow.");
            yield return null;
            foreach (int index in new[] { first, second, other, loose })
                Assert.IsNull(Look(index).GetComponentInChildren<Wisps>());

            // A pooled object reused without an owner shows the untinted art again.
            world.Messes[first].SetPortion(default, 0);
            Assert.That(Look(first).sharedMaterial, Is.SameAs(MessArt.Current.Stool));
        }

        [UnityTest] public IEnumerator ReusedStoolLooksHidePreviousWisps()
        {
            var point = Ahead(1);
            var mess = world.Messes[world.AddMess(MessKind.Puddle, point)];
            var look = mess.GetComponent<MessLook>();
            Assert.IsTrue(look.Odor.isActiveAndEnabled);
            look.Odor.Burst(12);
            foreach (var kind in new[] { MessKind.Dropping, MessKind.LooseStool, MessKind.Accident,
                                        MessKind.Backflow, MessKind.DirtyToilet })
            {
                MessLook.Apply(mess, kind, point);
                yield return null;
                Assert.IsFalse(look.Odor.isActiveAndEnabled, kind.ToString());
                Assert.IsNull(look.Look.GetComponentInChildren<Wisps>());
                MessLook.Apply(mess, MessKind.Vomit, point);
                Assert.IsTrue(look.Odor.isActiveAndEnabled);
            }
        }

        [Test] public void OutsideToiletingUsesTheDrawnKind()
        {
            StoolOutput.Forced = StoolKind.Hard;
            needs.BeginRound(0);
            Transit.Reserve(player);
            PlayerInput.ApplyResult(player, null, 1, Ahead(1), -1);
            Assert.That(world.Messes.Last().Portion.Kind, Is.EqualTo(StoolKind.Hard));
            StoolOutput.Forced = StoolKind.Loose;
            Transit.Reserve(player);
            PlayerInput.ApplyResult(player, null, 1, Ahead(2), -1);
            Assert.That(world.Messes.Last().Kind, Is.EqualTo(MessKind.LooseStool));
        }

        [UnityTest] public IEnumerator LooseStoolIsSlipperyLikeAWetZone()
        {
            var before = MovementEffectRegistry.Combine(player);
            StoolOutput.Floor(player, player.transform.position, StoolKind.Loose);
            yield return null;
            var on = MovementEffectRegistry.Combine(player);
            Assert.That(on.Acceleration, Is.EqualTo(StoolRules.LooseInertia));
            Assert.That(before.Acceleration, Is.Not.EqualTo(StoolRules.LooseInertia).Or.EqualTo(0));
            world.RemoveMess(world.Messes.Count - 1);
            yield return null;
            Assert.That(MovementEffectRegistry.Combine(player).Acceleration, Is.EqualTo(before.Acceleration), "Cleaning removes the slip.");
        }

        [UnityTest] public IEnumerator WalkingIntoAHardStoolKicksIt()
        {
            Assert.That(HardStool.Spawn(Ahead(.9f), player), Is.True);
            var stool = StoolPool.Stools.Single(s => s.InPlay);
            var start = stool.transform.position;
            bool kicked = false; stool.Kicked += _ => kicked = true;
            for (float t = 0; t < 3 && !kicked; t += Time.deltaTime)
            {
                player.Move(Vector2.up, Time.deltaTime);
                yield return null;
            }
            Assert.That(kicked, Is.True, "Walking into it kicks it.");
            Assert.That(stool.GetComponent<Rigidbody>().isKinematic, Is.False);
            Assert.That(Vector3.Dot(stool.GetComponent<Rigidbody>().linearVelocity, player.transform.forward), Is.GreaterThan(1), "Kicked forward.");
            yield return new WaitForSeconds(.25f);
            Assert.That(Vector3.ProjectOnPlane(stool.transform.position - start, Vector3.up).magnitude, Is.GreaterThan(.2f), "It flew.");
        }

        [UnityTest] public IEnumerator PickingUpCostsComposureAndItThrowsLikeAnItem()
        {
            Assert.That(HardStool.Spawn(Ahead(.5f), player), Is.True);
            var stool = StoolPool.Stools.Single(s => s.InPlay);
            float before = needs.Disgust;
            Assert.That(stool.Pickup(player), Is.True);
            yield return null;
            Assert.That(needs.Disgust - before, Is.EqualTo(StoolRules.PickupComposureCost), "Picking it up is disgusting.");
            Assert.That(Item.FindCarriedBy(player), Is.SameAs(stool));
            Assert.That(stool.Throw(player, player.transform.forward), Is.True);
            Assert.That(stool.IsPickedUp, Is.False);
            yield return null;
            Assert.That(needs.Disgust - before, Is.EqualTo(StoolRules.PickupComposureCost), "Charged once.");
        }

        [UnityTest] public IEnumerator HardStoolDroppedIntoAToiletAddsLocalBlockage()
        {
            var toilet = Object.FindObjectsByType<Toilet>(FindObjectsSortMode.None).First(t => t.ConnectedPipe != null);
            float load = toilet.Water.Load;
            Assert.That(HardStool.Spawn(Ahead(.5f), player), Is.True);
            var stool = StoolPool.Stools.Single(s => s.InPlay);
            bool flushed = false; stool.Flushed += _ => flushed = true;
            stool.ApplySharedThrow(toilet.TargetCenter + Vector3.up * .15f, Quaternion.identity, Vector3.down * .5f, true);
            for (int i = 0; i < 30 && !flushed; i++) yield return null;
            Assert.That(flushed, Is.True);
            Assert.That(stool.Stored, Is.True, "Back in the pool.");
            Assert.That(toilet.Water.Load - load, Is.EqualTo(StoolRules.PipeLoad(StoolKind.Hard)));
        }

        [Test] public void LooseStoolIntoABlockedToiletDoesNotFlood()
        {
            var toilet = Object.FindObjectsByType<Toilet>(FindObjectsSortMode.None).First(t => t.ConnectedPipe != null);
            var pipe = toilet.ConnectedPipe;
            StoolOutput.Bowl(toilet, StoolKind.Soft);
            Assert.That(toilet.IsBackflow, Is.False);
            toilet.AddBlockage(100);
            StoolOutput.Bowl(toilet, StoolKind.Loose);
            Assert.That(toilet.Blocked);
            Assert.That(toilet.IsBackflow, Is.False);
        }
    }
}
