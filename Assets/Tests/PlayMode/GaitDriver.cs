using NatureCalls.Input;
using NatureCalls.Map;
using NatureCalls.Player;
using NUnit.Framework;
using UnityEngine;

namespace NatureCalls.Tests
{
    // Feed alternating 320 ms foot presses at a deterministic 50 Hz through the production stride calculation.
    internal sealed class GaitDriver
    {
        private readonly GaitControls controls = new();
        private int frame;
        public void Move(Movement player, Vector3 forward)
        {
            Assert.That(MapRules.Current.Gait, Is.True);
            int phase = frame % 25;
            var foot = new Button(phase < 16, phase == 0, phase == 16);
            var intent = frame % 50 < 25 ? new Intent { LeftFoot = foot } : new Intent { RightFoot = foot };
            var displacement = controls.Step(intent, forward, frame * .02, true, .02f);
            player.MoveStep(displacement, .02f);
            frame++;
        }
    }
}
