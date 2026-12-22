using NatureCalls.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NatureCalls.Facility
{
    [DisallowMultipleComponent]
    public abstract class Item : InteractableComponent
    {
        private Scene mapScene;
        protected virtual void Awake() { mapScene = gameObject.scene; if(GetComponent<HeldItemVisual>()==null)gameObject.AddComponent<HeldItemVisual>(); }
        private void Detach()
        {
            transform.SetParent(null, true);
            if (mapScene.IsValid() && mapScene.isLoaded && gameObject.scene != mapScene)
                SceneManager.MoveGameObjectToScene(gameObject, mapScene);
        }
        public const int CarryCapacityPerPlayer = 2;
        public virtual int RemainingUses => -1;
        public bool Stored { get; private set; }
        public void Store(Vector3 position)
        {
            ApplySharedRest(position, transform.rotation);
            Stored = true;
            foreach (var renderer in GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
            foreach (var collider in GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        }
        public void Take(Movement player)
        {
            if (player == null) return;
            var hand = player.ActiveHand;
            if (FindInSlot(player, hand) != null) hand = hand == HandSide.Left ? HandSide.Right : HandSide.Left;
            if (FindInSlot(player, hand) == null) Take(player, hand);
        }
        public void Take(Movement player, HandSide hand) { Stored = false; ApplySharedPickup(player, hand); }

        [Min(.1f)] public float InteractionDistance = 1.5f;
        public string PromptLabel;
        [Min(0)] public float PickupHeightOffset;
        [Tooltip("Check the standing reach of the character above this item's room floor.")]
        public Transform StandingReachFloor;
        public HingedContainer PickupContainer;
        [Min(.1f)] public float ThrowSpeed = 4f;
        [Min(0)] public float ThrowUpwardSpeed = 1.5f;
        public Movement PickedUpBy { get; private set; }
        /// <summary>Which hand slot carries this item. Meaningful only while <see cref="PickedUpBy"/> is set.</summary>
        public HandSide HeldSide { get; private set; } = HandSide.Right;
        /// <summary>True while this peer only shows a roll that another player's machine is simulating.</summary>
        public bool IsFollowing { get; private set; }
        private Vector3 followPosition, followVelocity;
        private Quaternion followRotation;
        private float followReceived;
        public bool IsPickedUp => PickedUpBy != null;
        private Movement lastReleasedBy;
        private float impactGraceUntil;
        internal bool IgnoresImpactBy(Movement player) => player != null && player == lastReleasedBy && Time.time < impactGraceUntil;
        internal void GraceImpactFrom(Movement player) { lastReleasedBy = player; impactGraceUntil = Time.time + .2f; }
        /// <summary>Current rigidbody or replicated flight speed, used by the player hit check.</summary>
        public Vector3 CurrentVelocity
        {
            get
            {
                if (IsFollowing) return followVelocity;
                var body = GetComponent<Rigidbody>();
                return body != null && !body.isKinematic ? body.linearVelocity : Vector3.zero;
            }
        }
        protected virtual Vector3 PickupPosition => transform.position;

        public virtual bool CanPickup(Movement player) => CanPickupForHand(player) && CountCarriedBy(player) < CarryCapacityPerPlayer;

        /// <summary>Pickup conditions for the unified active-hand E slots; capacity is per slot instead of one global slot.</summary>
        public virtual bool CanPickupForHand(Movement player) => !Stored && RemainingUses != 0 && !IsPickedUp && player != null &&
            (PickupContainer == null || !transform.IsChildOf(PickupContainer.transform) || PickupContainer.IsOpen) &&
            Vector3.Distance(player.transform.position + Vector3.up * PickupHeightOffset, PickupPosition) <= InteractionDistance &&
            CanReachHeight(player);

        private bool CanReachHeight(Movement player)
        {
            if (StandingReachFloor == null) return true;
            var height = transform.position.y - StandingReachFloor.position.y;
            if (height <= player.Profile.ReachHeight) return true;
            if (player.GetComponent<Posture>().State != PostureState.Standing) return false;
            return StepStool.FindSupport(player, out var top) &&
                transform.position.y - top <= player.Profile.ReachHeight;
        }

        public static int CountCarriedBy(Movement player)
        {
            if (player == null) return 0;
            var count = 0;
            foreach (var roll in FindObjectsByType<Item>(FindObjectsSortMode.None))
                if (roll.PickedUpBy == player) count++;
            return count;
        }

        public static Item FindCarriedBy(Movement player)
        {
            if (player == null) return null;
            Item other = null;
            foreach (var roll in FindObjectsByType<Item>(FindObjectsSortMode.None))
                if (roll.PickedUpBy == player)
                {
                    if (roll.HeldSide == player.ActiveHand) return roll;
                    other ??= roll;
                }
            return other;
        }

        public static Item FindInSlot(Movement player, HandSide hand)
        {
            if (player == null) return null;
            foreach (var item in FindObjectsByType<Item>(FindObjectsSortMode.None))
                if (item.PickedUpBy == player && item.HeldSide == hand) return item;
            return null;
        }

        public override float Distance => InteractionDistance;
        public override bool CanInteract(InteractionContext context) => CanPickup(context.Player) && FindInSlot(context.Player, context.Hand) == null;
        public override string Prompt(InteractionContext context) => string.IsNullOrEmpty(PromptLabel) ? (this is PaperRoll ? "E  拾取卷纸" : "E  拾取") : "E  " + PromptLabel;
        public override bool Perform(InteractionContext context) => context.Online ? context.Requests != null && context.Requests.RequestPickup(this, context.Hand) : Pickup(context.Player, context.Hand);

        public bool Pickup(Movement player) => Pickup(player, player == null ? HandSide.Right : player.ActiveHand);

        public bool Pickup(Movement player, HandSide hand)
        {
            if (!CanPickup(player) || FindInSlot(player, hand) != null) return false;
            ApplySharedPickup(player, hand);
            GameplayLog.Pickup(this, player);
            return true;
        }

        // Applied after the server has validated the pickup. Repeating a snapshot is safe.
        public void ApplySharedPickup(Movement player) =>
            ApplySharedPickup(player, player == null ? HandSide.Right : player.ActiveHand);
        public void ApplySharedPickup(Movement player, HandSide hand)
        {
            if (player == null || PickedUpBy == player && HeldSide == hand) return;
            if (Map.MapRules.Current.Palace && this is PlaceableItem { FloorOnly:true } support)
                support.ReleaseContents();
            Stored = false;
            PickedUpBy = player;
            HeldSide = hand;
            IsFollowing = false;
            var body = GetComponent<Rigidbody>();
            if (body != null)
            {
                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
                body.isKinematic = true;
                body.useGravity = false;
            }
            // Hidden carried items stay in their map scene; player despawn must not destroy them.
            Detach();
            foreach (var renderer in GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
            foreach (var collider in GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        }

        public bool Throw(Movement player, Vector3 direction)
        {
            if (player == null || PickedUpBy != player) return false;
            var forward = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
            if (forward.sqrMagnitude < .01f) forward = player.transform.forward;

            var position = player.transform.position + Vector3.up + forward * .65f;
            var velocity = forward * ThrowSpeed + Vector3.up * ThrowUpwardSpeed;
            GraceImpactFrom(player);
            ApplySharedThrow(position, transform.rotation, velocity, true);
            GameplayLog.Throw(this, player, velocity);
            return true;
        }

        public bool ThrowWithVelocity(Movement player, Vector3 position, Vector3 velocity)
        {
            if (player == null || PickedUpBy != player || !float.IsFinite(velocity.x) || !float.IsFinite(velocity.y) || !float.IsFinite(velocity.z)) return false;
            GraceImpactFrom(player);
            ApplySharedThrow(position, transform.rotation, velocity, true);
            GameplayLog.Throw(this, player, velocity);
            return true;
        }

        public bool Drop(Movement player, Vector3 position, Vector3 velocity = default)
        {
            if (player == null || PickedUpBy != player) return false;
            GraceImpactFrom(player);
            ApplySharedThrow(position, transform.rotation, velocity, true);
            return true;
        }

        /// <summary>
        /// Shows a roll in flight on another player's machine: kinematic here, eased toward the latest report and
        /// extrapolated along its arc between reports, so it moves smoothly instead of jumping every update.
        /// </summary>
        public void FollowShared(Vector3 position, Quaternion rotation, Vector3 velocity)
        {
            if (!IsFollowing)
            {
                ApplySharedThrow(position, rotation, Vector3.zero, false);
                // This peer moves the transform itself; Rigidbody interpolation would fight it.
                GetComponent<Rigidbody>().interpolation = RigidbodyInterpolation.None;
            }
            IsFollowing = true;
            followPosition = position;
            followRotation = rotation;
            followVelocity = velocity;
            followReceived = Time.time;
        }

        // Release into the existing authority-owned gravity simulation. Snapshot application stays kinematic.
        public void ReleaseAt(Vector3 position, Quaternion rotation)
        {
            ApplySharedThrow(position, rotation, Vector3.zero, true);
            var shared = Network.Facilities.Current;
            if (shared != null && shared.IsServer) shared.TrackFallingItem(this);
        }

        /// <summary>Places a roll that has come to rest after a throw.</summary>
        public void ApplySharedRest(Vector3 position, Quaternion rotation)
        {
            ApplySharedThrow(position, rotation, Vector3.zero, false);
        }

        private void Update()
        {
            if (!IsFollowing) { CheckMovingImpact(); return; }
            var elapsed = Mathf.Min(Time.time - followReceived, .15f);
            var predicted = followPosition + followVelocity * elapsed + .5f * Physics.gravity * elapsed * elapsed;
            var blend = 1 - Mathf.Exp(-20 * Time.deltaTime);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, predicted, blend), Quaternion.Slerp(transform.rotation, followRotation, blend));
        }

        private void CheckMovingImpact()
        {
            if (PickedUpBy != null || Stored || Map.MapRules.Current.Space) return;
            var body = GetComponent<Rigidbody>();
            if (body == null || body.isKinematic || body.IsSleeping()) return;
            float speed = body.linearVelocity.magnitude;
            if (speed < Network.Avatar.MinImpactSpeed) return;
            var shapes = GetComponentsInChildren<Collider>(true);
            if (shapes.Length == 0) return;
            var bounds = shapes[0].bounds;
            for (int i = 1; i < shapes.Length; i++) bounds.Encapsulate(shapes[i].bounds);
            foreach (var avatar in FindObjectsByType<Network.Avatar>(FindObjectsSortMode.None))
            {
                var target = avatar.GetComponent<Movement>();
                var controller = target != null ? target.GetComponent<CharacterController>() : null;
                if (controller == null || avatar.IsStunned || IgnoresImpactBy(target)) continue;
                var feet = target.transform.position;
                float radius = controller.radius;
                float height = Mathf.Max(controller.height, radius * 2f);
                var axisPoint = new Vector3(bounds.center.x, Mathf.Clamp(feet.y + height * .55f, feet.y + radius, feet.y + height - radius), bounds.center.z);
                var closest = bounds.ClosestPoint(axisPoint);
                float clearance = radius + .075f;
                if ((closest - axisPoint).sqrMagnitude > clearance * clearance) continue;
                avatar.ReportIncomingImpact(speed);
                break;
            }
        }

        public virtual void ApplySharedThrow(Vector3 position, Quaternion rotation, Vector3 velocity, bool simulate)
        {
            Stored = false;
            PickedUpBy = null;
            HeldSide = HandSide.Right;
            IsFollowing = false;
            Detach();
            transform.SetPositionAndRotation(position, rotation);
            foreach (var renderer in GetComponentsInChildren<Renderer>(true)) renderer.enabled = true;
            foreach (var collider in GetComponentsInChildren<Collider>(true)) collider.enabled = true;

            var body = GetComponent<Rigidbody>();
            if (body == null) body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = !simulate;
            body.useGravity = simulate;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = simulate ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.ContinuousSpeculative;
            if (simulate) body.linearVelocity = velocity;
        }
    }
}
