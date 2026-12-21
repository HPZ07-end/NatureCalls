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
        private int vacuumFrame = -1;
        internal bool UsingVacuum => vacuumFrame == Time.frameCount;
        private int thrustFrame = -1;
        internal bool Thrusting => thrustFrame == Time.frameCount;

        private sealed class BodyController
        {
            private readonly PlayerInput owner;
            internal BodyController(PlayerInput owner) => this.owner = owner;

            internal void TickFlight(Intent intent, bool accept, bool wasCaptured)
            {
                owner.RescueTarget = null;
                var flight = owner.GetComponent<SpaceHandrailFlight>();
                var delta = owner.CaptureMouse && !wasCaptured ? Vector2.zero : intent.Look;
                if (!accept) owner.CancelInput();
                owner.HoldingBowel = accept && intent.HoldBowel;
                if (owner.GetComponent<SpacePracticeNeeds>()?.Incapacitated == true)
                {
                    owner.Focus = null; owner.FocusPrompt = "";
                    owner.TickHeldInteraction(null, false, 0f);
                    if (accept) { owner.movement.Immobile = false; owner.movement.Look(delta); owner.movement.Immobile = true; }
                    return;
                }
                if (flight != null && (flight.Holding || flight.Flying))
                {
                    if (MapRules.Current.Space)
                        owner.FocusPrompt = flight.Holding ? "按住空格蓄力，松开发射 · E 松手" : "";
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
                    owner.NavigateHands(intent);
                    owner.handsController.Tick(intent, delta);
                    if (!(intent.Left.Held && intent.Right.Held)) owner.movement.Look(delta);
                    owner.RefreshFocus();
                    if (intent.Toilet && !owner.GetComponent<PlayerAppearance>().PantsReady)
                    {
                        owner.GetComponent<SpacePracticeNeeds>()?.Notify("双键下拉脱裤，再按 C 排便");
                        intent.Toilet = false;
                    }
                    if (!intent.Release && (owner.spaceThrowItem != null || intent.Interact && owner.HeldItem != null &&
                        !owner.RescueTarget && (owner.Focus == null || owner.Focus is SpaceWallRepair)))
                    {
                        owner.TickSpaceThrow(intent);
                        intent.Interact = intent.HoldInteraction = intent.Use = intent.HoldUse = false;
                    }
                    if (intent.HoldUse && owner.HeldItem is SpaceVacuum) owner.vacuumFrame = Time.frameCount;
                    if (owner.SpacePractice != null)
                    {
                        if (intent.Toilet) owner.SpacePractice.Relieve();
                        if (intent.SpaceUrinate) owner.SpacePractice.Urinate();
                        owner.interactionController.Tick(intent);
                    }
                    else
                    {
                        if (intent.Toilet || intent.SpaceUrinate)
                        {
                            var sync = owner.GetComponent<NeedsSync>();
                            if (intent.Toilet) sync.RequestSpaceRelief(false);
                            if (intent.SpaceUrinate) sync.RequestSpaceRelief(true);
                        }
                        var tools = owner.GetComponent<ItemSync>();
                        var wall = owner.Focus as SpaceWallRepair;
                        tools.RequestSpaceRepair(wall, intent.Use, intent.HoldUse);
                        if (intent.Interact && !wall) owner.TryInteract();
                        if (owner.Rescue != null) return;
                        if (intent.HoldUse && owner.HeldItem is SpaceVacuum) tools.UseSpaceVacuum();
                        else if (intent.Use && !wall && owner.Unwiped && owner.HeldItem == null) owner.TryWipe(null);
                    }
                    if (intent.Interact && owner.GetComponent<SpaceHandrailFlight>()?.Holding == true) return;
                }
                if (owner.Phase == Stage.Cleaning) owner.ContinueCleaning(accept && intent.HoldUse, Time.deltaTime);
                float vertical = (intent.Ascend ? 1f : 0f) - (intent.Descend ? 1f : 0f);
                var before = owner.movement.transform.position;
                owner.movement.MoveZeroGravity(accept ? intent.Move : Vector2.zero, accept ? vertical : 0f, Time.deltaTime);
                if (accept && (intent.Move.sqrMagnitude > .001f || vertical != 0) &&
                    (owner.movement.transform.position - before).sqrMagnitude > .00000001f)
                    owner.thrustFrame = Time.frameCount;
            }

            internal bool Tick(Intent intent, Vector2 delta)
            {
                bool crouch = intent.Crouch;
                if (!owner.IsToileting && owner.controls.Foot == 0) owner.movement.SetCrouching(crouch);
                owner.UpdateToiletCollision();
                bool groundMap = MapRules.Current.Palace || MapRules.Current.Prison;
                if (groundMap && intent.Jump && !owner.IsToileting && !owner.movement.IsTraversing &&
                    !owner.movement.Airborne && !(MapRules.Current.Prison && Prison.Current.Driving(owner.movement)))
                    owner.movement.Jump();
                bool canStayStepping = !owner.movement.IsTraversing && !owner.movement.Immobile && (groundMap || !owner.movement.Airborne) &&
                    (owner.posture.State == PostureState.Standing || owner.posture.IsCrawling || owner.posture.IsSquatting && owner.movement.Seat==null || owner.IsToileting);
                if (!canStayStepping) owner.controls.CancelStep();
                owner.HoldingBowel = intent.HoldBowel && !owner.IsToileting;
                bool usingHands = intent.Pointer && intent.Left.Held && intent.Right.Held;
                owner.Focus = null;
                owner.FocusPrompt = "";
                if (!usingHands)
                {
                    if (owner.IsToileting && !owner.posture.IsResting) { owner.movement.transform.Rotate(Vector3.up, delta.x * owner.movement.Sensitivity, Space.World); owner.movement.SetPitch(owner.movement.Pitch - delta.y * owner.movement.Sensitivity); }
                    else owner.movement.Look(delta);
                }
                if (intent.Toilet && !(MapRules.Current.Prison && Prison.Current.Driving(owner.movement))) owner.TryToilet();
                var displacement = owner.controls.Step(intent.Move, owner.movement.transform.forward, owner.movement.transform.right, Time.timeAsDouble, canStayStepping, Time.deltaTime);
                if (owner.IsToileting)
                {
                    if (!owner.posture.IsResting)
                        owner.Shuffle(new Vector2(Vector3.Dot(displacement, owner.movement.transform.right),
                            Vector3.Dot(displacement, owner.movement.transform.forward)), 1);
                    if (Map.MapRules.Current.Full) owner.TickFullToileting(Time.deltaTime);
                    else owner.TickLanding(Time.deltaTime);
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
