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
        private sealed class BodyController
        {
            private readonly PlayerInput owner;
            internal BodyController(PlayerInput owner) => this.owner = owner;

            internal void TickFlight(Intent intent, bool accept, bool wasCaptured)
            {
                var flight = owner.GetComponent<SpaceHandrailFlight>();
                var delta = owner.CaptureMouse && !wasCaptured ? Vector2.zero : intent.Look;
                if (!accept) owner.CancelInput();
                if (owner.SpacePractice.Incapacitated)
                {
                    owner.Focus = null; owner.FocusPrompt = "";
                    owner.TickHeldInteraction(null, false, 0f);
                    if (accept) { owner.movement.Immobile = false; owner.movement.Look(delta); owner.movement.Immobile = true; }
                    return;
                }
                if (flight != null && (flight.Holding || flight.Flying))
                {
                    if (accept && flight.Holding)
                    {
                        owner.movement.Look(delta);
                        if (intent.Interact) flight.Cancel();
                        else if (intent.Ascend) flight.ChargeFor(Time.deltaTime);
                        else if (intent.ReleaseThrust) flight.Launch();
                    }
                    if (flight.Flying) flight.Advance(Time.deltaTime);
                    return;
                }
                if (accept)
                {
                    owner.movement.Look(delta);
                    owner.RefreshFocus();
                    if (intent.Toilet) owner.SpacePractice.Relieve(false);
                    if (intent.Urinate) owner.SpacePractice.Relieve(true);
                    owner.interactionController.Tick(intent);
                    if (intent.Interact && owner.GetComponent<SpaceHandrailFlight>()?.Holding == true) return;
                }
                if (owner.Phase == Stage.Cleaning) owner.ContinueCleaning(accept && intent.HoldUse, Time.deltaTime);
                float vertical = (intent.Ascend ? 1f : 0f) - (intent.Descend ? 1f : 0f);
                owner.movement.MoveZeroGravity(accept ? intent.Move : Vector2.zero, accept ? vertical : 0f, Time.deltaTime);
            }

            internal bool Tick(Intent intent, Vector2 delta)
            {
                bool crouch = intent.Crouch;
                if (!owner.IsToileting && owner.controls.Foot == 0) owner.movement.SetCrouching(crouch);
                owner.UpdateToiletCollision();
                bool canStayStepping = !owner.movement.IsTraversing && !owner.movement.Immobile && !owner.movement.Airborne &&
                    (owner.posture.State == PostureState.Standing || owner.posture.IsCrawling || owner.posture.IsSquatting && owner.movement.Seat==null || owner.IsToileting);
                if (!canStayStepping) owner.controls.CancelStep();
                owner.HoldingUrine = intent.HoldUrine && !(owner.IsToileting && owner.urineMode);
                owner.HoldingBowel = intent.HoldBowel && !(owner.IsToileting && !owner.urineMode);
                owner.SetHolding((byte)((owner.HoldingUrine ? 1 : 0) | (owner.HoldingBowel ? 2 : 0)));
                bool usingHands = intent.Pointer && (intent.Left.Held || intent.Right.Held ||
                    intent.Left.Released || intent.Right.Released);
                owner.Focus = null;
                owner.FocusPrompt = "";
                if (!usingHands)
                {
                    if (owner.IsToileting && !owner.posture.IsResting) { owner.movement.transform.Rotate(Vector3.up, delta.x * owner.movement.Sensitivity, Space.World); owner.movement.SetPitch(owner.movement.Pitch - delta.y * owner.movement.Sensitivity); }
                    else owner.movement.Look(delta);
                }
                if (intent.Toilet && !(MapRules.Current.Prison && Prison.Current.Driving(owner.movement))) owner.TryToilet();
                if (intent.Urinate && !(MapRules.Current.Prison && Prison.Current.Driving(owner.movement))) owner.TryUrinate();
                var displacement = owner.controls.Step(intent.Move, owner.movement.transform.forward, owner.movement.transform.right, Time.timeAsDouble, canStayStepping, Time.deltaTime);
                if (owner.IsToileting)
                {
                    if (!owner.posture.IsResting)
                        owner.Shuffle(new Vector2(Vector3.Dot(displacement, owner.movement.transform.right),
                            Vector3.Dot(displacement, owner.movement.transform.forward)), 1);
                    if (Map.MapRules.Current.Full && owner.urinal == null) owner.TickFullToileting(Time.deltaTime);
                    else owner.TickAim(Time.deltaTime, Vector2.zero);
                }
                else owner.movement.MoveStep(displacement, Time.deltaTime);
                owner.gait.PlayStepSound(owner.controls.GaitSample);
                bool releasedFeet = intent.Move.sqrMagnitude < .0001f;
                if (owner.Online) owner.facilities.GetComponent<GaitSync>().ReportGait(owner.controls.GaitSample, owner.gait.Eligible, releasedFeet);
                else owner.gait.Tick(owner.controls.GaitSample, owner.gait.Eligible, releasedFeet, Time.deltaTime);
                if (owner.gait.Falling) { owner.CancelInput(); return false; }
                return true;
            }
        }
    }
}
