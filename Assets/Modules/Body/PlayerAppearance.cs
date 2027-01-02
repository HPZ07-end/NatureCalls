using NatureCalls.Core;
using System.Linq;
using UnityEngine;

namespace NatureCalls.Player
{
    public enum HandAnimation : byte { Reach = 0, Open = 1, Pickup = 2, Place = 3, Throw = 4 }

    [DisallowMultipleComponent]
    public sealed class PlayerAppearance : MonoBehaviour
    {
        [SerializeField] private Transform body;
        [SerializeField] private OutfitCatalog catalog;
        [SerializeField] private Animator[] rigs;

        public Transform Body => body;
        public OutfitCatalog Catalog => catalog;
        public int OutfitIndex { get; private set; } = -1;
        public PlayerBodyType BodyType { get; private set; }
        public bool HasRiggedBody => rigs != null && rigs.Length == 3;
        public Animator ActiveAnimator => HasRiggedBody ? rigs[(int)BodyType] : null;
        public static Transform FindBone(Animator animator, HumanBodyBones bone)
        {
            if(animator==null)return null;
            if(animator.isHuman)return animator.GetBoneTransform(bone);
            // compat: the shipped three character rigs use named Generic bones.
            string name=bone switch
            {
                HumanBodyBones.Hips=>"Pelvis",HumanBodyBones.Head=>"Head",
                HumanBodyBones.RightHand=>"Hand.R",HumanBodyBones.LeftHand=>"Hand.L",
                HumanBodyBones.RightUpperArm=>"UpperArm.R",HumanBodyBones.RightLowerArm=>"Forearm.R",
                HumanBodyBones.LeftUpperArm=>"UpperArm.L",HumanBodyBones.LeftLowerArm=>"Forearm.L",
                HumanBodyBones.LeftUpperLeg=>"Thigh.L",HumanBodyBones.RightUpperLeg=>"Thigh.R",
                HumanBodyBones.LeftLowerLeg=>"Calf.L",HumanBodyBones.RightLowerLeg=>"Calf.R",
                HumanBodyBones.LeftFoot=>"Foot.L",HumanBodyBones.RightFoot=>"Foot.R",_=>bone.ToString()
            };
            return animator.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==name);
        }
        public Renderer OutfitRenderer { get; private set; }
        public Renderer Arms => armMeshes.Arms;
        private readonly ArmMeshes armMeshes = new();
        private Limb leftArm, rightArm, leftLeg, rightLeg;
        private readonly RaycastHit[] footHits = new RaycastHit[8];
        private int walkingFoot;
        private Vector3 supportPoint, landingPoint, stepOrigin;
        private Vector3 lastLeftFoot, lastRightFoot;
        private bool fixedLanding;
        private float weightShift, walkingBlend;

        private readonly struct Limb
        {
            public readonly Transform Upper, Lower, End;
            public Limb(Transform upper, Transform lower, Transform end) { Upper = upper; Lower = lower; End = end; }
            public bool Valid => Upper != null && Lower != null && End != null;
        }

        private static readonly int SpeedParameter = Animator.StringToHash("Speed");
        private static readonly int GroundedParameter = Animator.StringToHash("Grounded");
        private static readonly int SquattingParameter = Animator.StringToHash("Squatting");
        private static readonly int CrawlingParameter = Animator.StringToHash("Crawling");
        private static readonly int ReachParameter = Animator.StringToHash("Reach");
        private MaterialPropertyBlock tintBlock;
        private Movement movement;
        private Posture posture;
        private Input.PlayerInput input;
        private CharacterController capsule;
        private Vector3 previousPosition;
        private Vector3 bodyOrigin;
        private float floorOffset;
        private float speed;
        private Color tint;
        internal Color OutfitColor => hasTint ? tint : Color.white;
        private bool hasTint;
        private bool remoteAirborne;
        private float crouchAmount;
        public float CrouchAmount => crouchAmount;

        private void Awake()
        {
            if (body == null)
                body = transform.Find("Body");
            if (!HasRiggedBody) return;
            movement = GetComponent<Movement>();
            posture = GetComponent<Posture>();
            input = GetComponent<Input.PlayerInput>();
            capsule = GetComponent<CharacterController>();
            previousPosition = transform.position;
            bodyOrigin = body.localPosition;
            SetBodyType(BodyType);
        }

        private void Start()
        {
            if (RuntimeMode.Dedicated || !HasRiggedBody || !OutfitRenderer) return;
            // Offline practice uses RoundMode.None and adds the drift pose locally.
            bool space = Map.MapRules.Current.Space || GetComponent<Map.SpaceDriftPose>() != null;
            if (!space && !Map.MapRules.Current.Palace) return;
            foreach (var animator in rigs)
            {
                var wardrobe = animator.transform.parent.GetComponent<MapOutfit>();
                var skin = animator.GetComponentInChildren<SkinnedMeshRenderer>(true);
                wardrobe.Dress(skin, space, Map.MapRules.Current.Palace);
            }
            if (hasTint) ApplyColor(tint);
        }

        internal void ResetArms() => armMeshes.Clear();

        public void SetBodyType(PlayerBodyType bodyType)
        {
            if (!OutfitSelection.IsValidBodyType(bodyType)) return;
            BodyType = bodyType;
            if (HasRiggedBody)
            {
                foreach (var rig in rigs)
                    rig.transform.parent.gameObject.SetActive(rig == ActiveAnimator);
                OutfitRenderer = ActiveAnimator.GetComponentInChildren<SkinnedMeshRenderer>();
                var animator = ActiveAnimator;
                leftArm = FindLimb(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
                rightArm = FindLimb(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
                leftLeg = FindLimb(animator, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
                rightLeg = FindLimb(animator, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
                // Some imported rigs name the sides from the mesh's authored forward direction.
                // Order the whole chains by the controllable character's actual left and right.
                OrderBySide(ref leftArm, ref rightArm);
                OrderBySide(ref leftLeg, ref rightLeg);
                walkingFoot = 0;
                walkingBlend = 0;
            }
            if (hasTint) ApplyColor(tint);
        }

        public void SetRemoteAirborne(bool airborne) => remoteAirborne = airborne;
        private static Limb FindLimb(Animator animator, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones end) =>
            new(FindBone(animator, upper), FindBone(animator, lower), FindBone(animator, end));

        private void OrderBySide(ref Limb left, ref Limb right)
        {
            if (!left.Valid || !right.Valid) return;
            if (Vector3.Dot(right.Upper.position - left.Upper.position, transform.right) < 0)
                (left, right) = (right, left);
        }

        internal Transform GetHandBone(bool left) => (left ? leftArm : rightArm).End;

        /// <summary>Bend the arm chain ordered to the character's actual side, not the rig's authored bone names.</summary>
        internal void BendArm(bool left, Vector3 upperDirection, Vector3 lowerDirection)
        {
            var arm = left ? leftArm : rightArm;
            if (!arm.Valid) return;
            var upperToLower = arm.Lower.position - arm.Upper.position;
            arm.Upper.rotation = Quaternion.FromToRotation(upperToLower, upperDirection) * arm.Upper.rotation;
            var lowerToHand = arm.End.position - arm.Lower.position;
            arm.Lower.rotation = Quaternion.FromToRotation(lowerToHand, lowerDirection) * arm.Lower.rotation;
        }

        internal bool TryGetArm(bool left, out Vector3 shoulder, out float length)
        {
            var arm = left ? leftArm : rightArm;
            shoulder = arm.Valid ? arm.Upper.position : Vector3.zero;
            length = arm.Valid ? Vector3.Distance(shoulder, arm.Lower.position) + Vector3.Distance(arm.Lower.position, arm.End.position) : 0;
            return length > .12f;
        }


        private HandSide reaching;
        private HandAnimation gesture;
        private float gestureUntil, gestureDuration;
        private float stunAmount;
        private Quaternion feedbackRotation = Quaternion.identity;
        public HandAnimation ActiveAnimation => Time.time < gestureUntil ? gesture : HandAnimation.Reach;
        public float StunAmount => stunAmount;
        public void SetStunned(bool value) => stunAmount = value ? Mathf.Max(stunAmount, .001f) : stunAmount;
        public void PlayGesture(HandAnimation animation, HandSide hand)
        {
            gesture = animation;
            reaching = hand;
            gestureDuration = animation switch { HandAnimation.Throw => .36f, HandAnimation.Place => .34f, HandAnimation.Open => .32f, _ => .28f };
            gestureUntil = Time.time + gestureDuration;
            // The full reach clip swings across the local sight line and outlasts the compact hand pose.
            // AnimateFeedback already drives this gesture for the first-person rig.
            if (movement != null && movement.Controlled && Map.MapRules.Current.Palace &&
                input != null && input.CameraZoom < .35f && armMeshes.Arms != null) return;
            if (ActiveAnimator != null && posture != null && posture.State == PostureState.Standing && stunAmount <= 0f)
                ActiveAnimator.SetTrigger(ReachParameter);
        }
        public void PlayHandReach(HandSide hand)
        {
            PlayGesture(HandAnimation.Pickup, hand);
        }

        public void PlayReach()
        {
            PlayGesture(HandAnimation.Open, HandSide.Right);
        }

        private void LateUpdate()
        {
            if (!HasRiggedBody) return;
            var position = transform.position;
            var delta = position - previousPosition;
            previousPosition = position;
            delta.y = 0;
            var airborne = !posture.IsResting && (movement.Controlled ? movement.Airborne : remoteAirborne);
            bool usesGait = Map.MapRules.Current.Gait;
            var squatting = posture.IsSquatting && !movement.IsCrouching;
            // Remote planar movement already arrives through NetworkTransform.
            var dt = Time.deltaTime;
            var targetSpeed = squatting || posture.IsResting || delta.sqrMagnitude > .25f || dt <= 0 ? 0 : delta.magnitude / dt;
            speed = Mathf.Lerp(speed, Mathf.Min(movement.Speed, targetSpeed), 1 - Mathf.Exp(-18 * dt));
            var animator = ActiveAnimator;
            body.localRotation *= Quaternion.Inverse(sprayRotation);
            sprayRotation = Quaternion.identity;
            body.localRotation *= Quaternion.Inverse(feedbackRotation);
            feedbackRotation = Quaternion.identity;
            var phase = TryGetComponent<Spray>(out var spray) ? spray.Phase : SprayPhase.None;
            bool driven = phase is SprayPhase.Spraying or SprayPhase.Recovery;
            bool localGait = usesGait && input != null && movement.Controlled;
            animator.SetFloat(SpeedParameter, ((localGait && input.isActiveAndEnabled && !driven) || GetComponent<Map.SpaceDriftPose>() != null) ? 0f : speed / movement.Speed);
            animator.SetBool(GroundedParameter, !airborne);
            animator.SetBool(SquattingParameter, squatting);
            animator.SetBool(CrawlingParameter, posture.IsCrawling);

            // Offset only the visible model for the capsule's skin gap. Retain this offset in the air.
            if (!airborne && Physics.Raycast(position + Vector3.up * .035f, Vector3.down, out var floor,
                capsule.skinWidth + .09f, Physics.DefaultRaycastLayers & ~(1 << gameObject.layer),
                QueryTriggerInteraction.Ignore))
                floorOffset = floor.point.y - position.y;
            body.localPosition = bodyOrigin + body.parent.InverseTransformVector(Vector3.up * floorOffset);
            if (usesGait) AnimateCrouch(dt);
            if (localGait)
            {
                armMeshes.SetSource(OutfitRenderer as SkinnedMeshRenderer, leftArm.Upper, rightArm.Upper);
                if (input.TryGetHandPose(true, out var left)) PoseHand(leftArm, left, -1);
                if (input.TryGetHandPose(false, out var right)) PoseHand(rightArm, right, 1);
                AnimateStep(dt);
            }
            else if (armMeshes.Arms != null) armMeshes.Clear();
            if (usesGait) AnimateGait();
            AnimateFeedback(dt, localGait);
            if (phase != SprayPhase.None && !posture.IsResting) AnimateSpray(phase, spray, localGait && input.CameraZoom < .35f);
        }

        private Quaternion sprayRotation = Quaternion.identity;
        // Before: doubled over, hands on the belly, knees together. During: hips first, arms anywhere.
        private void AnimateSpray(SprayPhase phase, Spray spray, bool firstPerson)
        {
            if (!leftArm.Valid || !rightArm.Valid) return;
            float time = Time.time, height = Mathf.Max(.5f, leftArm.Upper.position.y - transform.position.y);
            if (phase == SprayPhase.Warning)
            {
                float hold = Mathf.SmoothStep(0, 1, spray.Build * 4);
                sprayRotation = Quaternion.Euler(16 * hold, 0, Mathf.Sin(time * 31) * (1 + 2.5f * spray.Build));
                body.localRotation *= sprayRotation;
                if (firstPerson) return;
                for (int side = -1; side <= 1; side += 2)
                {
                    var arm = side < 0 ? leftArm : rightArm;
                    var belly = transform.position + Vector3.up * height * .68f + transform.forward * .2f + transform.right * (side * .06f);
                    PoseHand(arm, Vector3.Lerp(arm.End.position, belly, hold), side);
                    var leg = side < 0 ? leftLeg : rightLeg;
                    if (speed < .4f && leg.Valid) PoseLimb(leg, leg.End.position - transform.right * (side * .07f * hold), transform.forward - transform.right * (side * .5f));
                }
                return;
            }
            float wild = phase == SprayPhase.Spraying ? 1 : .35f;
            sprayRotation = Quaternion.Euler(-17 * wild, 0, Mathf.Sin(time * 13) * 7 * wild);
            body.localRotation *= sprayRotation;
            for (int side = -1; side <= 1; side += 2)
            {
                var arm = side < 0 ? leftArm : rightArm;
                float turn = time * 15 + side * 1.1f;
                PoseHand(arm, arm.Upper.position + transform.right * (side * (.3f + .1f * Mathf.Cos(turn))) +
                    Vector3.up * (.18f + .26f * Mathf.Sin(turn)) * wild + transform.forward * (.16f * Mathf.Cos(turn * 1.3f)), side);
            }
        }

        private void AnimateFeedback(float dt, bool firstPersonArms)
        {
            bool stunned = GetComponent<Network.Avatar>()?.IsStunned == true;
            stunAmount = Mathf.MoveTowards(stunAmount, stunned ? 1f : 0f, dt / (stunned ? .12f : .32f));
            if (stunAmount > 0f)
            {
                float sway = Mathf.SmoothStep(0f, 1f, stunAmount);
                float time = Time.time;
                body.position += transform.right * (Mathf.Sin(time * 11f) * .045f * sway)
                    + transform.forward * (Mathf.Cos(time * 8f) * .025f * sway);
                feedbackRotation = Quaternion.Euler(Mathf.Sin(time * 8.5f) * 12f * sway, 0f, Mathf.Cos(time * 10.5f) * 13f * sway);
                body.localRotation *= feedbackRotation;
                if (leftArm.Valid && rightArm.Valid)
                {
                    float stagger = Mathf.Sin(time * 10f);
                    if (firstPersonArms)
                    {
                        // The extracted first-person arms sit beside the camera. Keep their stagger small so feedback
                        // cannot cover the crosshair or the item that was just thrown.
                        PoseHand(leftArm, leftArm.End.position + transform.right * (.025f * stagger) - transform.up * (.05f * sway) + transform.forward * (.03f * sway), -1);
                        PoseHand(rightArm, rightArm.End.position - transform.right * (.025f * stagger) - transform.up * (.05f * sway) + transform.forward * (.03f * sway), 1);
                    }
                    else
                    {
                        PoseHand(leftArm, leftArm.Upper.position + Vector3.up * (.19f + stagger * .06f) + transform.forward * .14f - transform.right * .04f, -1);
                        PoseHand(rightArm, rightArm.Upper.position + Vector3.up * (.19f - stagger * .06f) + transform.forward * .14f + transform.right * .04f, 1);
                    }
                }
                return;
            }
            if (Time.time >= gestureUntil) return;
            float progress = Mathf.Clamp01(1f - (gestureUntil - Time.time) / Mathf.Max(.01f, gestureDuration));
            float amount = Mathf.Sin(progress * Mathf.PI);
            bool left = reaching == HandSide.Left;
            int side = left ? -1 : 1;
            var arm = left ? leftArm : rightArm;
            if (!arm.Valid) return;
            Vector3 shoulder = arm.Upper.position;
            Vector3 firstPersonRest = arm.End.position;
            Vector3 target;
            if (firstPersonArms)
            {
                // Local first-person arms animate close to the camera. Use compact offsets around their resting hand
                // instead of the full third-person reach, preserving distinct gestures without occluding the throw.
                switch (gesture)
                {
                    case HandAnimation.Pickup:
                        target = firstPersonRest + transform.forward * (.10f * amount) - Vector3.up * (.11f * amount) + transform.right * side * (.02f * amount);
                        feedbackRotation = Quaternion.Euler(2f * amount, 0f, 0f);
                        break;
                    case HandAnimation.Place:
                        target = firstPersonRest + transform.forward * (.14f * amount) - Vector3.up * (.075f * amount) + transform.right * side * (.025f * amount);
                        feedbackRotation = Quaternion.Euler(3f * amount, 0f, 0f);
                        break;
                    case HandAnimation.Throw:
                        float firstSweep = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.28f, .72f, progress));
                        target = firstPersonRest + transform.forward * (Mathf.Lerp(-.05f, .15f, firstSweep) * amount) + transform.up * (.035f * amount) + transform.right * side * (.02f * amount);
                        feedbackRotation = Quaternion.Euler(-1.5f * Mathf.Sin(firstSweep * Mathf.PI), 0f, 0f);
                        break;
                    case HandAnimation.Open:
                        target = firstPersonRest + transform.forward * (.13f * amount) + transform.up * (.035f * amount) + transform.right * side * (.02f * amount);
                        feedbackRotation = Quaternion.identity;
                        break;
                    default:
                        target = firstPersonRest + transform.forward * (.10f * amount) + transform.up * (.025f * amount);
                        feedbackRotation = Quaternion.identity;
                        break;
                }
            }
            else switch (gesture)
            {
                case HandAnimation.Pickup:
                    target = shoulder + transform.forward * (.34f + .08f * amount) - Vector3.up * (.30f * amount) + transform.right * side * .05f;
                    feedbackRotation = Quaternion.Euler(6f * amount, 0f, 0f);
                    break;
                case HandAnimation.Place:
                    target = shoulder + transform.forward * (.43f - .08f * amount) - Vector3.up * (.18f + .13f * amount) + transform.right * side * .06f;
                    feedbackRotation = Quaternion.Euler(9f * amount, 0f, 0f);
                    break;
                case HandAnimation.Throw:
                    float sweep = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.28f, .72f, progress));
                    var windup = shoulder - transform.forward * .06f + Vector3.up * .28f + transform.right * side * .16f;
                    var release = shoulder + transform.forward * .53f + Vector3.up * (.10f + .12f * sweep) + transform.right * side * .03f;
                    target = Vector3.Lerp(windup, release, sweep);
                    feedbackRotation = Quaternion.Euler(-4f * Mathf.Sin(sweep * Mathf.PI), 0f, 0f);
                    break;
                case HandAnimation.Open:
                    target = shoulder + transform.forward * (.30f + .23f * amount) + Vector3.up * (.04f + .05f * amount) + transform.right * side * .04f;
                    feedbackRotation = Quaternion.Euler(2f * amount, 0f, 0f);
                    break;
                default:
                    target = shoulder + transform.forward * (.25f + .12f * amount) + Vector3.up * .08f + transform.right * side * .04f;
                    break;
            }
            body.localRotation *= feedbackRotation;
            PoseHand(arm, target, side);
            if (gesture == HandAnimation.Throw && otherArmValid(left))
            {
                var other = left ? rightArm : leftArm;
                if (firstPersonArms)
                    PoseHand(other, other.End.position - transform.forward * (.035f * amount) + Vector3.up * (.015f * amount), -side);
                else
                    PoseHand(other, other.Upper.position - transform.forward * (.12f * amount) + Vector3.up * .04f, -side);
            }
        }

        private bool otherArmValid(bool left) => (left ? rightArm : leftArm).Valid;

        // Furniture applies its pelvis offset after the base character animation.
        // Resolve hands again so a seated hand stays at the input interaction point.
        internal void RefreshSeatedHands()
        {
            if(input==null || !movement.Controlled || !Map.MapRules.Current.Gait)return;
            if(input.TryGetHandPose(true,out var left))PoseHand(leftArm,left,-1);
            if(input.TryGetHandPose(false,out var right))PoseHand(rightArm,right,1);
        }

        private Quaternion gaitRotation = Quaternion.identity;
        private readonly Collider[] gaitObstacles = new Collider[24];
        private void AnimateGait()
        {
            var gait = GetComponent<Gait>();
            body.localRotation = body.localRotation * Quaternion.Inverse(gaitRotation);
            float lean = gait != null ? gait.Lean : 0;
            float angle = -lean * (gait != null && gait.Falling ? 78 : 15);
            float radius = Mathf.Min(.25f, capsule.radius);
            float height = OutfitRenderer != null ? Mathf.Max(1.2f, OutfitRenderer.bounds.size.y) : 1.7f;
            var basePoint = transform.position + Vector3.up * (radius + .04f);
            // Constrain the visible side-fall to available space too, not just the stationary capsule.
            for (int attempt = 0; attempt < 17 && Mathf.Abs(angle) > .01f; attempt++)
            {
                var tip = basePoint + transform.rotation * Quaternion.Euler(0, 0, angle) * Vector3.up * (height - 2 * radius);
                int count = Physics.OverlapCapsuleNonAlloc(basePoint, tip, radius, gaitObstacles, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                bool blocked = count == gaitObstacles.Length;
                for (int i = 0; i < count; i++)
                    blocked |= !gaitObstacles[i].transform.IsChildOf(transform) && !Physics.GetIgnoreCollision(capsule, gaitObstacles[i]);
                if (!blocked) break;
                angle = Mathf.MoveTowards(angle, 0, 5);
            }
            gaitRotation = Quaternion.AngleAxis(angle, Vector3.forward);
            body.localRotation *= gaitRotation;
            if (gait != null && gait.Falling)
            {
                // Keep the model above its support surface; the capsule remains the collision authority.
                if (OutfitRenderer != null)
                    body.position += Vector3.up * (transform.position.y + floorOffset - OutfitRenderer.bounds.min.y);
                if (leftArm.Valid) leftArm.Upper.Rotate(Vector3.forward, -25 * gait.FallAmount, Space.Self);
                if (rightArm.Valid) rightArm.Upper.Rotate(Vector3.forward, 25 * gait.FallAmount, Space.Self);
            }
        }

        private void AnimateStep(float seconds)
        {
            if (!leftLeg.Valid || !rightLeg.Valid || movement.Airborne || posture.State != PostureState.Standing)
            {
                walkingFoot = 0;
                weightShift = walkingBlend = 0;
                return;
            }
            if (!input.TryGetFoot(out int foot, out var reach, out float lift, out bool planted))
            {
                walkingFoot = 0;
                weightShift = Mathf.MoveTowards(weightShift, 0, seconds * .55f);
                walkingBlend = Mathf.MoveTowards(walkingBlend, 0, seconds / .12f);
                if (walkingBlend > 0)
                {
                    SettleFoot(leftLeg, lastLeftFoot, -1);
                    SettleFoot(rightLeg, lastRightFoot, 1);
                }
                return;
            }

            var swing = foot < 0 ? leftLeg : rightLeg;
            var support = foot < 0 ? rightLeg : leftLeg;
            if (walkingFoot != foot)
            {
                walkingFoot = foot;
                var previousSupport = foot < 0 ? lastRightFoot : lastLeftFoot;
                supportPoint = FindFootGround(Vector3.Lerp(support.End.position, previousSupport, walkingBlend), support.End.position);
                stepOrigin = transform.position;
                fixedLanding = false;
            }
            weightShift = Mathf.MoveTowards(weightShift, planted ? 0 : -foot * .025f, seconds * .55f);
            body.position += transform.right * weightShift;

            var swingRest = swing.End.position;
            // Use achieved capsule travel to shorten the swing when a wall stops the player.
            float walked = Mathf.Max(0, Vector3.Dot(transform.position - stepOrigin, reach.normalized));
            var extension = Vector3.ClampMagnitude(reach, .055f + walked * .32f);
            var target = FindFootGround(swingRest + extension, swingRest) + Vector3.up * lift;
            if (planted)
            {
                if (!fixedLanding) landingPoint = target;
                fixedLanding = true;
                target = landingPoint;
            }
            var supportRest = support.End.position;
            var supportTarget = supportRest + Vector3.ClampMagnitude(supportPoint - supportRest, .35f);
            var supportRotation = support.End.rotation;
            var landingRotation = swing.End.rotation;
            PoseLimb(swing, target, transform.forward + transform.right * (foot * .12f));
            PoseLimb(support, supportTarget, transform.forward - transform.right * (foot * .12f));
            support.End.rotation = supportRotation;
            if (planted) swing.End.rotation = landingRotation;
            lastLeftFoot = leftLeg.End.position;
            lastRightFoot = rightLeg.End.position;
            walkingBlend = 1;
        }

        private void SettleFoot(Limb leg, Vector3 plantedPosition, int side)
        {
            var rest = leg.End.position;
            var shift = Vector3.ClampMagnitude(plantedPosition - rest, .35f);
            var sole = leg.End.rotation;
            PoseLimb(leg, rest + shift * walkingBlend, transform.forward + transform.right * (side * .12f));
            leg.End.rotation = sole;
        }

        private Vector3 FindFootGround(Vector3 target, Vector3 rest)
        {
            float ankleHeight = Mathf.Clamp(rest.y - (transform.position.y + floorOffset), .02f, .15f);
            var origin = target + Vector3.up * .32f;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, footHits, .65f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = .65f;
            for (int i = 0; i < count; i++)
            {
                var hit = footHits[i];
                if (hit.normal.y < .45f || hit.distance >= nearest || hit.transform.IsChildOf(transform)) continue;
                nearest = hit.distance;
                target.y = hit.point.y + ankleHeight;
            }
            return target;
        }

        private void AnimateCrouch(float seconds)
        {
            crouchAmount = Mathf.MoveTowards(crouchAmount, movement.IsCrouching ? 1 : 0, seconds / .28f);
            if (!leftLeg.Valid || !rightLeg.Valid || crouchAmount <= 0) return;
            float amount = Mathf.SmoothStep(0, 1, crouchAmount);
            var left = leftLeg.End.position;
            var right = rightLeg.End.position;
            var leftRotation = leftLeg.End.rotation;
            var rightRotation = rightLeg.End.rotation;
            float legLength = Vector3.Distance(leftLeg.Upper.position, leftLeg.Lower.position)
                + Vector3.Distance(leftLeg.Lower.position, leftLeg.End.position);
            body.position += -transform.up * (legLength * .46f * amount) - transform.forward * (.09f * amount);
            PoseLimb(leftLeg, left - transform.right * (.055f * amount), transform.forward - transform.right * .28f);
            PoseLimb(rightLeg, right + transform.right * (.055f * amount), transform.forward + transform.right * .28f);
            leftLeg.End.rotation = leftRotation;
            rightLeg.End.rotation = rightRotation;
        }

        private void OnDestroy()
        {
            armMeshes.Clear();
        }

        internal bool TouchForOutfit(bool left, bool head, float amount)
        {
            var arm = left ? leftArm : rightArm;
            if (!arm.Valid || !leftArm.Valid || !rightArm.Valid) return false;
            var neck = (leftArm.Upper.position + rightArm.Upper.position) * .5f;
            float span = Vector3.Distance(leftArm.Upper.position,rightArm.Upper.position);
            var side = left ? -1 : 1;
            var target = neck + transform.right * side * span * (head ? .44f : .16f)
                + transform.forward * span * (head ? .12f : .38f);
            if (head)
            {
                var skull = FindBone(ActiveAnimator,HumanBodyBones.Head);
                if (!skull) return false;
                target.y = skull.position.y + .12f*span;
            }
            PoseHand(arm,Vector3.Lerp(arm.End.position,target,amount),side);
            return amount >= 1 && Vector3.Distance(arm.End.position,target) < .095f;
        }

        private void PoseHand(Limb arm, Vector3 target, int side) =>
            PoseLimb(arm, target, transform.right * side - transform.up * .6f - transform.forward * .1f);

        private static void PoseLimb(Limb limb, Vector3 target, Vector3 bendHint)
        {
            if (!limb.Valid) return;
            var origin = limb.Upper.position;
            var toward = target - origin;
            var direction = toward.normalized;
            var bend = Vector3.ProjectOnPlane(bendHint, direction).normalized;
            if (toward.sqrMagnitude < .0001f || bend.sqrMagnitude < .001f) return;
            float upperLength = Vector3.Distance(origin, limb.Lower.position);
            float lowerLength = Vector3.Distance(limb.Lower.position, limb.End.position);
            if (upperLength <= .001f || lowerLength <= .001f) return;
            float distance = Mathf.Clamp(toward.magnitude, Mathf.Abs(upperLength - lowerLength) + .001f, upperLength + lowerLength - .001f);
            float along = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2f * distance);
            float sideways = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
            var joint = origin + direction * along + bend * sideways;
            var end = origin + direction * distance;
            limb.Upper.rotation = Quaternion.FromToRotation(limb.Lower.position - origin, joint - origin) * limb.Upper.rotation;
            limb.Lower.rotation = Quaternion.FromToRotation(limb.End.position - limb.Lower.position, end - limb.Lower.position) * limb.Lower.rotation;
        }

        public void ApplyIdentityColor(Color color)
        {
            ApplyColor(color);
        }

        public void ApplyOutfit(int index)
        {
            if (catalog == null || !catalog.Contains(index))
            {
                Debug.LogWarning($"OUTFIT_INVALID|player={name}|index={index}|catalog={catalog != null}");
                return;
            }
            OutfitIndex = index;
            ApplyColor(catalog[index].Color);
        }

        private void ApplyColor(Color color)
        {
            tint = color;
            hasTint = true;
            if (body == null) return;
            tintBlock ??= new MaterialPropertyBlock();
            tintBlock.SetColor("_BaseColor", color);
            tintBlock.SetColor("_Color", color);
            if (OutfitRenderer != null)
            {
                // Slot 1 uses a grayscale brush atlas for the recolorable cloth.
                OutfitRenderer.SetPropertyBlock(tintBlock, 1);
                if (armMeshes.Arms != null) armMeshes.Arms.SetPropertyBlock(tintBlock, 1);
                return;
            }
            // Legacy primitive player used by the standalone map builder.
            foreach (var renderer in body.GetComponentsInChildren<Renderer>(true))
                renderer.SetPropertyBlock(tintBlock);
        }
    }
}
