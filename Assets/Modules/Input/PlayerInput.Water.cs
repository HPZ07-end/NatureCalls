using NatureCalls.Network;
using NatureCalls.Facility;
using UnityEngine;
namespace NatureCalls.Input
{
    public sealed partial class PlayerInput
    {
        private bool HandleWater(GaitControls.Hand hand, Vector2 delta, InteractionContext context)
        {
            var target = hand.Target;
            if (hand.WaterTarget != null)
            {
                var heldTarget = hand.WaterTarget;
                if (target != heldTarget || hand.Dragged || !WaterAction.CanHold(heldTarget, context))
                { if (Online) facilities.GetComponent<WaterSync>().RequestWater(heldTarget, 2); hand.WaterTarget = null; return true; }
                if (!hand.Pressed)
                {
                    if (Online) facilities.GetComponent<WaterSync>().RequestWater(heldTarget, 0);
                    else if (heldTarget is ToiletFlushButton flush) flush.Toilet.Flush(Time.time - hand.WaterSince);
                    hand.WaterTarget = null; return true;
                }
                if (Online) { if (Time.time >= hand.WaterNext) { facilities.GetComponent<WaterSync>().RequestWater(heldTarget, 1); hand.WaterNext = Time.time + .1f; } }
                else WaterAction.Advance(heldTarget, context, Time.deltaTime);
                return true;
            }
            if (hand.Pressed && !hand.Dragged && WaterAction.CanHold(target, context))
            {
                hand.WaterTarget = target; hand.WaterSince = Time.time; hand.WaterNext = Time.time + .1f;
                if (Online) facilities.GetComponent<WaterSync>().RequestWater(target, 1);
                return true;
            }
            if (target is Toilet toilet && HeldItem is Plunger && toilet.Water.Blocked)
            {
                if (hand.Pressed && Mathf.Abs(delta.y) > .01f)
                {
                    int sign = delta.y > 0 ? 1 : -1;
                    if (hand.PlungeDirection != sign) { hand.PlungeDirection = sign; hand.PlungeTravel = 0; }
                    hand.PlungeTravel += Mathf.Abs(delta.y);
                    if (hand.PlungeTravel >= 30)
                    {
                        if (sign < 0) hand.PlungeDown = true;
                        else if (hand.PlungeDown) { if (Online) facilities.GetComponent<WaterSync>().RequestWater(toilet, 3); else toilet.Plunge(movement); hand.PlungeDown = false; }
                        hand.PlungeTravel = 0;
                    }
                }
                return true;
            }
            return false;
        }
        private void CancelWater()
        {
            if (Online && (controls.Left.WaterTarget != null || controls.Right.WaterTarget != null)) facilities.GetComponent<WaterSync>().RequestWater(null, 2);
            controls.Left.WaterTarget = controls.Right.WaterTarget = null;
        }
    }
}
