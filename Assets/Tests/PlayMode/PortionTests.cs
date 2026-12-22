using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using PlayerInput = NatureCalls.Input.PlayerInput;

namespace NatureCalls.Tests
{
    public sealed class PortionTests
    {
        private Playground world;
        private Scene scene;
        [UnitySetUp]
        public IEnumerator Load()
        {
            Match.End();
            yield return SceneManager.LoadSceneAsync("Assets/Scenes/Playground.unity", LoadSceneMode.Additive);
            yield return null;
            scene = SceneManager.GetSceneAt(SceneManager.sceneCount - 1);
            world = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Playground>()).Single();
        }

        [UnityTearDown]
        public IEnumerator Stop()
        {
            if (world) world.StopPractice();
            Match.End();
            if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest]
        public IEnumerator OldestReturnsAndAnotherPlayerCanClearTheRoute()
        {
            var player = world.OfflinePlayer;
            var cleaner = StoolOutput.AuthorOf(player);
            var other = new Author(cleaner.Id + 1);
            var toilet = Object.FindFirstObjectByType<Toilet>();
            toilet.AddBowlStool(new Portion(other, StoolKind.Loose, 9));
            toilet.AddBowlStool(new Portion(cleaner, StoolKind.Soft, 15));
            toilet.Flush();
            var mess = world.Messes.Single(x => x && x.Portion.Present);
            Assert.That(mess.Portion.Author, Is.EqualTo(other));
            Assert.That(toilet.Clogged, Is.False);
            Assert.That(mess.Excludes(cleaner, mess.transform.position), Is.True);
            Assert.That(mess.Excludes(other, mess.transform.position), Is.False);
            var edge = mess.transform.position + Vector3.right * mess.Radius * 1.95f;
            Assert.IsTrue(mess.Slows(cleaner, edge));
            Assert.IsFalse(mess.Slows(other, edge));
            Assert.IsFalse(mess.Slows(cleaner, edge + Vector3.up * 3));
            Assert.IsFalse(mess.Slows(cleaner, mess.transform.position + Vector3.right * mess.Radius * 2.05f));
            var ring = mess.transform.Find("Stool radius");
            Assert.IsTrue(ring && ring.GetComponent<MeshRenderer>().enabled);
            Assert.That(ring.lossyScale.x, Is.EqualTo(mess.Radius * 2).Within(.001f));
            var rows = new List<Standing> { new() { Author = other, Slot = 1 }, new() { Author = cleaner } };
            Standings.Calculate(world.Messes, rows);
            Assert.That(rows[0].Author, Is.EqualTo(cleaner));
            Assert.That(rows[1].Tiles, Is.Positive);
            var mop = new GameObject("Mop").AddComponent<Mop>();
            mop.Take(player);
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            var needs = player.GetComponent<PlayerNeeds>();
            player.transform.position = edge;
            float slowed = needs.GetModifier(player).SpeedMultiplier;
            player.transform.position = edge + Vector3.right;
            Assert.That(slowed, Is.EqualTo(.55f * needs.GetModifier(player).SpeedMultiplier).Within(.001f));
            var colors = new MaterialPropertyBlock();
            ring.GetComponent<MeshRenderer>().GetPropertyBlock(colors);
            Assert.AreEqual(LobbyPalette.ForAuthor(other), colors.GetColor("_BaseColor"));
            player.transform.position = mess.transform.position - player.transform.forward * .7f;
            controller.enabled = true;
            int rewards = 0;
            world.Cleaned += e =>
            {
                Assert.That(e.Cleaner, Is.EqualTo(cleaner));
                Assert.That(e.Portion.Author, Is.EqualTo(other));
                rewards++;
            };
            var input = player.GetComponent<PlayerInput>();
            Assert.That(input.BeginCleaning(mess), Is.True);
            int index = mess.Index;
            input.ContinueCleaning(true, 10);
            Assert.That(world.Messes[index], Is.Null);
            Assert.IsFalse(ring.gameObject.activeInHierarchy);
            Assert.That(world.Clean(index, player), Is.False);
            Assert.That(rewards, Is.EqualTo(1));
            Assert.That(toilet.IsBackflow, Is.False);
            Standings.Calculate(world.Messes, rows);
            Assert.That(rows.All(row => row.Tiles == 0));
            Object.Destroy(mop.gameObject);
            yield return null;
        }

        [Test]
        public void MovingReleaseDividesOnePortionWithoutDuplicatingMass()
        {
            var player = world.OfflinePlayer;
            Transit.Full(player);
            Transit.Reserve(player);
            var needs = player.GetComponent<PlayerNeeds>();
            player.GetComponent<CharacterController>().enabled = false;
            for (int i = 0; i < 12; i++)
            {
                player.transform.position += Vector3.right * .25f;
                needs.Advance(.05f);
            }
            PlayerInput.ApplyResult(player, null, 0, player.transform.position, -1);
            var parts = world.Messes.Where(x => x && x.Portion.Present).ToArray();
            Assert.That(parts.Length, Is.InRange(2, 8));
            Assert.That(parts.Sum(x => x.Portion.Amount), Is.EqualTo(Bowel.Capacity));
            Assert.That(parts.All(x => x.Portion.Author.Equals(StoolOutput.AuthorOf(player))));
            Assert.That(parts.Last().transform.position.x - parts.First().transform.position.x, Is.GreaterThan(2));
        }

        [UnityTest]
        public IEnumerator ThreeDepositsClogAndDryResidueCannotBeCleaned()
        {
            var player = world.OfflinePlayer;
            var toilet = Object.FindFirstObjectByType<Toilet>();
            for (ulong i = 0; i < 3; i++) toilet.AddBowlStool(new Portion(new Author(i), StoolKind.Soft, 5));
            Assert.That(toilet.ReadShared(1).Owner, Is.EqualTo(0x030201UL));
            toilet.Flush();
            Assert.That(toilet.ReadShared(1).Owner, Is.Zero);
            Assert.That(toilet.Clogged);
            var returned = world.Messes.Where(x => x && x.Portion.Present).ToArray();
            Assert.That(returned.Length, Is.EqualTo(2));
            Assert.That(returned[0].Portion.Author.Id, Is.Zero);
            Assert.That(returned[1].Portion.Author.Id, Is.EqualTo(1));
            Color Tint(Mess mess)
            {
                var block = new MaterialPropertyBlock();
                mess.GetComponent<MessLook>().Look.GetComponent<MeshRenderer>().GetPropertyBlock(block);
                return block.GetColor("_BaseColor");
            }
            Assert.That(Tint(returned[0]), Is.Not.EqualTo(Tint(returned[1])));
            var plunger = new GameObject("Plunger").AddComponent<Plunger>();
            plunger.Take(player);
            player.GetComponent<CharacterController>().enabled = false;
            player.transform.position = toilet.transform.position + Vector3.back * .5f;
            player.LookAt(toilet.TargetCenter);
            Assert.That(toilet.Perform(new InteractionContext(player, 0, false, null)), Is.True);
            Assert.That(toilet.Clogged, Is.False);
            Assert.That(toilet.IsBackflow, Is.True);
            Object.Destroy(plunger.gameObject);
            world.RemoveMess(returned[0].Index);
            Assert.That(toilet.IsBackflow, Is.True);
            returned[1].SetPortion(returned[1].Portion, Mess.Now - Portion.DrySeconds);
            Assert.That(returned[1].Dry);
            Assert.That(returned[1].CanClean(player), Is.False);
            Assert.That(world.Clean(returned[1].Index, player), Is.False);
            yield return null;
        }
    }
}
