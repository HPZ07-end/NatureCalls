using System;
using NatureCalls.Facility;
using NatureCalls.Player;
using System.Collections.Generic;
using UnityEngine;

namespace NatureCalls.Input
{
    internal sealed class GaitControls
    {
        internal sealed class Hand
        {
            internal readonly float Side;
            internal Vector3 Offset;
            internal Vector3 Rest;
            internal float PressedAt;
            internal float Travel;
            internal Vector3 PressOffset;
            internal bool Pressed;
            internal bool Dragged;
            internal bool Visible;
            internal bool Initialized;
            internal IInteractable Target;
            internal IInteractable Contact;
            internal IInteractable HoldTarget;
            internal IInteractable WaterTarget;
            internal float WaterSince, WaterNext, PlungeTravel;
            internal int PlungeDirection;
            internal bool PlungeDown;
            internal Mess CleanTarget;
            internal Vector3? PourPoint;
            internal Collider Rail;
            internal Collider Grip;
            internal Vector3 GripPoint;
            internal Vector3 Point;
            internal Vector3 Velocity;
            internal Vector3 SurfacePoint;
            internal float ApproachSpeed;
            internal float LastSwing;
            internal float ContactSeconds;
            internal float FallSpeed;
            internal float InwardLimit;

            internal Hand(float side) => Side = side;
            internal void Cancel()
            {
                Pressed = Visible = Initialized = false;
                ApproachSpeed=0;
                Target = Contact = null;
                CleanTarget = null;
                PourPoint = null;
                Rail = null;
            }
        }

        internal readonly Hand Left = new(-1);
        internal readonly Hand Right = new(1);
        private readonly RaycastHit[] hits = new RaycastHit[32];
        private readonly List<IInteractable> targets = new();
        private const double MinimumCycle = .280, LandingTime = .100, TransferTime = .040;
        private const float SwingSeconds = .24f, WalkSpeed = 1.9f, WalkStartSpeed = .8f, WalkRamp = 12f;
        private int plantedFoot;
        private double stepStart, landingStart;
        private float travelled, stepSeconds, liftAtRelease, reachAtRelease, walkSpeed;
        internal bool Reversing { get; private set; }
        internal int Foot { get; private set; }
        internal int GaitSample => Foot == 0 ? 0 : Foot * (landingStart < 0 ? 1 : 2);
        internal Vector3 StepDirection { get; private set; }
        internal float FootReach { get; private set; }
        internal float FootLift { get; private set; }
        internal bool FootPlanted { get; private set; }
        private bool chord;
        private Vector2 chordTravel;
        private bool pantsMoved;

        internal void Cancel()
        {
            CancelStep();
            chord = false;
            Left.Cancel();
            Right.Cancel();
            Left.Grip = Right.Grip = null;
        }

        /// <summary>Drops the in-progress press/selection of both hands while keeping grips and offsets.</summary>
        internal void AbortPress()
        {
            foreach (var hand in new[] { Left, Right })
            {
                hand.Pressed = false;
                hand.Travel = 0;
                hand.Dragged = false;
                hand.Velocity = Vector3.zero;
                hand.FallSpeed = 0;
                hand.Target = null;
                hand.Contact = null;
                hand.CleanTarget = null;
                hand.PourPoint = null;
                hand.Rail = null;
                hand.HoldTarget = null;
                hand.WaterTarget = null;
                hand.PlungeDown = false;
                hand.PlungeTravel = 0;
            }
        }

        /// <summary>True while the mouse has stayed close to where the press started (tolerates small jitter).</summary>
        internal static bool Steady(Hand hand) => (hand.Offset - hand.PressOffset).magnitude <= .035f;

        internal bool PantsGesture(bool left, bool right, Vector2 delta, out int pantsDirection)
        {
            pantsDirection = 0;
            if (!left || !right)
            {
                // Releasing either button ends the chord. It only consumes the release when it actually
                // pulled the pants; a plain two-hand press never swallows the hands' own taps.
                bool wasPants = chord && pantsMoved;
                chord = false;
                return wasPants;
            }
            if (!chord)
            {
                chord = true;
                chordTravel = Vector2.zero;
                pantsMoved = false;
            }
            if (!pantsMoved)
            {
                chordTravel += delta;
                if (Mathf.Abs(chordTravel.y) > 55f && Mathf.Abs(chordTravel.y) > Mathf.Abs(chordTravel.x))
                {
                    pantsDirection = chordTravel.y < 0 ? 1 : -1;
                    pantsMoved = true;
                }
            }
            // Before the vertical pull is deliberate both hands keep working normally.
            return pantsMoved;
        }

        internal void CancelStep()
        {
            Foot = 0;
            walkSpeed = 0;
            landingStart = -1;
            travelled = FootReach = FootLift = 0;
            FootPlanted = false;
        }

        internal void RelaxHands(Movement player)
        {
            var appearance = player.GetComponent<PlayerAppearance>();
            foreach (var hand in new[] { Left, Right })
            {
                if (appearance == null || !appearance.TryGetArm(hand.Side < 0, out var shoulder, out float length)) continue;
                hand.Rest = hand.Offset = new Vector3(hand.Side * .035f, -length * .76f, length * .28f);
                hand.Point = shoulder + player.transform.rotation * LimitOffset(hand, hand.Rest, length);
                // Cursor focus controls interaction, not whether an already held item has a hand pose.
                hand.Initialized = true;
            }
        }

        private float strideScale = 1f;
        private bool stepReversing;

        private void BeginStep(double now, Vector3 direction, Vector3 flatForward)
        {
            Foot = plantedFoot == -1 ? 1 : -1;
            stepStart = now;
            stepReversing = Vector3.Dot(direction, flatForward) < -.001f;
            strideScale = stepReversing ? .75f : 1f;
            StepDirection = direction;
            stepSeconds = travelled = FootLift = FootReach = 0;
            FootPlanted = false;
            landingStart = -1;
        }

        // Finish the swing and let the lifted foot settle without moving the body (used on release).
        private void Settle(double now)
        {
            if (Foot == 0) return;
            if (landingStart < 0) Land(now);
            float phase = Mathf.Clamp01((float)((now - landingStart) / LandingTime));
            FootReach = Mathf.Lerp(reachAtRelease, 0, Mathf.SmoothStep(0, 1, phase));
            FootLift = (1 - phase) * liftAtRelease + 4 * phase * (1 - phase) * Mathf.Max(0, .04f - liftAtRelease);
            if (phase < 1) return;
            FootPlanted = true;
            double next = Math.Max(stepStart + MinimumCycle, landingStart + LandingTime + TransferTime);
            if (now >= next)
            {
                plantedFoot = Foot;
                Foot = 0;
            }
        }

        // WASD walks continuously in four directions relative to the body: W/S forward/back, A/D strafe.
        // The legs keep alternating through automatic swings and landings without pausing the body.
        internal Vector3 Step(Vector2 move, Vector3 forward, Vector3 right, double now, bool canStart, float seconds)
        {
            var flatForward = Vector3.ProjectOnPlane(forward, Vector3.up);
            if (flatForward.sqrMagnitude < .000001f) flatForward = Vector3.forward;
            flatForward.Normalize();
            var flatRight = Vector3.ProjectOnPlane(right, Vector3.up);
            if (flatRight.sqrMagnitude < .000001f) flatRight = Vector3.Cross(Vector3.up, flatForward);
            flatRight.Normalize();
            move = Vector2.ClampMagnitude(move, 1f);
            var desired = flatForward * move.y + flatRight * move.x;
            bool moving = desired.sqrMagnitude > .0001f;
            bool wantsMove = moving && canStart;
            bool reversing = moving && Vector3.Dot(desired, flatForward) < -.001f;

            if (!wantsMove)
            {
                walkSpeed = 0;
                Reversing = false;
                Settle(now);
                return Vector3.zero;
            }
            Reversing = reversing;
            if (walkSpeed <= 0) walkSpeed = WalkStartSpeed;
            if (Foot == 0)
            {
                BeginStep(now, desired.normalized, flatForward);
            }
            StepDirection = desired.normalized;
            if (reversing != stepReversing) { stepReversing = reversing; strideScale = reversing ? .75f : 1f; }

            // Smooth body advance: ramp .8 -> 1.9 m/s at 12 m/s^2, then hold walking speed while keys stay down.
            walkSpeed = Mathf.MoveTowards(walkSpeed, WalkSpeed * strideScale, WalkRamp * seconds);
            var displacement = StepDirection * (walkSpeed * seconds);
            travelled += displacement.magnitude;
            stepSeconds += seconds;

            if (landingStart < 0)
            {
                FootReach = Mathf.Min(.16f, travelled * .22f);
                FootLift = Mathf.Lerp(.04f, .10f, Mathf.Clamp01(stepSeconds / SwingSeconds)) * Mathf.Clamp01(stepSeconds / .06f);
                if (stepSeconds >= SwingSeconds) Land(now);
            }
            else
            {
                float phase = Mathf.Clamp01((float)((now - landingStart) / LandingTime));
                FootReach = Mathf.Lerp(reachAtRelease, 0, Mathf.SmoothStep(0, 1, phase));
                FootLift = (1 - phase) * liftAtRelease + 4 * phase * (1 - phase) * Mathf.Max(0, .04f - liftAtRelease);
                if (phase >= 1)
                {
                    FootPlanted = true;
                    double next = Math.Max(stepStart + MinimumCycle, landingStart + LandingTime + TransferTime);
                    if (now >= next)
                    {
                        plantedFoot = Foot;
                        Foot = 0;
                        BeginStep(now, desired.normalized, flatForward);
                    }
                }
            }
            return displacement;
        }

        private void Land(double now)
        {
            landingStart = now;
            liftAtRelease = FootLift;
            reachAtRelease = FootReach;
        }

        internal bool UpdateHand(Hand hand, Button button, Vector2 delta, InteractionContext context, Item held,
            bool canPickUp, out Vector3 throwVelocity)
        {
            throwVelocity = Vector3.zero;
            var player = context.Player;

            var appearance = player.GetComponent<PlayerAppearance>();
            bool left = hand.Side < 0;
            if (appearance == null || !appearance.TryGetArm(left, out var shoulder, out float armLength))
            {
                shoulder = player.ViewOrigin - Vector3.up * .25f + player.transform.right * (hand.Side * .2f);
                armLength = .64f;
            }
            hand.Rest = new Vector3(hand.Side * .035f, -armLength * .76f, armLength * .28f);
            hand.InwardLimit = Mathf.Max(0, Vector3.Dot(shoulder - player.transform.position, player.transform.right) * hand.Side - .07f);
            if (!hand.Initialized)
            {
                hand.Initialized = true;
                hand.Offset = hand.Rest;
            }
            if (button.Pressed)
            {
                hand.Pressed = hand.Visible = true;
                hand.PressedAt = Time.unscaledTime;
                hand.Travel = 0;
                hand.Dragged = false;
                hand.PressOffset = hand.Offset;
                hand.Contact = null;
                hand.HoldTarget = null;
                hand.ContactSeconds = 0;
                hand.Velocity = Vector3.zero;
                hand.FallSpeed = 0;
            }
            var previous = hand.Point;
            if (hand.Pressed)
            {
                hand.Travel += delta.magnitude;
                hand.Dragged |= hand.Travel >= 9f;
                if (hand.Dragged && hand.Grip == null)
                {
                    var metres = delta * (.003f * player.Sensitivity / .12f);
                    // The vertical axis belongs to the body. Camera pitch never turns lifting into a reach down.
                    hand.Offset += new Vector3(metres.x, metres.y, metres.y * .55f);
                    hand.Offset = LimitOffset(hand, hand.Offset, armLength);

                }
            }
            else if (hand.Target == null && hand.CleanTarget == null && !hand.PourPoint.HasValue && hand.Rail == null && hand.Grip == null)
            {
                // Released hands accelerate downward, then settle beside the body with their existing grip.
                // Integrate the whole frame, including time at terminal speed on slow frames.
                float seconds = Time.deltaTime;
                float accelerating = Mathf.Min(seconds, (2.4f - hand.FallSpeed) / 9.8f);
                float distance = (hand.FallSpeed + 4.9f * accelerating) * accelerating +
                    2.4f * (seconds - accelerating);
                hand.FallSpeed = Mathf.Min(2.4f, hand.FallSpeed + 9.8f * seconds);
                hand.Offset.y = Mathf.MoveTowards(hand.Offset.y, hand.Rest.y, distance);
                if (hand.Offset.y == hand.Rest.y) hand.FallSpeed = 0;
                hand.Offset.x = Mathf.MoveTowards(hand.Offset.x, hand.Rest.x, seconds * 1.6f);
                hand.Offset.z = Mathf.MoveTowards(hand.Offset.z, hand.Rest.z, seconds * 1.6f);
            }

            var previousTarget=hand.Target;
            UpdateReach(hand, context, held, canPickUp, shoulder, armLength);
            if(Map.MapRules.Current.Palace)
            {
                // A mouse has no pressure channel. Retain approach speed through the confirming tap.
                float dt=Mathf.Max(Time.unscaledDeltaTime,.001f);
                float speed=Mathf.Min(3.5f,(hand.Point-previous).magnitude/dt);
                if(hand.Target!=null && previousTarget!=hand.Target && previousTarget!=null)hand.ApproachSpeed=0;
                float fade=hand.Pressed && !hand.Dragged ? 1 : Mathf.Exp(-dt*9);
                hand.ApproachSpeed=Mathf.Max(speed,hand.ApproachSpeed*fade);
            }
            if (held != null && hand.Pressed && delta.y >= 9f)
            {
                var velocity = (hand.Point - previous) / Mathf.Max(Time.unscaledDeltaTime, .012f);
                if (Vector3.Dot(velocity, player.transform.forward) > 1.2f)
                {
                    hand.Velocity = Vector3.ClampMagnitude(velocity, 6f);
                    hand.LastSwing = Time.unscaledTime;
                }
            }
            else if (delta.y < -5f) hand.Velocity = Vector3.zero;
            if (!hand.Pressed || !button.Released) return false;
            hand.Pressed = false;
            if (hand.Dragged && Time.unscaledTime - hand.LastSwing <= .20f) throwVelocity = hand.Velocity;
            return !hand.Dragged && Time.unscaledTime - hand.PressedAt <= .32f;
        }

        private static Vector3 LimitOffset(Hand hand, Vector3 point, float length)
        {
            point.y = Mathf.Clamp(point.y, -length * .89f, length * .6f);
            point.z = Mathf.Clamp(point.z, .12f, length * .92f);
            // Allow reaching inwards in front of the chest, while keeping each arm on its own side.
            float inset = Mathf.InverseLerp(.16f, .43f, point.z) * Mathf.Min(hand.InwardLimit, length * .23f);
            point.x = hand.Side * Mathf.Max(hand.Side * point.x, -inset);
            return Vector3.ClampMagnitude(point, length * .97f);
        }

        private void UpdateReach(Hand hand, InteractionContext context, Item held, bool canPickUp, Vector3 shoulder, float armLength)
        {
            var player = context.Player;
            var rotation = player.transform.rotation;
            var local = LimitOffset(hand, hand.Offset, armLength);
            var ray = new Ray(shoulder, rotation * local.normalized);
            float toolReach = Mop.IsMop(held) ? 1.15f : held is Bucket ? .9f : held is Wrench or Plunger or Screwdriver ? .35f : 0;
            float reach = Mathf.Min(armLength, local.magnitude + .15f) + toolReach;
            hand.Point = shoulder + rotation * local;
            hand.CleanTarget = null;
            hand.PourPoint = null;
            if (hand.Grip != null)
            {
                var grip = hand.Grip.transform.TransformPoint(hand.GripPoint);
                var gripOffset = Quaternion.Inverse(rotation) * (grip - shoulder);
                if (Vector3.Distance(gripOffset, LimitOffset(hand, gripOffset, armLength)) <= .075f)
                {
                    hand.Point = grip;
                    return;
                }
                hand.Grip = null;
            }

            targets.Clear();
            if (hand.Visible)
            {
                foreach (var target in InteractionRegistry.All)
                    if ((target is not Item || canPickUp) && !PlayerNeedsForbids(target, player) && target.CanInteract(context))
                        targets.Add(target);
            }
            int count = Physics.SphereCastNonAlloc(ray, .085f, hits, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            IInteractable selected = null;
            Mess selectedMess = null;
            Vector3? pourPoint = null;
            Collider rail = null;
            float distance = float.PositiveInfinity;
            Vector3 point = hand.Point;
            for (int index = 0; index < count; index++)
            {
                var hit = hits[index];
                if (hit.distance >= distance || hit.transform.IsChildOf(player.transform)) continue;
                if (hit.collider.GetComponentInParent<HingedContainer>() is { IsOpen: true } cabinet && hit.collider == cabinet.Shape) continue;
                var target = FindTarget(hit.transform);
                var hitRail = held == null && hit.collider.name == "Handrail" ? hit.collider : null;
                if (hit.collider.isTrigger && target == null && hitRail == null) continue;
                distance = hit.distance;
                hand.SurfacePoint=hit.point;
                point = hit.point - ray.direction * .04f;
                selected = target;
                rail = hitRail;
                selectedMess = Mop.IsMop(held) && hit.collider.GetComponentInParent<Mess>() is { } mess && mess.CanClean(player) ? mess : null;
                pourPoint = held is Bucket && target == null && hit.normal.y >= .95f &&
                    Vector3.Distance(Vector3.ProjectOnPlane(hit.point - player.transform.position, Vector3.up), Vector3.zero) <= 1.5f ? hit.point : null;
            }
            if (Mop.IsMop(held))
            {
                // Pooled Mess deliberately has no collider; select its cleaning area without adding physics obstacles.
                foreach (var mess in UnityEngine.Object.FindObjectsByType<Mess>(FindObjectsSortMode.None))
                {
                    if (!mess.CanClean(player) && !(Mop.IsMop(held) && (mess.Dry || mess.Kind == NatureCalls.Core.MessKind.Backflow && !mess.Rinsed))) continue;
                    float along = Vector3.Dot(mess.transform.position - ray.origin, ray.direction);
                    if (along < 0 || along > reach || along > distance + .08f ||
                        Vector3.Distance(mess.transform.position, ray.GetPoint(along)) > .18f) continue;
                    distance = along;
                    point = ray.GetPoint(along);
                    selectedMess = mess;
                    selected = null;
                    rail = null;
                    pourPoint = null;
                }
            }
            if (selected != null || selectedMess != null || rail != null || distance < local.magnitude)
                hand.Point = shoulder + rotation * LimitOffset(hand, Quaternion.Inverse(rotation) * (point - shoulder), armLength);
            // Keep the previous reachable target around the edge of its collider for small mouse movements.
            if (selected == null && rail == null && canPickUp && hand.Target is Item previous && previous.CanPickup(player))
            {
                foreach (var collider in previous.GetComponentsInChildren<Collider>())
                {
                    if (!collider.enabled) continue;
                    var near = collider.ClosestPoint(ray.GetPoint(Mathf.Clamp(Vector3.Dot(collider.bounds.center - ray.origin, ray.direction), 0, reach)));
                    float along = Vector3.Dot(near - ray.origin, ray.direction);
                    if (along < 0 || along > reach || along > distance + .08f ||
                        Vector3.Distance(near, ray.GetPoint(along)) > .09f) continue;
                    selected = previous;
                    hand.SurfacePoint=near;
                    hand.Point = shoulder + rotation * LimitOffset(hand, Quaternion.Inverse(rotation) * (near - shoulder), armLength);
                    break;
                }
            }
            hand.Target = selected;
            hand.Rail = rail;
            hand.CleanTarget = selectedMess;
            hand.PourPoint = pourPoint;
        }

        private static bool PlayerNeedsForbids(IInteractable target, Movement player) =>
            player.GetComponent<PlayerNeeds>()?.Vomiting == true && target is not Door && target is not StallDoor && target is not ToiletFlushButton;

        private IInteractable FindTarget(Transform hit)
        {
            IInteractable best = null;
            foreach (var candidate in targets)
            {
                bool owns = candidate is InteractableComponent component ? component.Owns(hit) : hit.IsChildOf(candidate.Target);
                if (!owns) continue;
                if (best == null || (candidate.Target != best.Target && candidate.Target.IsChildOf(best.Target)) ||
                    ((candidate.Target == best.Target || !best.Target.IsChildOf(candidate.Target)) && candidate.Priority < best.Priority))
                    best = candidate;
            }
            return best;
        }
    }
}
