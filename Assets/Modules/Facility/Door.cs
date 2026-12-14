using System.Collections.Generic;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Facility
{
    // Room doors share the existing interaction and server-authoritative facility contracts.
    // StallDoor retains the separate stall locking rules.
    public sealed class Door : InteractableComponent, ISharedState, IInteractableProvider
    {
        public Transform Leaf;
        public BoxCollider Panel;
        public float OpenAngle = 90;
        public bool InitiallyOpen;
        [Tooltip("Keep the panel solid while open when its full motion should block players.")]
        public bool SolidWhenOpen;
        public bool IsOpen { get; private set; }
        public int SharedEntryCount => 1;
        public IEnumerable<IInteractable> Interactables { get { yield return this; } }
        public override Transform Target => Leaf;
        public override Vector3 AimPoint => Panel.bounds.center;

        private void Awake()
        {
            SetOpen(InitiallyOpen);
            ApplyRotation();
        }

        private Quaternion TargetRotation => Quaternion.Euler(0, IsOpen ? OpenAngle : 0, 0);
        private void ApplyRotation() => Leaf.localRotation = TargetRotation;
        private void Update()
        {
            if (Map.MapRules.Current.InteractionChoices)
                Leaf.localRotation = Quaternion.RotateTowards(Leaf.localRotation, TargetRotation, 310f * Time.deltaTime);
        }

        public override bool CanInteract(InteractionContext context)
        {
            if (context.Player == null || Panel == null) return false;
            var origin = context.Player.ViewOrigin;
            return Vector3.Distance(origin, Panel.ClosestPoint(origin)) <= Distance;
        }

        public override string Prompt(InteractionContext context) => IsOpen ? "E  关门" : "E  开门";
        public override bool Perform(InteractionContext context)
        {
            if (!CanInteract(context)) return false;
            if (context.Online) return context.Requests != null && context.Requests.RequestInteract(this);
            SetOpen(!IsOpen);
            return true;
        }

        public void SetOpen(bool value)
        {
            IsOpen = value;
            // Leaf is a dedicated hinge pivot: identity is its authored closed pose.
            if (!Map.MapRules.Current.InteractionChoices) ApplyRotation();
            // Match StallDoor: an open leaf remains a ray target without narrowing the passage.
            Panel.isTrigger = value && !SolidWhenOpen;
            Physics.SyncTransforms();
        }

        public SharedFacilityValue ReadShared(int index) => new((ushort)(IsOpen ? 1 : 0));
        public void ApplyShared(int index, SharedFacilityValue value) => SetOpen(value.State != 0);
        public void ReleaseOwner(ulong clientId) { }
    }
}
