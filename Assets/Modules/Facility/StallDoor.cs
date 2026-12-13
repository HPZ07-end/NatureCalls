using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Facility
{
    public enum StallDoorState
    {
        Open,
        Closed,
        Locked
    }

    [DisallowMultipleComponent]
    public sealed class StallDoor : InteractableComponent, ISharedFacilityState, IInteractableProvider
    {
        [Min(.1f)] public float InteractionDistance = 1.5f;
        [Range(-120, 120)] public float OpenAngle = 95f;
        public Transform DoorLeaf;
        public Transform DoorColliderPivot;
        [SerializeField] private StallDoorState initialState = StallDoorState.Closed;
        public StallDoorState State { get; private set; }
        public int SharedEntryCount => 1;
        public SharedFacilityValue ReadShared(int index) => new SharedFacilityValue((byte)State);
        public void ApplyShared(int index, SharedFacilityValue value) => ApplySharedState((StallDoorState)value.State);
        public void ReleaseOwner(ulong clientId) { }

        private Quaternion leafClosedRotation;
        private Quaternion colliderClosedRotation;
        // The stall's footprint in its own space, measured with the door closed.
        private Bounds footprint;

        /// <summary>The stall's toilet, or null.</summary>
        public Toilet Toilet { get; private set; }
        public System.Collections.Generic.IEnumerable<IInteractable> Interactables { get { yield return this; } }

        private void Awake()
        {
            if (DoorLeaf == null || DoorColliderPivot == null)
            {
                enabled = false;
                Debug.LogError($"STALL_DOOR_INVALID|stall={name}|leaf={DoorLeaf != null}|colliderPivot={DoorColliderPivot != null}");
                return;
            }
            leafClosedRotation = DoorLeaf.localRotation;
            colliderClosedRotation = DoorColliderPivot.localRotation;
            Toilet = GetComponentInChildren<Toilet>(true);
            footprint = LocalFootprint();
            depthAxis = DepthAxis();
            AddAimPanel();
            SetState(initialState);
            ApplyDoorRotation();
        }

        public bool CanInteract(Movement player)
        {
            if (!enabled || player == null) return false;
            // A seated player is deliberately allowed to operate the door from anywhere in this
            // stall. In the map modules the bowl is farther than InteractionDistance from the
            // hinge, and the gameplay contract requires a player on the toilet to close, lock,
            // and reopen their own door. Contains also prevents selecting a neighbouring stall.
            return Contains(player) || Vector3.Distance(player.transform.position, DoorColliderPivot.position) <= InteractionDistance;
        }

        public bool IsInside(Movement player)
        {
            if (player == null || DoorLeaf == null) return false;
            // In front of the door plane, on the toilet's side (along the stall's depth axis).
            return Vector3.Dot(player.transform.position - DoorLeaf.position, depthAxis) > .05f;
        }

        /// <summary>
        /// Whether the player stands inside this stall: behind the door and within the stall's walls.
        /// Unlike distance, this cannot pick a neighbouring stall.
        /// </summary>
        public bool Contains(Movement player)
        {
            if (!enabled || player == null || !IsInside(player)) return false;
            var local = transform.InverseTransformPoint(player.transform.position);
            return local.x >= footprint.min.x && local.x <= footprint.max.x &&
                local.y >= footprint.min.y - .2f && local.y <= footprint.max.y + .15f &&
                local.z >= footprint.min.z && local.z <= footprint.max.z;
        }

        /// <summary>The stall that contains the player, or null.</summary>
        public static StallDoor Containing(Movement player)
        {
            foreach (var door in FindObjectsByType<StallDoor>(FindObjectsSortMode.None))
                if (door.Contains(player)) return door;
            return null;
        }

        private Vector3 depthAxis = Vector3.forward;
        /// <summary>
        /// The stall axis pointing from the door into the stall. Usually the local +Z, but imported stalls (Map3, from
        /// Blender) are rotated, so pick the stall axis that best matches the horizontal door-to-toilet direction.
        /// </summary>
        private Vector3 DepthAxis()
        {
            var inside = Toilet != null ? Toilet.transform.position : transform.TransformPoint(footprint.center);
            var toward = Vector3.ProjectOnPlane(inside - DoorLeaf.position, Vector3.up);
            if (toward.sqrMagnitude < .0001f) return transform.forward;
            Vector3 best = transform.forward; float score = -1;
            foreach (var axis in new[] { transform.right, transform.up, transform.forward })
            {
                float dot = Vector3.Dot(axis, toward.normalized);
                if (Mathf.Abs(dot) > score) { score = Mathf.Abs(dot); best = dot >= 0 ? axis : -axis; }
            }
            return best;
        }

        private Bounds LocalFootprint()
        {
            var bounds = new Bounds();
            bool first = true;
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                var world = renderer.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = transform.InverseTransformPoint(new Vector3(
                        (corner & 1) == 0 ? world.min.x : world.max.x,
                        (corner & 2) == 0 ? world.min.y : world.max.y,
                        (corner & 4) == 0 ? world.min.z : world.max.z));
                    if (first) { bounds = new Bounds(point, Vector3.zero); first = false; }
                    else bounds.Encapsulate(point);
                }
            }
            return bounds;
        }

        // The crosshair selects the door by its leaf, not by the whole stall (partitions, toilet, occupancy volume).
        public override Transform Target => DoorLeaf != null ? DoorLeaf : transform;
        // The solid blocker lives on DoorColliderPivot, outside the leaf: aiming anywhere on the door must count.
        public override bool Owns(Transform hit) => base.Owns(hit) || (DoorColliderPivot != null && (hit == DoorColliderPivot || hit.IsChildOf(DoorColliderPivot)));
        public override float Distance => InteractionDistance;
        public override Vector3 AimPoint => aimPanel != null ? aimPanel.bounds.center : DoorLeaf != null ? DoorLeaf.position : transform.position;

        // The blocking collider is switched off while the door is open (it would narrow the doorway), which left an
        // open door with nothing for the crosshair to hit, so E could not close it. A trigger box over the visible
        // leaf rotates with it: always aimable, never in the way.
        private BoxCollider aimPanel;
        private void AddAimPanel()
        {
            if (DoorLeaf == null || DoorLeaf == transform) return;
            var renderers = DoorLeaf.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;
            var local = new Bounds(); bool first = true;
            foreach (var renderer in renderers)
            {
                var b = renderer.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = DoorLeaf.InverseTransformPoint(new Vector3((corner & 1) == 0 ? b.min.x : b.max.x, (corner & 2) == 0 ? b.min.y : b.max.y, (corner & 4) == 0 ? b.min.z : b.max.z));
                    if (first) { local = new Bounds(point, Vector3.zero); first = false; } else local.Encapsulate(point);
                }
            }
            var go = new GameObject("Door aim panel");
            go.transform.SetParent(DoorLeaf, false);
            aimPanel = go.AddComponent<BoxCollider>();
            aimPanel.isTrigger = true; aimPanel.center = local.center; aimPanel.size = Vector3.Max(local.size, Vector3.one * .02f);
        }
        public override bool CanInteract(InteractionContext context) => CanInteract(context.Player);
        public override string Prompt(InteractionContext context) => RoleRegistry.IsSaboteur(context.Player) && State != StallDoorState.Open && Toilet != null && Toilet.IsOccupied ? "E  敲门" : State == StallDoorState.Open ? "E  关门" : State == StallDoorState.Locked ? "E  开门" : "E  开门";
        public override bool Perform(InteractionContext context)
        {
            if (RoleRegistry.IsSaboteur(context.Player) && State != StallDoorState.Open && Toilet != null && Toilet.IsOccupied)
            {
                if (context.Online) return context.Requests != null && context.Requests.RequestInteract(this);
                if (!Cooldown.Claim(context.Player, this, 8f)) return false;
                BodyEvents.Knock(Toilet.Occupant); return true;
            }
            if (context.Online) return context.Requests != null && context.Requests.RequestDoor(this);
            return Interact(context.Player);
        }

        public bool Interact(Movement player)
        {
            if (!CanInteract(player)) return false;
            var inside = IsInside(player);
            switch (State)
            {
                case StallDoorState.Open:
                    SetState(StallDoorState.Closed);
                    break;
                case StallDoorState.Closed:
                    SetState(inside ? StallDoorState.Locked : StallDoorState.Open);
                    break;
                case StallDoorState.Locked:
                    if (inside) SetState(StallDoorState.Open);
#if UNITY_EDITOR
                    else Debug.Log($"STALL_DOOR_LOCK_BLOCKED|stall={name}|player={player.name}|inside=False");
#endif
                    break;
            }
#if UNITY_EDITOR
            Debug.Log($"STALL_DOOR_INTERACT_OK|stall={name}|player={player.name}|inside={inside}|state={State}");
#endif
            return true;
        }

        // The host validates Interact; peers only apply its resulting state.
        public void ApplySharedState(StallDoorState value)
        {
            if (enabled && State != value) SetState(value);
        }

        private void SetState(StallDoorState value)
        {
            State = value;
            if (!Map.MapRules.Current.InteractionChoices) ApplyDoorRotation();
            // An open leaf is already visually out of the way. Keeping its box collider active can still
            // block the narrow doorway, even after the panel has swung alongside the partition.
            var blocker = DoorColliderPivot.GetComponent<Collider>();
            if (blocker != null) blocker.enabled = value != StallDoorState.Open;
            Physics.SyncTransforms();
        }

        private Quaternion DoorOffset => State == StallDoorState.Open ? Quaternion.Euler(0, OpenAngle, 0) : Quaternion.identity;
        private void ApplyDoorRotation()
        {
            DoorLeaf.localRotation = leafClosedRotation * DoorOffset;
            DoorColliderPivot.localRotation = colliderClosedRotation * DoorOffset;
        }

        private void Update()
        {
            if (!Map.MapRules.Current.InteractionChoices) return;
            float degrees = 310f * Time.deltaTime;
            var offset = DoorOffset;
            DoorLeaf.localRotation = Quaternion.RotateTowards(DoorLeaf.localRotation, leafClosedRotation * offset, degrees);
            DoorColliderPivot.localRotation = Quaternion.RotateTowards(DoorColliderPivot.localRotation, colliderClosedRotation * offset, degrees);
        }
    }
}
