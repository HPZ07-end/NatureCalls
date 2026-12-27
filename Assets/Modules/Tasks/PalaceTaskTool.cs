using NatureCalls.Facility;
using UnityEngine;

namespace NatureCalls.Tasks
{
    /// <summary>Pickup item used by palace task interactions. ToolId is checked by task rules; an installed tool leaves the hand slot.</summary>
    public sealed class PalaceTaskTool : Item, IPalaceTaskObject
    {
        public string ObjectId;
        public string ToolId;
        public string DisplayName;
        public string[] OwnerTaskIds = System.Array.Empty<string>();
        public float FloorY;
        public Vector3 HomePosition;
        public Quaternion HomeRotation = Quaternion.identity;
        public bool HasHome;
        public bool Installed { get; private set; }
        private bool insideBin;
        internal void RevealBag()
        {
            insideBin = false;
            foreach (var part in GetComponentsInChildren<Renderer>(true)) part.forceRenderingOff = false;
        }

        private PlaceableItem support;
        private Vector3 supportOrigin;

        internal void RestOn(PlaceableItem table)
        {
            support = table;
            supportOrigin = table.transform.position;
        }

        // Task pickups use triggers, so PlaceableItem.ReleaseContents cannot see them.
        private void LateUpdate()
        {
            if (support == null || Installed || Stored || IsPickedUp || transform.position != HomePosition) return;
            if (!support.IsPickedUp && (support.transform.position-supportOrigin).sqrMagnitude < .0001f) return;
            ReleaseAt(transform.position,transform.rotation);
        }

        string IPalaceTaskObject.ObjectId => ObjectId;

        protected override void Awake()
        {
            base.Awake();
            if (!HasHome)
            {
                HomePosition = transform.position;
                HomeRotation = transform.rotation;
                HasHome = true;
            }
            if (string.IsNullOrEmpty(PromptLabel)) PromptLabel = "拾取" + DisplayName;
        }

        public override bool CanPickup(NatureCalls.Player.Movement player)
        {
            return !Installed && base.CanPickup(player);
        }

        public override bool CanPickupForHand(NatureCalls.Player.Movement player)
        {
            return !insideBin && !Installed && base.CanPickupForHand(player);
        }

        public bool InstallInto(Transform slot)
        {
            if (Installed) return false;
            Installed = true;
            ApplySharedRest(slot != null ? slot.position : transform.position, slot != null ? slot.rotation : transform.rotation);
            Settle();
            Hide();
            return true;
        }

        public override void ApplySharedThrow(Vector3 position, Quaternion rotation, Vector3 velocity, bool simulate)
        {
            // The pickup trigger alone would fall straight through the floor.
            // Only the peer simulating the throw should resolve contacts.
            if (TryGetComponent<Collider>(out var shape)) shape.isTrigger = !simulate;
            base.ApplySharedThrow(position, rotation, velocity, simulate);
            if (simulate)
            {
                // A stored tool already has a kinematic body at its shelf position.
                var body = GetComponent<Rigidbody>();
                body.position = position;
                body.rotation = rotation;
            }
        }

        public void ReleaseTo(Vector3 position)
        {
            if (Installed) return;
            position.y = FloorY; // The authored model is bottom-anchored.
            ApplySharedRest(position, Quaternion.Euler(0, transform.eulerAngles.y, 0));
            Settle();
        }

        /// <summary>Lays the tool on a surface instead of the floor.</summary>
        internal void PutAt(Vector3 position)
        {
            if (Installed) return;
            ApplySharedRest(position, HomeRotation);
            Settle();
        }

        public void ResetToHome()
        {
            Installed = false;
            insideBin = ToolId == "bag_full";
            foreach (var part in GetComponentsInChildren<Renderer>(true)) part.forceRenderingOff = insideBin;
            if (!HasHome)
            {
                HomePosition = transform.position;
                HomeRotation = transform.rotation;
                HasHome = true;
            }
            ApplySharedRest(HomePosition, HomeRotation);
            if (PickupContainer) transform.SetParent(PickupContainer.transform, true);
            Settle();
        }

        private void Settle()
        {
            var body = GetComponent<Rigidbody>();
            if (body != null) body.interpolation = RigidbodyInterpolation.None;
            Physics.SyncTransforms();
        }

        private void Hide()
        {
            foreach (var renderer in GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
            foreach (var collider in GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        }

        public void ResetTaskState() => ResetToHome();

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
                case "Installed": value = Installed ? 1 : 0; return true;
                case "Held": value = IsPickedUp ? 1 : 0; return true;
                case "OnTable": value = Installed || IsPickedUp ? 0 : 1; return true;
                default: value = 0; return false;
            }
        }
    }
}
