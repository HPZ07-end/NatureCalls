using System;
using NatureCalls.Facility;
using NatureCalls.Player;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem;

namespace NatureCalls.Input
{
    internal sealed class PalaceControls
    {
        internal sealed class Hand
        {
            internal readonly float Side;
            internal Vector3 Offset;
            internal Vector3 Rest;
            internal float PressedAt;
            internal float Travel;
            internal bool Pressed;
            internal bool Dragged;
            internal bool Wiped;
            internal float WipeTravel;
            internal bool Visible;
            internal bool Initialized;
            internal IInteractable Target;
            internal IInteractable Contact;
            internal IInteractable HoldTarget;
            internal Collider Rail;
            internal Collider Grip;
            internal Vector3 GripPoint;
            internal Vector3 Point;
            internal Vector3 Velocity;
            internal float LastSwing;
            internal float ContactSeconds;
            internal float FallSpeed;
            internal float InwardLimit;

            internal Hand(float side) => Side = side;
            internal void Cancel()
            {
                Pressed = Visible = Initialized = false;
                Target = Contact = null;
                Rail = null;
            }
        }

        internal readonly Hand Left = new(-1);
        internal readonly Hand Right = new(1);
        private readonly RaycastHit[] hits = new RaycastHit[32];
        private readonly List<IInteractable> targets = new();
        private const double MinimumCycle = .280, LandingTime = .120, TransferTime = .040, BufferTime = .120;
        private int plantedFoot;
        private int queuedFoot;
        private double queuedPress, queuedRelease;
        private double stepStart, stepPress, landingStart;
        private float travelled, landingDistance, liftAtRelease, reachAtRelease;
        private bool leftDown, rightDown, forwardDown, backwardDown;
        internal bool Reversing { get; private set; }
        internal int Foot { get; private set; }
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

        internal bool PantsGesture(bool left, bool right, Vector2 delta, out int pantsDirection)
        {
            pantsDirection = 0;
            if (!left && !right)
            {
                bool ended = chord;
                chord = false;
                return ended;
            }
            if (left && right && !chord)
            {
                chord = true;
                chordTravel = Vector2.zero;
                pantsMoved = false;
                Left.Pressed = Right.Pressed = false;
            }
            if (!chord) return false;
            if (left && right && !pantsMoved)
            {
                chordTravel += delta;
                if (Mathf.Abs(chordTravel.y) > 55f && Mathf.Abs(chordTravel.y) > Mathf.Abs(chordTravel.x))
                {
                    pantsDirection = chordTravel.y < 0 ? 1 : -1;
                    pantsMoved = true;
                }
            }
            return true;
        }

        internal static bool ActivatesOnContact(IInteractable target) => target is Item or Door or StallDoor or HingedContainer;

        internal void CancelStep()
        {
            queuedFoot = Foot = 0;
            travelled = FootReach = FootLift = 0;
            FootPlanted = false;
        }

        private static bool Pressed(ButtonControl key, ref bool wasDown)
        {
            bool down = key?.isPressed == true;
            bool pressed = down && !wasDown || (key?.wasPressedThisFrame == true && key.wasReleasedThisFrame);
            wasDown = down;
            return pressed;
        }

        private static float Charge(double held) => Mathf.Clamp01(((float)held - .060f) / .200f);
        private float Stride(float charge) => Mathf.Lerp(.25f, .70f, charge) * (stepReversing ? .75f : 1f);
        private bool stepReversing;

        internal Vector3 Step(Keyboard keyboard, Vector3 forward, double now, bool canStart)
        {
            bool selectForward = Pressed(keyboard?.wKey, ref forwardDown);
            bool selectBackward = Pressed(keyboard?.sKey, ref backwardDown);
            if (selectForward) Reversing = false;
            else if (selectBackward) Reversing = true;

            bool leftPressed = Pressed(keyboard?.aKey, ref leftDown);
            bool rightPressed = Pressed(keyboard?.dKey, ref rightDown);
            if (!canStart || (queuedFoot != 0 && now - queuedPress > BufferTime)) queuedFoot = 0;
            if (queuedFoot != 0 && queuedRelease < 0 && !(queuedFoot < 0 ? leftDown : rightDown))
                queuedRelease = now;

            int previousFoot = Foot != 0 ? Foot : plantedFoot;
            if (canStart && queuedFoot == 0)
            {
                if (leftPressed && previousFoot != -1) queuedFoot = -1;
                else if (rightPressed && previousFoot != 1) queuedFoot = 1;
                if (queuedFoot != 0)
                {
                    queuedPress = now;
                    queuedRelease = (queuedFoot < 0 ? leftDown : rightDown) ? -1 : now;
                }
            }

            if (Foot == 0)
            {
                if (queuedFoot == 0) return Vector3.zero;
                Foot = queuedFoot;
                stepStart = now;
                stepPress = queuedPress;
                stepReversing = Reversing;
                StepDirection = forward * (stepReversing ? -1 : 1);
                travelled = FootLift = FootReach = 0;
                FootPlanted = false;
                landingStart = -1;
                if (queuedRelease >= 0) Land(now, queuedRelease - stepPress);
                queuedFoot = 0;
            }

            bool held = Foot < 0 ? leftDown : rightDown;
            if (landingStart < 0 && (!held || !canStart)) Land(now, now - stepPress);

            float target;
            if (landingStart < 0)
            {
                float charge = Charge(now - stepPress);
                float stretch = Mathf.Clamp01((float)(now - stepStart) / .10f);
                target = Stride(charge) * .65f * stretch;
                FootReach = Stride(charge) * .22f * stretch;
                FootLift = Mathf.Lerp(.04f, .10f, charge) * Mathf.Clamp01((float)(now - stepStart) / .06f);
            }
            else
            {
                float phase = Mathf.Clamp01((float)((now - landingStart) / LandingTime));
                target = Mathf.Lerp(landingDistance, strideAtRelease, Mathf.SmoothStep(0, 1, phase));
                FootReach = Mathf.Lerp(reachAtRelease, strideAtRelease * .22f, phase);
                FootLift = (1 - phase) * liftAtRelease + 4 * phase * (1 - phase) * Mathf.Max(0, .04f - liftAtRelease);
                if (phase >= 1)
                {
                    FootPlanted = true;
                    double next = Math.Max(stepStart + MinimumCycle, landingStart + LandingTime + TransferTime);
                    if (now >= next)
                    {
                        plantedFoot = Foot;
                        Foot = 0;
                    }
                }
            }
            var displacement = StepDirection * Mathf.Max(0, target - travelled);
            travelled = target;
            return displacement;
        }

        private float strideAtRelease;

        private void Land(double now, double held)
        {
            landingStart = now;
            landingDistance = travelled;
            strideAtRelease = Stride(Charge(held));
            liftAtRelease = FootLift;
            reachAtRelease = FootReach;
        }

        internal bool UpdateHand(Hand hand, ButtonControl button, Vector2 delta, InteractionContext context, Item held,
            bool canPickUp, bool canWipe, out bool wipe, out Vector3 throwVelocity)
        {
            wipe = false;
            throwVelocity = Vector3.zero;
            var player = context.Player;
            if (button == null) { hand.Cancel(); return false; }
            var appearance = player.GetComponent<PlayerAppearance>();
            bool left = hand.Side < 0;
            if (appearance == null || !appearance.TryGetPalaceArm(left, out var shoulder, out float armLength))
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
            if (button.wasPressedThisFrame)
            {
                hand.Pressed = hand.Visible = true;
                hand.PressedAt = Time.unscaledTime;
                hand.Travel = hand.WipeTravel = 0;
                hand.Dragged = hand.Wiped = false;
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
                hand.Dragged |= hand.Travel >= 5f;
                if (hand.Dragged && hand.Grip == null)
                {
                    var metres = delta * (.003f * player.Sensitivity / .12f);
                    // The vertical axis belongs to the body. Camera pitch never turns lifting into a reach down.
                    hand.Offset += new Vector3(metres.x, metres.y, metres.y * .55f);
                    hand.Offset = LimitOffset(hand, hand.Offset, armLength);
                    bool contact = canWipe && hand.Offset.y <= -armLength * .28f && hand.Side * hand.Offset.x < .14f;
                    hand.WipeTravel = contact ? hand.WipeTravel + Mathf.Abs(delta.x) : 0;
                    wipe = !hand.Wiped && hand.WipeTravel >= 48f;
                    hand.Wiped |= wipe;
                }
            }
            else if (hand.Target == null && hand.Rail == null && hand.Grip == null)
            {
                // Released hands accelerate downward, then settle beside the body with their existing grip.
                float seconds = Mathf.Min(Time.deltaTime, .05f);
                hand.FallSpeed = Mathf.Min(2.4f, hand.FallSpeed + 9.8f * seconds);
                hand.Offset.y = Mathf.MoveTowards(hand.Offset.y, hand.Rest.y, hand.FallSpeed * seconds);
                if (hand.Offset.y == hand.Rest.y) hand.FallSpeed = 0;
                hand.Offset.x = Mathf.MoveTowards(hand.Offset.x, hand.Rest.x, seconds * 1.6f);
                hand.Offset.z = Mathf.MoveTowards(hand.Offset.z, hand.Rest.z, seconds * 1.6f);
            }

            UpdateReach(hand, context, held, canPickUp, shoulder, armLength);
            if (held != null && hand.Pressed && delta.y >= 12f)
            {
                var velocity = (hand.Point - previous) / Mathf.Max(Time.unscaledDeltaTime, .012f);
                if (Vector3.Dot(velocity, player.transform.forward) > 1.35f)
                {
                    hand.Velocity = Vector3.ClampMagnitude(velocity, 6f);
                    hand.LastSwing = Time.unscaledTime;
                }
            }
            else if (delta.y < -5f) hand.Velocity = Vector3.zero;
            if (!hand.Pressed || !button.wasReleasedThisFrame) return false;
            hand.Pressed = false;
            if (hand.Dragged && Time.unscaledTime - hand.LastSwing <= .13f) throwVelocity = hand.Velocity;
            return !hand.Dragged && Time.unscaledTime - hand.PressedAt <= .25f;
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
            float reach = Mathf.Min(armLength, local.magnitude + .13f);
            hand.Point = shoulder + rotation * local;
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
            if (held == null && hand.Visible)
            {
                foreach (var target in InteractionRegistry.All)
                    if ((target is not Item || canPickUp) && !PlayerNeedsForbids(target, player) && target.CanInteract(context))
                        targets.Add(target);
            }
            int count = Physics.SphereCastNonAlloc(ray, .06f, hits, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            IInteractable selected = null;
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
                point = hit.point - ray.direction * .04f;
                selected = target;
                rail = hitRail;
            }
            if (selected != null || rail != null || distance < local.magnitude)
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
                    hand.Point = shoulder + rotation * LimitOffset(hand, Quaternion.Inverse(rotation) * (near - shoulder), armLength);
                    break;
                }
            }
            hand.Target = selected;
            hand.Rail = rail;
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
