using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using NatureCalls.Core;
using NatureCalls.Player;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Network;

namespace NatureCalls.Input
{
    public sealed partial class PlayerInput
    {
        private sealed class WaterController
        {
            private readonly PlayerInput owner;
            internal WaterController(PlayerInput owner) => this.owner = owner;

            internal bool Handle(GaitControls.Hand hand, Vector2 delta, InteractionContext context)
            {
                var target = hand.Target;
                if (hand.WaterTarget != null)
                {
                    var heldTarget = hand.WaterTarget;
                    if (target != heldTarget || !GaitControls.Steady(hand) || !WaterAction.CanHold(heldTarget, context))
                    { if (owner.Online) owner.facilities.GetComponent<WaterSync>().RequestWater(heldTarget, 2); hand.WaterTarget = null; return true; }
                    if (!hand.Pressed)
                    {
                        if(Map.MapRules.Current.Palace && heldTarget is ToiletFlushButton key)
                            key.LastTouch=PalaceTouch.Measure(key,hand.SurfacePoint,hand.ApproachSpeed,Time.time-hand.WaterSince);
                        if (owner.Online) owner.facilities.GetComponent<WaterSync>().RequestWater(heldTarget, 0);
                        else if (heldTarget is ToiletFlushButton flush) flush.Toilet.Flush(Time.time - hand.WaterSince);
                        hand.WaterTarget = null; return true;
                    }
                    if (owner.Online) { if (Time.time >= hand.WaterNext) { owner.facilities.GetComponent<WaterSync>().RequestWater(heldTarget, 1); hand.WaterNext = Time.time + .1f; } }
                    else WaterAction.Advance(heldTarget, context, Time.deltaTime);
                    return true;
                }
                if (hand.Pressed && GaitControls.Steady(hand) && WaterAction.CanHold(target, context))
                {
                    hand.WaterTarget = target; hand.WaterSince = Time.time; hand.WaterNext = Time.time + .1f;
                    if (owner.Online) owner.facilities.GetComponent<WaterSync>().RequestWater(target, 1);
                    return true;
                }
                if (target is Toilet toilet && owner.HeldItem is Plunger && toilet.Blocked)
                {
                    if (hand.Pressed && Mathf.Abs(delta.y) > .01f)
                    {
                        int sign = delta.y > 0 ? 1 : -1;
                        if (hand.PlungeDirection != sign) { hand.PlungeDirection = sign; hand.PlungeTravel = 0; }
                        hand.PlungeTravel += Mathf.Abs(delta.y);
                        if (hand.PlungeTravel >= 30)
                        {
                            if (sign < 0) hand.PlungeDown = true;
                            else if (hand.PlungeDown) { if (owner.Online) owner.facilities.GetComponent<WaterSync>().RequestWater(toilet, 3); else toilet.Plunge(owner.movement); hand.PlungeDown = false; }
                            hand.PlungeTravel = 0;
                        }
                    }
                    return true;
                }
                return false;
            }
            private IInteractable filling;
            private float nextReport;
            internal bool FillBucket(bool held)
            {
                var target = owner.Focus;
                var context = owner.Context();
                bool fill = held && owner.HeldItem is Bucket && (target is Sink || target is Toilet) &&
                    WaterAction.CanHold(target, context);
                if (filling != null && (!fill || filling != target)) Cancel();
                if (!fill) return false;
                if (!owner.Online) WaterAction.Advance(target, context, Time.deltaTime);
                else if (filling == null || Time.time >= nextReport)
                {
                    owner.facilities.GetComponent<WaterSync>().RequestWater(target, 1);
                    nextReport = Time.time + .1f;
                }
                filling = target;
                return true;
            }

            internal void Cancel()
            {
                if (owner.Online && (filling != null || owner.controls.Left.WaterTarget != null || owner.controls.Right.WaterTarget != null)) owner.facilities.GetComponent<WaterSync>().RequestWater(null, 2);
                filling = null;
                owner.controls.Left.WaterTarget = owner.controls.Right.WaterTarget = null;
            }
        }
    }
}
