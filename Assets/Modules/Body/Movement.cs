using NatureCalls.Core;
using System.Collections;
using UnityEngine;

namespace NatureCalls.Player
{
    public enum HandSide : byte { Left = 0, Right = 1 }

    [RequireComponent(typeof(CharacterController), typeof(Posture))]
    public sealed class Movement : MonoBehaviour
    {
        [Min(.1f)] public float TravelMultiplier = 1.3f;
        [Min(.1f)] public float Speed = 3.5f;
        public CharacterProfile Profile => CharacterProfile.For(GetComponent<PlayerAppearance>() != null ? GetComponent<PlayerAppearance>().BodyType : LocalProfile.BodyType);
        [Range(.01f, 1)] public float Sensitivity = .12f;
        [Range(10, 85)] public float PitchLimit = 75;
        [Min(.1f)] public float JumpSpeed = 6f;
        [Min(.5f)] public float StandingHeight = 1.8f;
        [Min(.5f)] public float SquattingHeight = 1f;
        public Transform Body;
        [SerializeField] private bool startControlled;
        public bool Controlled { get; private set; }
        public bool Airborne { get; private set; }
        public bool Aiming { get; set; }
        public bool Immobile { get; set; }
        /// <summary>Set by Avatar while the player is hit-stunned; movement, looking and posture changes recover together.</summary>
        public Facility.PalaceEffects PalaceEffects { get; } = new();
        public bool Stunned { get; set; }
        /// <summary>The active hand slot. Shared through Avatar so item rules can prefer the active hand.</summary>
        public HandSide ActiveHand { get; set; } = HandSide.Right;
        public bool GaitFalling => GetComponent<Gait>()?.Falling == true;
        public float LastInputMagnitude { get; private set; }
        public Vector2 LastMoveInput { get; private set; }
        public bool IsTraversing { get; private set; }
        public bool IsCrawling => posture.IsCrawling;
        private float CrawlingHeight => Map.MapRules.Current.Network && Profile.ReachHeight<1.8f ? .50f : .85f;
        private const float CrawlingSpeed = 1.8f;
        private const float CrawlingStep = .08f;
        public float Pitch { get; private set; }
        public float RestLookYaw { get; private set; }
        public Quaternion ViewRotation => Quaternion.Euler(Pitch, transform.eulerAngles.y + RestLookYaw, 0);
        /// <summary>Eye heights matching the first-person camera rig (CameraController.EyeHeight and its crawl height).</summary>
        public const float StandingEyeHeight = 1.65f, CrawlingEyeHeight = .63f;
        public Vector3 ViewOrigin => posture != null && posture.IsResting && GetComponent<FurniturePose>() is FurniturePose rest && rest.Active
            ? rest.EyePosition : transform.position + Vector3.up * (IsCrawling ? (Map.MapRules.Current.Network && Profile.ReachHeight<1.8f ? .38f : CrawlingEyeHeight) : IsCrouching ? 1.05f : StandingEyeHeight);
        // The simple toilet squat is stationary and owns its own exit. Only Ctrl may release a walking crouch.
        private bool walkingCrouch;
        internal bool IsCrouching => posture.IsSquatting && Seat == null && Map.MapRules.Current.Gait &&
            (walkingCrouch || Map.MapRules.Current.Full);
        /// <summary>The first-person view ray, valid in the same frame as a look change (the camera follows it in LateUpdate).</summary>
        public Ray ViewRay => new Ray(ViewOrigin, ViewRotation * Vector3.forward);
        private CharacterController controller;
        private Posture posture;
        private float verticalSpeed;
        private Quaternion returnRotation;
        private Vector3 returnPosition;
        private Vector3 bodyBaseLocalPosition;
        private Vector3 bodyBaseLocalScale = Vector3.one;
        private Vector3 bodyGroundedLocalPosition;
        private bool bodyGroundingPending;
        private bool usesRiggedBody;
        private float standingStep, standingRadius;
        private Vector3 planarVelocity;
        /// <summary>The toilet anchor the player is seated at, or null.</summary>
        public Transform Seat { get; private set; }
        private bool loggedFirstMove;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            // NGO instantiates before applying its approved spawn transform.
            // Enable physics only when ownership and the initial transform are ready.
            controller.enabled = false;
            posture = GetComponent<Posture>();
            standingStep = controller.stepOffset;standingRadius=controller.radius;
            usesRiggedBody = GetComponent<PlayerAppearance>()?.HasRiggedBody == true;
            if (Body != null)
            {
                bodyBaseLocalPosition = Body.localPosition;
                bodyBaseLocalScale = Body.localScale;
                bodyGroundedLocalPosition = bodyBaseLocalPosition;
                bodyGroundingPending = !usesRiggedBody;
            }
            posture.Changed += ApplyPosture;
            ApplyPosture(posture.State);
        }
        private void Start() { if (startControlled && !Controlled) SetControl(true); }
        private void LateUpdate()
        {
            RefreshVentPosture();
            if (!bodyGroundingPending || Body == null || posture.IsSquatting) return;
            bodyGroundingPending = false;
            Body.localPosition = bodyBaseLocalPosition;
            var renderers = Body.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;

            var visualBottom = renderers[0].bounds.min.y;
            for (int index = 1; index < renderers.Length; index++)
                visualBottom = Mathf.Min(visualBottom, renderers[index].bounds.min.y);
            var desiredBottom = transform.position.y - controller.skinWidth;
            var worldCorrection = Vector3.up * (desiredBottom - visualBottom);
            bodyGroundedLocalPosition = bodyBaseLocalPosition + Body.parent.InverseTransformVector(worldCorrection);
            Body.localPosition = bodyGroundedLocalPosition;
        }
        private void OnDestroy() { if (posture != null) posture.Changed -= ApplyPosture; }
        /// <summary>Puts the owner somewhere else at once, out of whatever they were doing.</summary>
        internal void Place(Vector3 at, float yaw)
        {
            if (TryGetComponent<FurniturePose>(out var pose) && pose.Toilet) pose.Toilet.Eject(this);
            if (posture.IsCrawling || IsCrouching) posture.Set(PostureState.Standing);
            controller.enabled = false;
            transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            verticalSpeed = 0;
            planarVelocity = Vector3.zero;
            controller.enabled = Controlled;
        }
        public void SetControl(bool value) { Controlled = value; controller.enabled = value; }
        public void Look(Vector2 delta)
        {
            if (!Controlled || (posture.IsSquatting && !IsCrouching) || Immobile || Stunned || GaitFalling) return;
            if (posture.IsResting) RestLookYaw = Mathf.Clamp(RestLookYaw + delta.x * Sensitivity,-80,80);
            else { RestLookYaw = 0; transform.Rotate(Vector3.up, delta.x * Sensitivity, Space.World); }
            Pitch = Mathf.Clamp(Pitch - delta.y * Sensitivity, -PitchLimit, PitchLimit);
        }
        /// <summary>Head pitch only (positive looks down); used for the toileting look-down while the body stays put.</summary>
        public void SetPitch(float pitch) => Pitch = Mathf.Clamp(pitch, -PitchLimit, PitchLimit);
        public void LookAt(Vector3 worldPoint)
        {
            var delta = worldPoint - ViewOrigin;
            var flat = Vector3.ProjectOnPlane(delta, Vector3.up);
            if (flat.sqrMagnitude > .0001f) transform.rotation = Quaternion.LookRotation(flat, Vector3.up);
            Pitch = Mathf.Clamp(-Mathf.Atan2(delta.y, Mathf.Max(.0001f, flat.magnitude)) * Mathf.Rad2Deg, -PitchLimit, PitchLimit);
        }
        public void Move(Vector2 direction, float deltaTime) => Move(direction, deltaTime, Speed);

        /// <summary>Local practice flight with immediate stopping and ordinary character collision.</summary>
        public void MoveZeroGravity(Vector2 direction, float vertical, float deltaTime)
        {
            if (!Controlled || !controller.enabled || IsTraversing || posture.IsResting || posture.IsSquatting || Immobile || Stunned || GaitFalling) return;
            LastMoveInput = direction;
            LastInputMagnitude = direction.magnitude;
            var velocity = transform.TransformDirection(new Vector3(direction.x, 0, direction.y)) + Vector3.up * vertical;
            controller.Move(Vector3.ClampMagnitude(velocity, 1f) * Speed * TravelMultiplier * deltaTime);
            verticalSpeed = 0;
            planarVelocity = Vector3.zero;
            Airborne = !controller.isGrounded;
        }

        // The spray's recoil: a course and speed that walking, posture speed, patches and medicine cannot change.
        private Vector3 blockedBy;
        private Collider blocker;
        /// <summary>Returns the normal of a wall it ran into, or zero.</summary>
        internal Vector3 Drive(Vector3 velocity, float deltaTime, out Collider wall)
        {
            wall = null;
            if (!Controlled || !controller.enabled || IsTraversing || posture.IsResting || Immobile || Stunned) return Vector3.zero;
            blockedBy = Vector3.zero;
            blocker = null;
            LastMoveInput = Vector2.up;
            LastInputMagnitude = 1;
            planarVelocity = velocity;
            verticalSpeed = controller.isGrounded && verticalSpeed <= 0 ? -2 : Mathf.Max(verticalSpeed - 20 * deltaTime, -30);
            controller.Move((velocity + Vector3.up * verticalSpeed) * deltaTime);
            Airborne = !controller.isGrounded;
            wall = blocker;
            return blockedBy;
        }
        internal void Hop(float speed) => verticalSpeed = speed;

        internal void MoveStep(Vector3 displacement, float deltaTime)
        {
            if (deltaTime <= 0) return;
            var local = transform.InverseTransformDirection(displacement) / deltaTime;
            var velocity = new Vector2(local.x, local.z);
            var rules = Map.MapRules.Current;
            float scale = rules.Prison && !posture.IsCrawling ? rules.PrisonSettings.WalkSpeedScale : 1f;
            Move(velocity.normalized, deltaTime, velocity.magnitude * scale);
        }

        private void Move(Vector2 direction, float deltaTime, float speedOverride)
        {
            if (!Controlled || !controller.enabled || IsTraversing || posture.IsResting) return;
            if (Stunned) direction = Vector2.zero;
            LastMoveInput = direction; LastInputMagnitude = direction.magnitude;
            RefreshVentPosture();
            if (!Stunned && MovementEffectRegistry.ForcedInput(this, ref direction))
            {
                if (LastInputMagnitude == 0 && direction.sqrMagnitude > 0) speedOverride = Speed;
                LastMoveInput = direction;
                LastInputMagnitude = direction.magnitude;
            }
            var startPosition = transform.position;
            var effect = MovementEffectRegistry.Combine(this);
            var movement = (posture.IsSquatting && !IsCrouching || Immobile || GaitFalling) ? Vector3.zero : transform.TransformDirection(new Vector3(direction.x, 0, direction.y));
            var speed = (posture.IsCrawling ? CrawlingSpeed * (Map.MapRules.Current.Prison ? Map.MapRules.Current.PrisonSettings.Body(GetComponent<PlayerAppearance>().BodyType).Crawl : 1) : speedOverride * TravelMultiplier) * Profile.MoveSpeedScale * effect.SpeedMultiplier * PalaceEffects.Move(Time.time) *
                (Map.MapRules.Current.Palace ? Facility.PalaceItemConfig.Current.walk : 1);
            movement = Vector3.ClampMagnitude(movement, 1) * speed;
            planarVelocity = effect.Acceleration > 0 && (!posture.IsSquatting || IsCrouching) && !Immobile && !GaitFalling
                ? Vector3.MoveTowards(planarVelocity, movement, effect.Acceleration * deltaTime) : movement;
            verticalSpeed = controller.isGrounded && verticalSpeed <= 0 ? -2 : Mathf.Max(verticalSpeed - 20 * deltaTime, -30);
            var motion = (planarVelocity + Vector3.up * verticalSpeed) * deltaTime;
            if (Map.MapRules.Current.PlayerPush && Map.MapRules.Current.Prison && Map.Prison.Current)
                motion = Map.Prison.Current.Block(this, motion);
            controller.Move(motion);
            Airborne = !controller.isGrounded && !posture.IsSquatting;
            RefreshVentPosture();
            GameplayLog.Move(this, direction, startPosition, ref loggedFirstMove);
        }
        public bool Jump()
        {
            RefreshVentPosture();
            if (!Controlled || !controller.enabled || posture.State != PostureState.Standing || Immobile || Stunned || GaitFalling || !controller.isGrounded) return false;
            verticalSpeed = JumpSpeed;
            Airborne = true;
            GameplayLog.Jump(this, JumpSpeed);
            return true;
        }

        internal bool Traverse(Vector3[] route, float seconds)
        {
            if (!Controlled || IsTraversing || Immobile || Stunned || GaitFalling || posture.State != PostureState.Standing && !posture.IsCrawling) return false;
            StartCoroutine(FollowTraversal(route, seconds));
            return true;
        }

        private IEnumerator FollowTraversal(Vector3[] route, float seconds)
        {
            IsTraversing = true;
            Airborne = true;
            controller.enabled = false;
            float elapsed = 0;
            while (elapsed < seconds && Controlled)
            {
                float phase = Mathf.Clamp01(elapsed / seconds);
                if (phase < .2f)
                    transform.position = Vector3.Lerp(route[0], route[1], phase / .2f);
                else if (phase < .8f)
                    transform.position = Vector3.Lerp(route[1], route[2], (phase - .2f) / .6f);
                else
                    transform.position = Vector3.Lerp(route[2], route[3], (phase - .8f) / .2f);
                yield return null;
                elapsed += Time.deltaTime;
            }
            if (Controlled) transform.position = route[3];
            verticalSpeed = 0;
            planarVelocity = Vector3.zero;
            Airborne = false;
            IsTraversing = false;
            controller.enabled = Controlled;
        }
        public void Enter(Transform anchor)
        {
            if (!Controlled || posture.State != PostureState.Standing || Immobile || GaitFalling) return;
            returnRotation = transform.rotation;
            returnPosition = transform.position;
            Seat = anchor;
            bool wasEnabled = controller.enabled;
            controller.enabled = false;
            // The aligned pose belongs to the player; Anchor identifies the occupied toilet.
            controller.enabled = wasEnabled;
            posture.Set(PostureState.Squatting);
            GameplayLog.Sit(this, anchor, returnPosition);
        }
        private void ApplyPosture(PostureState state)
        {
            if(state==PostureState.Standing)RestLookYaw=0;
            bool squat = state == PostureState.Squatting;
            if (!squat) walkingCrouch = false;
            bool crawl = state == PostureState.Crawling;
            if(Map.MapRules.Current.Network)controller.radius=crawl && Profile.ReachHeight<1.8f?.18f:standingRadius;
            controller.height = crawl ? CrawlingHeight : squat ? SquattingHeight : StandingHeight;
            controller.center = new Vector3(0, controller.height / 2, 0);
            controller.stepOffset = crawl ? CrawlingStep : standingStep;
            if (squat) Airborne = false;
            if (Body != null && !usesRiggedBody)
            {
                Body.localPosition = bodyGroundedLocalPosition;
            }
            if (Body != null)
                Body.localScale = Vector3.Scale(bodyBaseLocalScale, new Vector3(1, crawl ? (Map.MapRules.Current.Network && Profile.ReachHeight<1.8f ? .32f : .43f) : squat && !usesRiggedBody ? .56f : 1, 1));
            if (!squat && Seat != null)
            {
                // Stand up where the player was before sitting: the seat itself sits against the bowl.
                bool enabled = controller.enabled;
                controller.enabled = false;
                transform.SetPositionAndRotation(returnPosition, returnRotation);
                controller.enabled = enabled;
                Seat = null;
                GameplayLog.Stand(this, returnPosition);
            }
        }

        internal void RefreshVentPosture()
        {
            // A walking crouch can enter a lower passage even when the ceiling prevents standing.
            // Keep seated and toileting squats under their own posture controller.
            if (!Controlled || !controller.enabled || (posture.IsSquatting && !walkingCrouch) ||
                posture.IsResting || Aiming || Immobile || GaitFalling) return;
            if (MovementEffectRegistry.ForceCrawl(this))
            { posture.Set(PostureState.Crawling); return; }
            if (posture.IsCrawling && HasStandingClearance())
                posture.Set(PostureState.Standing);
        }

        internal void SetCrouching(bool crouching)
        {
            if (!Controlled || IsTraversing || Immobile || Stunned || GaitFalling || posture.IsResting || Seat != null) return;
            if (crouching && posture.State == PostureState.Standing)
            {
                walkingCrouch = true;
                posture.Set(PostureState.Squatting);
            }
            else if (!crouching && IsCrouching && HasStandingClearance()) posture.Set(PostureState.Standing);
        }

        public bool HasStandingClearance()
        {
            float radius = Mathf.Max(.01f, standingRadius - .01f);
            var feet = transform.position;
            var lower = feet + Vector3.up * (radius + .02f);
            var upper = feet + Vector3.up * (StandingHeight - radius);
            foreach (var hit in Physics.OverlapCapsule(lower, upper, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(transform) && !Physics.GetIgnoreCollision(controller, hit))
                    return false;
            return true;
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (hit == null || hit.collider == null) return;
            if (Mathf.Abs(hit.normal.y) < .5f) { blockedBy = hit.normal; blocker = hit.collider; }
            if (hit.rigidbody == null) return;
            var item = hit.collider.GetComponentInParent<Facility.Item>();
            if (item == null || item.IsPickedUp || item.Stored || item.IgnoresImpactBy(this)) return;
            var speed = item.CurrentVelocity.magnitude;
            if (speed < Network.Avatar.MinImpactSpeed) return;
            GetComponent<Network.Avatar>()?.ReportImpact(speed);
        }
    }
}
