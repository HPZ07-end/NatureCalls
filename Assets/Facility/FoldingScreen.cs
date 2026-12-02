using System.Collections.Generic;
using UnityEngine;

namespace NatureCalls.Facility
{
    public sealed class FoldingScreen : InteractableComponent, IInteractableProvider, ISharedFacilityState
    {
        [SerializeField] private ScreenSlide slide;
        private bool receivedSnapshot;
        public bool IsOpen { get; private set; }
        public bool IsMoving => slide.IsMoving;
        public int SharedEntryCount => 1;
        public override float Distance => Interaction.ReachDistance;
        public override Vector3 AimPoint => transform.position;
        public IEnumerable<IInteractable> Interactables { get { yield return this; } }

        public void SetSlide(ScreenSlide movement) => slide = movement;

        public override bool CanInteract(InteractionContext context) => Interaction.InReach(context, transform);
        public override string Prompt(InteractionContext context) => IsOpen ? "E  合拢屏风" : "E  拉开屏风";

        public override bool Perform(InteractionContext context)
        {
            if (!CanInteract(context)) return false;
            if (context.Online) return context.Requests != null && context.Requests.RequestInteract(this);
            SetOpen(!IsOpen);
            return true;
        }

        private void SetOpen(bool open, bool immediately = false)
        {
            IsOpen = open;
            slide.SetOpen(open, immediately);
        }

        public SharedFacilityValue ReadShared(int index) => new((ushort)(IsOpen ? 1 : 0));
        public void ApplyShared(int index, SharedFacilityValue value)
        {
            SetOpen(value.State != 0, immediately: !receivedSnapshot);
            receivedSnapshot = true;
        }
        public void ReleaseOwner(ulong clientId) { }
    }
}
