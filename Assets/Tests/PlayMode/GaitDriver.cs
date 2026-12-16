using NatureCalls.Input;
using NatureCalls.Map;
using NatureCalls.Player;
using NUnit.Framework;
using UnityEngine;

namespace NatureCalls.Tests
{
    // Feed a held W (forward) through the production WASD stride calculation at 50 Hz.
    internal sealed class GaitDriver
    {
        private readonly GaitControls controls = new();
        private int frame;
        public void Move(Movement player, Vector3 forward)
        {
            Assert.That(MapRules.Current.Gait, Is.True);
            var right = Vector3.Cross(Vector3.up, forward);
            var displacement = controls.Step(new Vector2(0, 1), forward, right, frame * .02, true, .02f);
            player.MoveStep(displacement, .02f);
            frame++;
        }
    }
}
