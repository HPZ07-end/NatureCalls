using NatureCalls.Facility;
using UnityEngine;
namespace NatureCalls.Input
{
    public sealed partial class PlayerInput
    {
        private bool HandlePalaceWater(PalaceControls.Hand hand, Vector2 delta, InteractionContext context)
        {
            var target = hand.Target;
            if (hand.WaterTarget != null)
            {
                var heldTarget = hand.WaterTarget;
                if (target != heldTarget || hand.Dragged || !PalaceWaterAction.CanHold(heldTarget, context))
                { if (Online) facilities.RequestPalaceWater(heldTarget, 2); hand.WaterTarget = null; return true; }
                if (!hand.Pressed)
                {
                    if (Online) facilities.RequestPalaceWater(heldTarget, 0);
                    else if (heldTarget is ToiletFlushButton flush) flush.Toilet.PalaceFlush(Time.time - hand.WaterSince);
                    hand.WaterTarget = null; return true;
                }
                if (Online) { if (Time.time >= hand.WaterNext) { facilities.RequestPalaceWater(heldTarget, 1); hand.WaterNext = Time.time + .1f; } }
                else PalaceWaterAction.Advance(heldTarget, context, Time.deltaTime);
                return true;
            }
            if (hand.Pressed && !hand.Dragged && PalaceWaterAction.CanHold(target, context))
            {
                hand.WaterTarget = target; hand.WaterSince = Time.time; hand.WaterNext = Time.time + .1f;
                if (Online) facilities.RequestPalaceWater(target, 1);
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
                        else if (hand.PlungeDown) { if (Online) facilities.RequestPalaceWater(toilet, 3); else toilet.Plunge(movement); hand.PlungeDown = false; }
                        hand.PlungeTravel = 0;
                    }
                }
                return true;
            }
            return false;
        }
        private void CancelPalaceWater()
        {
            if (Online && (palace.Left.WaterTarget != null || palace.Right.WaterTarget != null)) facilities.RequestPalaceWater(null, 2);
            palace.Left.WaterTarget = palace.Right.WaterTarget = null;
        }
    }
}
