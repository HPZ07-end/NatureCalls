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

        private float FoldLevel
        {
            get
            {
                // Aligning the mat on its target lays it flat; displaced rugs remain partly folded.
                return IsInPlace ? 0f : InitialFoldLevel;
            }
        }

        string IPalaceTaskObject.ObjectId => ObjectId;

        internal bool Resting => !IsPickedUp && !Stored && !IsFollowing &&
            (!TryGetComponent<Rigidbody>(out var body) || body.isKinematic || body.IsSleeping());

        private bool IsInPlace => Resting &&
            Vector3.Distance(transform.position, TargetPosition) <= PositionTolerance &&
            Quaternion.Angle(transform.rotation, TargetRotation) <= RotationTolerance;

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
                case "Distance": value = Vector3.Distance(transform.position, TargetPosition); return true;
                case "Angle": value = Quaternion.Angle(transform.rotation, TargetRotation); return true;
                case "FoldLevel": value = FoldLevel; return true;
                case "PickedUp": value = IsPickedUp ? 1 : 0; return true;
                default: value = 0; return false;
            }
        }

        public override void ApplySharedThrow(Vector3 position, Quaternion rotation, Vector3 velocity, bool simulate)
        {
            // A pickup trigger cannot support the prop during a gravity release.
            if (TryGetComponent<BoxCollider>(out var shape)) shape.isTrigger = !simulate;
            base.ApplySharedThrow(position, rotation, velocity, simulate);
        }

        public void ResetTaskState()
        {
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
                var half = Vector3.Scale(GetComponent<BoxCollider>().size, transform.lossyScale) * .5f;
                return Mathf.Max(.78f, Mathf.Max(half.x, half.z) + .51f);
            }
        }

        public bool Place(Movement player)
        {
            if (player == null || PickedUpBy != player) return false;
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
            var clearance = Vector3.Max(half - Vector3.one * .008f, Vector3.one * .004f);
            if (Physics.CheckBox(position + yaw * center, clearance, yaw, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore)) return false;
            ApplySharedRest(position, yaw);
            Settle();
            return true;
        }
    }
}
