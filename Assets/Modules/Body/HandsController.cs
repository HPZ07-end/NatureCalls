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
        private sealed class HandsController
        {
            private readonly PlayerInput owner;
            internal HandsController(PlayerInput owner) => this.owner = owner;

            internal void Tick(Intent intent, Vector2 delta)
            {
                bool handsBusy = owner.autoWipeLatched || owner.Phase == Stage.Cleaning ||
                    owner.controls.Left.WaterTarget != null || owner.controls.Right.WaterTarget != null;
                if (Map.MapRules.Current.Clothing && !handsBusy &&
                    owner.controls.PantsGesture(intent.Left.Held, intent.Right.Held, delta, out int pantsDirection))
                {
                    owner.CancelCleaning();
                    owner.waterController.Cancel();
                    owner.CancelWipe();
                    owner.controls.AbortPress();
                    if (pantsDirection != 0 && !owner.IsToileting)
                    {
                        bool lowered = pantsDirection > 0;
                        if(!lowered && owner.GetComponent<FurniturePose>()?.Toilet!=null)return;
                        owner.GetComponent<PlayerAppearance>()?.SetPants(lowered);
                        owner.GetComponent<AvatarAppearance>()?.PublishPants(lowered);
                    }
                    return;
                }
                var held = owner.HeldItem;
                if(owner.autoWipePaper!=null && held!=owner.autoWipePaper)owner.CancelWipe();
                if (held != null && held != owner.trialItem)
                {
                    owner.trialItem = held;
                    owner.carryingHand = owner.controls.Right;
                }
                UpdateHand(intent, owner.controls.Left, intent.Left, delta, held);
                UpdateHand(intent, owner.controls.Right, intent.Right, delta, owner.HeldItem);
            }

            private void UpdateHand(Intent intent, GaitControls.Hand hand, Button button, Vector2 delta, Item held)
            {
                var heldHere = hand == owner.carryingHand ? held : null;
                bool active = owner.needs == null || !owner.needs.Vomiting;
                var context = owner.Context();
                bool tap = owner.controls.UpdateHand(hand, button, delta, context, heldHere,
                    active && held == null && Time.unscaledTime >= owner.pickupPendingUntil, out var throwVelocity);
                // The roll mounted behind the seat cannot intersect a forward hand cast.
                // Keep direct targets first and leave the other hand free to stand.
                if (MapRules.Current.Prison && hand == owner.controls.Right && active && held == null &&
                    owner.Unwiped && !owner.IsToileting && hand.Target == null && hand.Rail == null &&
                    hand.Grip == null && Time.unscaledTime >= owner.pickupPendingUntil &&
                    owner.GetComponent<FurniturePose>() is { Settled: true, Toilet: { } seat } &&
                    seat.GetComponentInChildren<PaperRoll>() is { } roll && roll.CanInteract(context))
                    hand.Target = roll;
                if(Map.MapRules.Current.InteractionChoices && hand.Target is PipeControl)
                {
                    var choices=owner.GetComponent<NatureCalls.UI.InteractionChoices>()??owner.gameObject.AddComponent<NatureCalls.UI.InteractionChoices>();
                    hand.Target=choices.Resolve(hand.Target,context,intent.Scroll);
                }
                if(Map.MapRules.Current.Full && heldHere is PaperRoll paper && owner.HandlePaper(hand,button,paper))return;
                if (owner.waterController.Handle(hand, delta, context)) return;
                if (heldHere != null)
                {
                    if (!active) { owner.CancelCleaning(); return; }
                    if (heldHere is Mop)
                    {
                        bool cleanHeld = hand.Pressed && GaitControls.Steady(hand) && hand.CleanTarget != null && hand.CleanTarget.CanClean(owner.movement);
                        if (owner.Phase == Stage.Cleaning && (owner.cleaning != hand.CleanTarget || !cleanHeld)) owner.CancelCleaning();
                        if (cleanHeld && owner.Phase != Stage.Cleaning) { owner.BeginCleaning(hand.CleanTarget); owner.PlayFacilityReach(); }
                        owner.ContinueCleaning(cleanHeld, Time.deltaTime);
                        if (hand.CleanTarget != null || owner.Phase == Stage.Cleaning) return;
                    }
                    if (throwVelocity == Vector3.zero && hand.Target != null)
                    {
                        PerformTarget(hand, context, tap);
                        return;
                    }
                    if (tap && heldHere is Bucket { HasWater: true } bucket && hand.PourPoint.HasValue)
                    {
                        bool poured = owner.Online ? owner.facilities.GetComponent<WaterSync>().RequestPourBucket(bucket, hand.PourPoint.Value) : bucket.PourAt(owner.movement, hand.PourPoint.Value);
                        if (poured) owner.PlayFacilityReach();
                        return;
                    }
                    if (hand.Contact == heldHere || (!tap && throwVelocity == Vector3.zero)) return;
                    bool loose = Map.MapRules.Current.Palace && heldHere is PlaceableItem { FloorOnly: false };
                    if (!loose && heldHere is IPlaceableItem placeable && (throwVelocity == Vector3.zero || heldHere is PlaceableItem { FloorOnly: true } || heldHere is StepStool))
                    {
                        if (owner.Online) owner.facilities.GetComponent<ItemSync>().RequestPlaceItem(heldHere);
                        else placeable.Place(owner.movement);
                    }
                    else if (owner.Online) owner.facilities.GetComponent<ItemSync>().RequestDrop(heldHere, hand.Point, throwVelocity);
                    else heldHere.Drop(owner.movement, hand.Point, throwVelocity);
                    return;
                }
                if (hand.Grip != null) { if (tap) hand.Grip = null; return; }
                if (tap && hand.Rail != null)
                {
                    hand.Grip = hand.Rail;
                    hand.GripPoint = hand.Grip.transform.InverseTransformPoint(hand.Point);
                    hand.Rail = null;
                    hand.Target = null;
                    return;
                }

                if (hand.Target == null && tap && owner.posture.IsResting)
                {
                    var pose=owner.GetComponent<FurniturePose>();
                    if(pose?.Toilet is {} toiletSeat)
                    {
                        if(!owner.IsToileting){if(owner.Online)owner.facilities.GetComponent<ToiletingSync>().RequestSit(toiletSeat,true);else toiletSeat.Stand(owner.movement);}
                        return;
                    }
                    hand.Target=pose?.Seat;
                }
                PerformTarget(hand, context, tap);
            }

            private void PerformTarget(GaitControls.Hand hand, InteractionContext context, bool tap)
            {
                var target = hand.Target;
                if (target == null || hand.Contact != null) { hand.ContactSeconds = 0; return; }
                bool touching = hand.Pressed && GaitControls.Steady(hand);
                bool activate = tap;
                if (target is IHoldInteractable hold && !(Map.MapRules.Current.Gait && target is Toilet && owner.HeldItem is Bucket))
                {
                    if (hand.HoldTarget != target) { hand.HoldTarget = target; hand.ContactSeconds = 0; }
                    hand.ContactSeconds = touching ? hand.ContactSeconds + Time.deltaTime : 0;
                    activate = hand.ContactSeconds >= hold.HoldSeconds;
                }
                var heldBefore = owner.HeldItem;
                if (!activate) return;
                var touch=MapRules.Current.Palace ? PalaceTouch.Measure(target,hand.SurfacePoint,hand.ApproachSpeed,
                    Time.unscaledTime-hand.PressedAt) : default;
                if (!target.Perform(context)) return;
                if (target is InteractableComponent component) component.LastTouch=touch;
                hand.Contact = target;
                owner.PlayFacilityReach();
                var item = target as Item ?? (heldBefore == null ? owner.HeldItem : null);
                if (item == null) return;
                owner.carryingHand = hand;
                owner.trialItem = item;
                owner.pickupPendingUntil = Time.unscaledTime + .2f;
                hand.Target = null;
            }
        }
    }
}
