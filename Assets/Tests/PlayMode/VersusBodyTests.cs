using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Player;

namespace NatureCalls.Tests
{
    public sealed class VersusBodyTests
    {
        private GameObject root;
        private PlayerNeeds needs;
        private TestDirt dirt;

        [SetUp] public void SetUp()
        {
            MatchContext.Reset(); MatchContext.Phase = MatchPhase.Playing;
            root = new GameObject("versus-body-test");
            root.AddComponent<CharacterController>(); root.AddComponent<Posture>(); root.AddComponent<Movement>(); needs = root.AddComponent<PlayerNeeds>(); needs.BeginRound(0);
        }
        [TearDown] public void TearDown() { if (dirt != null) DirtField.Unregister(dirt); MatchContext.Reset(); RoleRegistry.Clear(); if (root != null) Object.DestroyImmediate(root); }

        [Test] public void RestrictionBandsAreApplied()
        {
            var player = root.GetComponent<Movement>();
            for (int i = 0; i < 4000 && needs.Transit.AtOutlet < 32; i++) needs.Advance(.05f);
            Assert.That(MovementEffectRegistry.Combine(player).SpeedMultiplier, Is.EqualTo(.6f).Within(.01));
            Transit.Full(player);
            Assert.That(needs.InEndurance, Is.True);
            Assert.That(MovementEffectRegistry.Combine(player).SpeedMultiplier, Is.EqualTo(.15f).Within(.01));
        }
        [UnityTest] public IEnumerator SplashAndKnockUpdateBodyState() { needs.SetComposure(100); BodyEvents.Splash(root.GetComponent<Movement>(), BodyEvents.SplashKind.OtherMess); Assert.That(needs.Composure, Is.EqualTo(65)); needs.AddComfort(.5f); BodyEvents.Knock(root.GetComponent<Movement>()); Assert.That(needs.Comfort, Is.EqualTo(.48f).Within(.01)); yield return null; }
        [UnityTest] public IEnumerator VomitPausesNeedsAndCompletes() { dirt = new TestDirt(root.transform.position, 10); DirtField.Register(dirt); needs.SetComposure(0); yield return null; Assert.That(needs.Vomiting, Is.True); float before = needs.Urgency; yield return new WaitForSeconds(3f); Assert.That(needs.Vomiting, Is.False); Assert.That(needs.Composure, Is.EqualTo(50).Within(1)); Assert.That(needs.Urgency, Is.EqualTo(before).Within(5)); }
        [Test] public void RoleDoesNotBypassArrival()
        {
            RoleRegistry.Set(root.GetComponent<Movement>(), PlayerRole.Saboteur);
            needs.Advance(1);
            Assert.That(needs.Urgency, Is.Zero);
            Assert.That(needs.Transit.Cells, Is.Not.Zero);
        }

        private sealed class TestDirt : IDirtSource { public Vector3 DirtPosition { get; } public float DirtWeight { get; } public TestDirt(Vector3 position, float weight) { DirtPosition = position; DirtWeight = weight; } }
    }
}
