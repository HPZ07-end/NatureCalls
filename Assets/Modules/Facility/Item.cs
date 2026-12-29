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
        /// <summary>Has been in somebody's hand.</summary>
        internal bool Handled { get; private set; }
        /// <summary>Loose on the floor through nobody's doing: it stuns nobody and never blocks a placement.</summary>
        internal virtual bool Harmless => false;

        /// <summary>Takes such things out of the physics queries while somebody looks for room to put something down.</summary>
        internal readonly struct Aside : System.IDisposable
        {
            private readonly System.Collections.Generic.List<Collider> moved;
            private Aside(System.Collections.Generic.List<Collider> moved) => this.moved = moved;
            internal static Aside Begin()
            {
                var moved = new System.Collections.Generic.List<Collider>();
                foreach (var item in FindObjectsByType<PalaceItem>(FindObjectsSortMode.None))
                    if (item.Harmless && !item.Stored && item.TryGetComponent<Collider>(out var shape) && shape.enabled)
                    {
                        shape.enabled = false;
                        moved.Add(shape);
                    }
                return new Aside(moved);
            }
            public void Dispose() { foreach (var shape in moved) if (shape) shape.enabled = true; }
        }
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
        internal bool IgnoresImpactBy(Movement player) => Harmless || player != null && player == lastReleasedBy && Time.time < impactGraceUntil;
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
            if (this is Tasks.IPalaceTaskObject) Archive.ArchiveTracker.Local(player, "+" + Archive.ArchiveTracker.Key(this));
            else Archive.ArchiveTracker.Report(player, "+" + Archive.ArchiveTracker.Key(this));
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
            Handled = true;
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
            return ThrowWithVelocity(player, position, velocity);
        }

        public bool ThrowWithVelocity(Movement player, Vector3 position, Vector3 velocity)
        {
            if (player == null || PickedUpBy != player || !float.IsFinite(velocity.x) || !float.IsFinite(velocity.y) || !float.IsFinite(velocity.z)) return false;
            GraceImpactFrom(player);
            ApplySharedThrow(position, transform.rotation, velocity, true);
            GameplayLog.Throw(this, player, velocity);
            if (this is PalaceItem { Spec: { model: "Weight" } } && !Network.LobbyRoom.Current)
                Archive.ArchiveTracker.Report(player, "Weight");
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
            foreach (var avatar in FindObjectsByType<Network.Avatar>(FindObjectsSortMode.None))
            {
                var target = avatar.GetComponent<Movement>();
                if (!target || avatar.IsStunned || IgnoresImpactBy(target)) continue;
                var capsule = target.GetComponent<CharacterController>();
                if (!capsule) continue;
                // Remote controllers are disabled. Query the actual item shapes against their synced capsule.
                var scale = target.transform.lossyScale;
                float radius = capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
                var center = target.transform.TransformPoint(capsule.center);
                var offset = target.transform.up * Mathf.Max(0, capsule.height * Mathf.Abs(scale.y) * .5f - radius);
                foreach (var shape in Physics.OverlapCapsule(center - offset, center + offset, radius,
                             Physics.AllLayers, QueryTriggerInteraction.Ignore))
                {
                    if (shape.attachedRigidbody != body) continue;
                    avatar.ReportIncomingImpact(speed);
                    return;
                }
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (IsPickedUp || Stored || Map.MapRules.Current.Space ||
                !TryGetComponent<Rigidbody>(out var body) || body.isKinematic) return;
            var target = collision.collider.GetComponent<Movement>();
            if (!target || IgnoresImpactBy(target)) return;
            var speed = collision.relativeVelocity.magnitude;
            if (speed >= Network.Avatar.MinImpactSpeed && collision.contactCount > 0)
                target.GetComponent<Network.Avatar>()?.ReportIncomingImpact(speed);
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
