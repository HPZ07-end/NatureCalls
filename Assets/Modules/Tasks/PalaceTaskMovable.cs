using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Tasks
{
    /// <summary>Physically carried item whose task state is read from its actual scene transform.</summary>
    public sealed class PalaceTaskMovable : Item, IPlaceableItem, IPalaceTaskObject
    {
        public string ObjectId;
        public string DisplayName;
        public string[] OwnerTaskIds = System.Array.Empty<string>();
        public float FloorY;
        public Vector3 HomePosition;
        public Quaternion HomeRotation = Quaternion.identity;
        public bool HasHome;
        public Vector3 TargetPosition;
        public Quaternion TargetRotation = Quaternion.identity;
        [Min(.01f)] public float PositionTolerance = .35f;
        [Min(.1f)] public float RotationTolerance = 20f;
        public bool FloorOnly = true;
        public float InitialFoldLevel;
        public float FoldThreshold;

        public Transform Source;
        private FurnitureSeat seat;
        private PlaceableItem decoration;
        private Pose authored;
        private Transform authoredParent;
        public Item PhysicalItem => decoration ? decoration : this;
        private bool assigned;

        internal void Reuse(Transform source)
        {
            if (source.TryGetComponent(out decoration))
            {
                // Leave pickup, placement and network ownership on the authored item.
                FloorY = 1.8f;
                authored = new Pose(source.position, source.rotation);
                authoredParent = source.parent;
                bool vase = ObjectId == "ha06_vase";
                TargetPosition = HomePosition = new Vector3(vase ? -.41f : .41f, vase ? 2.37f : 2.38f, 14.65f);
                TargetRotation = Quaternion.identity;
                HomeRotation = TargetRotation * Quaternion.Euler(0, 90, 0);
                HasHome = true;
                GetComponent<BoxCollider>().enabled = false;
                return;
            }
            seat = source.GetComponent<FurnitureSeat>();
            TargetRotation = source.rotation;
            TargetPosition = new Vector3(source.position.x, FloorY, source.position.z);
            // Grab the exposed rug edge. Its centre may sit underneath a bed or a cabinet.
            if (!seat) TargetPosition += ObjectId == "be06_carpet" ? Vector3.right * 1.8f : Vector3.back * .48f;
            transform.SetPositionAndRotation(TargetPosition, TargetRotation);
            source.SetParent(transform, true);
            if (seat && seat.Shape is BoxCollider body)
            {
                var trigger = GetComponent<BoxCollider>();
                trigger.center = transform.InverseTransformPoint(body.transform.TransformPoint(body.center));
                trigger.size = Vector3.Scale(body.size, body.transform.lossyScale);
            }
            HomePosition = TargetPosition - (seat ? source.forward * .63f : Vector3.forward * .52f);
            HomeRotation = TargetRotation * Quaternion.Euler(0, seat ? (ObjectId.EndsWith("_a") ? 28 : -28) : 8, 0);
            HasHome = true;
        }

        private void RestDecoration(Vector3 position, Quaternion rotation)
        {
            decoration.ApplySharedRest(position, rotation);
            // A task reset is not a pickup. Retain the original room and hierarchy-based references.
            decoration.transform.SetParent(authoredParent, true);
        }

        internal void Present(bool active)
        {
            if (!Source)
            {
                if (!active && !Stored) Store(HomePosition);
                return;
            }
            if (decoration)
            {
                if (active != assigned && !decoration.IsPickedUp && NatureCalls.Network.Facilities.Current == null)
                    RestDecoration(active ? HomePosition : authored.position, active ? HomeRotation : authored.rotation);
                assigned = active;
                return;
            }
            assigned = active;
            if (!active && (!seat || !seat.IsUsed))
                ApplySharedRest(TargetPosition, TargetRotation);
            GetComponent<BoxCollider>().enabled = active && !IsPickedUp;
        }

        // Aiming at the cushion still selects the normal sit action. Aim higher to carry the chair.
        public override Vector3 AimPoint => seat ? seat.Anchor.position + Vector3.up * .47f : base.AimPoint;
        internal FurnitureSeat SeatAt(Ray ray)
        {
            if (!seat) return null;
            var delta = seat.Anchor.position - ray.origin;
            return Vector3.Dot(delta, ray.direction) > 0 && Vector3.Cross(delta, ray.direction).sqrMagnitude < .04f
                ? seat : null;
        }

        public override bool CanPickupForHand(Movement player) =>
            !decoration && (!Source || assigned && (!seat || !seat.IsUsed && !IsInPlace)) && base.CanPickupForHand(player);

        private float FoldLevel
        {
            get
            {
                // Aligning the mat on its target lays it flat; displaced rugs remain partly folded.
                return IsInPlace ? 0f : InitialFoldLevel;
            }
        }

        string IPalaceTaskObject.ObjectId => ObjectId;

        internal bool Resting => !PhysicalItem.IsPickedUp && !PhysicalItem.Stored && !PhysicalItem.IsFollowing &&
            (!PhysicalItem.TryGetComponent<Rigidbody>(out var body) || body.isKinematic || body.IsSleeping());

        private bool IsInPlace => Resting &&
            Vector3.Distance(PhysicalItem.transform.position, TargetPosition) <= PositionTolerance &&
            Quaternion.Angle(PhysicalItem.transform.rotation, TargetRotation) <= RotationTolerance;

        protected override void Awake()
        {
            base.Awake();
            if (!HasHome)
            {
                HomePosition = transform.position;
                HomeRotation = transform.rotation;
                HasHome = true;
            }
            if (string.IsNullOrEmpty(PromptLabel)) PromptLabel = "搬起" + DisplayName;
        }

        public bool OwnedBy(string taskId)
        {
            if (OwnerTaskIds == null) return false;
            for (int i = 0; i < OwnerTaskIds.Length; i++)
                if (OwnerTaskIds[i] == taskId) return true;
            return false;
        }

        public bool TryReadTaskField(string field, out float value)
        {
            switch (field)
            {
                case "InPlace": value = IsInPlace ? 1 : 0; return true;
                case "Distance": value = Vector3.Distance(PhysicalItem.transform.position, TargetPosition); return true;
                case "Angle": value = Quaternion.Angle(PhysicalItem.transform.rotation, TargetRotation); return true;
                case "FoldLevel": value = FoldLevel; return true;
                case "PickedUp": value = PhysicalItem.IsPickedUp ? 1 : 0; return true;
                default: value = 0; return false;
            }
        }

        public override void ApplySharedThrow(Vector3 position, Quaternion rotation, Vector3 velocity, bool simulate)
        {
            // A pickup trigger cannot support the prop during a gravity release.
            if (TryGetComponent<BoxCollider>(out var shape)) shape.isTrigger = seat || !simulate;
            base.ApplySharedThrow(position, rotation, velocity, simulate);
        }

        public void ResetTaskState()
        {
            if (decoration)
            {
                if (assigned && NatureCalls.Network.Facilities.Current == null)
                    RestDecoration(HomePosition, HomeRotation);
                return;
            }
            if (seat && seat.IsUsed) return;
            if (!HasHome)
            {
                HomePosition = transform.position;
                HomeRotation = transform.rotation;
                HasHome = true;
            }
            ApplySharedRest(HomePosition, HomeRotation);
            Settle();
        }

        private void Settle()
        {
            var body = GetComponent<Rigidbody>();
            if (body != null) body.interpolation = RigidbodyInterpolation.None;
            Physics.SyncTransforms();
        }

        // Same physical placement contract as PlaceableItem, kept separate so the existing Palace prop
        // regression suite only enumerates the original authored props.
        internal float PlacementDistance
        {
            get
            {
                var half = Vector3.Scale(PhysicalItem.GetComponent<BoxCollider>().size, PhysicalItem.transform.lossyScale) * .5f;
                if (decoration) return Mathf.Max(.78f, half.z + .51f);
                return Mathf.Max(.78f, Mathf.Max(half.x, half.z) + .51f);
            }
        }

        public bool Place(Movement player)
        {
            if (player == null || PickedUpBy != player) return false;
            using var aside = Aside.Begin();
            var shape = GetComponent<BoxCollider>();
            if (shape == null) return false;
            var yaw = Quaternion.Euler(0, player.transform.eulerAngles.y, 0);
            var half = Vector3.Scale(shape.size, transform.lossyScale) * .5f;
            var center = Vector3.Scale(shape.center, transform.lossyScale);
            var ahead = yaw * Vector3.forward;
            var position = player.transform.position + ahead * PlacementDistance;
            var ray = new Ray(position + Vector3.up * (FloorOnly ? .28f : 1.24f), Vector3.down);
            if (!Physics.Raycast(ray, out var surface, FloorOnly ? .54f : 1.5f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) || surface.normal.y < .95f || surface.collider.GetComponentInParent<Movement>() != null)
                return false;
            var floor = surface.point;
            position.y = floor.y - center.y + half.y + .006f;
            if (Source && !seat && Vector3.Distance(position, TargetPosition) <= PositionTolerance &&
                Quaternion.Angle(yaw, TargetRotation) <= RotationTolerance)
            {
                ApplySharedRest(TargetPosition, TargetRotation);
                Settle();
                return true;
            }
            var clearance = Vector3.Max(half - Vector3.one * .008f, Vector3.one * .004f);
            if (Physics.CheckBox(position + yaw * center, clearance, yaw, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore)) return false;
            ApplySharedRest(position, yaw);
            Settle();
            return true;
        }
    }
}
