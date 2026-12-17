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

        // Picked up and used only through the left/right hand; no E option prompt.
        public override string Prompt(InteractionContext context) => "";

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
        }

        public void ReleaseTo(Vector3 position)
        {
            if (Installed) return;
            // Tool root pivot is on the floor and the model child is bottom-anchored.
            position.y = FloorY;
            ApplySharedRest(position, Quaternion.Euler(0, transform.eulerAngles.y, 0));
            Settle();
        }

        public void ResetToHome()
        {
            Installed = false;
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
