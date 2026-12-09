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
            internal int WipeDirection;
            internal bool WipeReturning;
            internal float WipeStartedAt;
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
            internal float LastSwing;
            internal float ContactSeconds;
            internal float FallSpeed;
            internal float InwardLimit;

            internal Hand(float side) => Side = side;
            internal void Cancel()
            {
                Pressed = Visible = Initialized = false;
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
        private const double MinimumCycle = .280, LandingTime = .100, TransferTime = .040, BufferTime = .060;
        private int plantedFoot;
        private int queuedFoot;
        private double queuedPress;
        private double stepStart, landingStart;
        private float travelled, stepSeconds, liftAtRelease, reachAtRelease;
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

        internal void CancelStep()
        {
            queuedFoot = Foot = 0;
            travelled = FootReach = FootLift = 0;
            FootPlanted = false;
        }

        internal void RelaxHands(Movement player)
        {
            var appearance = player.GetComponent<PlayerAppearance>();
            foreach (var hand in new[] { Left, Right })
            {
                if (appearance == null || !appearance.TryGetPalaceArm(hand.Side < 0, out var shoulder, out float length)) continue;
                hand.Rest = hand.Offset = new Vector3(hand.Side * .035f, -length * .76f, length * .28f);
                hand.Point = shoulder + player.transform.rotation * LimitOffset(hand, hand.Rest, length);
                // Cursor focus controls interaction, not whether an already held item has a hand pose.
                hand.Initialized = true;
            }
        }

        private static bool Pressed(ButtonControl key, ref bool wasDown)
        {
            bool down = key?.isPressed == true;
            bool pressed = down && !wasDown || (key?.wasPressedThisFrame == true && key.wasReleasedThisFrame);
            wasDown = down;
            return pressed;
        }

        private float Stride(float seconds)
        {
            // Integrate 0.8 -> 2 m/s over the first 100 ms; only held frames advance the body.
            float accelerating = Mathf.Min(seconds, .100f);
            float distance = .8f * accelerating + 6f * accelerating * accelerating + 2f * Mathf.Max(0, seconds - .100f);
            return Mathf.Min(.70f, distance) * (stepReversing ? .75f : 1f);
        }
        private bool stepReversing;

        internal Vector3 Step(Keyboard keyboard, Vector3 forward, double now, bool canStart)
        {
            bool selectForward = Pressed(keyboard?.wKey, ref forwardDown);
            bool selectBackward = Pressed(keyboard?.sKey, ref backwardDown);
            if (selectForward) Reversing = false;
            else if (selectBackward) Reversing = true;

            bool leftPressed = Pressed(keyboard?.aKey, ref leftDown);
            bool rightPressed = Pressed(keyboard?.dKey, ref rightDown);
            if (!canStart || (!leftDown && !rightDown) || (queuedFoot != 0 &&
                (now - queuedPress > BufferTime + .000001 || !(queuedFoot < 0 ? leftDown : rightDown)))) queuedFoot = 0;

            int previousFoot = Foot != 0 ? Foot : plantedFoot;
            if (canStart && queuedFoot == 0)
            {
                if (leftPressed && leftDown && previousFoot != -1) queuedFoot = -1;
                else if (rightPressed && rightDown && previousFoot != 1) queuedFoot = 1;
                if (queuedFoot != 0)
                {
                    queuedPress = now;
                }
            }

            if (Foot == 0)
            {
                if (queuedFoot == 0) return Vector3.zero;
                Foot = queuedFoot;
                stepStart = now;
                stepReversing = Reversing;
                StepDirection = forward * (stepReversing ? -1 : 1);
                stepSeconds = travelled = FootLift = FootReach = 0;
                FootPlanted = false;
                landingStart = -1;
                queuedFoot = 0;
            }

            bool held = Foot < 0 ? leftDown : rightDown;
            if (landingStart < 0 && (!held || !canStart)) Land(now);

            float target;
            if (landingStart < 0)
            {
                stepSeconds += Time.deltaTime;
                target = Stride(stepSeconds);
                FootReach = target * .22f;
                FootLift = Mathf.Lerp(.04f, .10f, Mathf.Clamp01(stepSeconds / .38f)) * Mathf.Clamp01(stepSeconds / .06f);
            }
            else
            {
                float phase = Mathf.Clamp01((float)((now - landingStart) / LandingTime));
                target = travelled;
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
                    }
                }
            }
            var displacement = StepDirection * Mathf.Max(0, target - travelled);
            travelled = target;
            return displacement;
        }

        private void Land(double now)
        {
            landingStart = now;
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
                hand.WipeDirection = 0;
                hand.WipeReturning = false;
                hand.WipeStartedAt = Time.unscaledTime;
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
                    float previousX = hand.Offset.x;
                    hand.Offset += new Vector3(metres.x, metres.y, metres.y * .55f);
                    hand.Offset = LimitOffset(hand, hand.Offset, armLength);
                    float wipeDelta = (hand.Offset.x - previousX) / Mathf.Max(.00001f, .003f * player.Sensitivity / .12f);
                    bool contact = canWipe && hand.Offset.y <= -armLength * .28f && hand.Side * hand.Offset.x < .14f;
                    if (!contact) { hand.WipeTravel = 0; hand.WipeDirection = 0; hand.WipeReturning = false; hand.WipeStartedAt = Time.unscaledTime; }
                    else if (Mathf.Abs(wipeDelta) > .01f)
                    {
                        int direction = wipeDelta > 0 ? 1 : -1;
                        if (hand.WipeDirection != direction)
                        {
                            hand.WipeReturning = hand.WipeDirection != 0 && hand.WipeTravel >= 24f;
                            hand.WipeTravel = 0;
                            hand.WipeDirection = direction;
                        }
                        hand.WipeTravel += Mathf.Abs(wipeDelta);
                        wipe = hand.WipeReturning && hand.WipeTravel >= 24f && Time.unscaledTime - hand.WipeStartedAt >= .45f;
                        if (wipe) { hand.WipeReturning = false; hand.WipeTravel = 0; hand.WipeDirection = 0; hand.WipeStartedAt = Time.unscaledTime; }
                    }
                }
            }
            else if (hand.Target == null && hand.CleanTarget == null && !hand.PourPoint.HasValue && hand.Rail == null && hand.Grip == null)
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
            float toolReach = held is Mop ? 1.15f : held is Bucket ? .9f : held is Wrench or Plunger or Screwdriver ? .35f : 0;
            float reach = Mathf.Min(armLength, local.magnitude + .13f) + toolReach;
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
            int count = Physics.SphereCastNonAlloc(ray, .06f, hits, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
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
                point = hit.point - ray.direction * .04f;
                selected = target;
                rail = hitRail;
                selectedMess = held is Mop && hit.collider.GetComponentInParent<Mess>() is { } mess && mess.CanClean(player) ? mess : null;
                pourPoint = held is Bucket && target == null && hit.normal.y >= .95f &&
                    Vector3.Distance(Vector3.ProjectOnPlane(hit.point - player.transform.position, Vector3.up), Vector3.zero) <= 1.5f ? hit.point : null;
            }
            if (held is Mop)
            {
                // Pooled Mess deliberately has no collider; select its cleaning area without adding physics obstacles.
                foreach (var mess in UnityEngine.Object.FindObjectsByType<Mess>(FindObjectsSortMode.None))
                {
                    if (!mess.CanClean(player) && !(held is Mop && mess.Kind == NatureCalls.Core.MessKind.Backflow && !mess.Rinsed)) continue;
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
