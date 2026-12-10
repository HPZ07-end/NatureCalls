using System.Collections.Generic;
using UnityEngine;

namespace NatureCalls.Facility
{
    public sealed class WaterValve : InteractableComponent, ISharedFacilityState, IInteractableProvider
    {
        public Pipe Pipe;
        public Renderer Indicator;
        public bool Open { get; private set; } = true;
        public override float Distance => Interaction.ReachDistance;
        public int SharedEntryCount => 1;
        public IEnumerable<IInteractable> Interactables { get { yield return this; } }
        public override bool CanInteract(InteractionContext context) => Pipe != null && Interaction.InReach(context, transform);
        public override string Prompt(InteractionContext context) => Open ? "E  关闭供水" : "E  打开供水";

        public override bool Perform(InteractionContext context)
        {
            if (!CanInteract(context)) return false;
            if (context.Online) return context.Requests != null && context.Requests.RequestInteract(this);
            SetOpen(!Open);
            if (Open && Map.PalaceRound.Current==null) Pipe.TriggerBackflow();
            return true;
        }

        private void SetOpen(bool value)
        {
            Open = value;
            if (Indicator == null) return;
            var block = new MaterialPropertyBlock();
            Indicator.GetPropertyBlock(block);
            var original = Indicator.sharedMaterial.GetColor("_BaseColor");
            block.SetColor("_BaseColor", Open ? original : original * .53f);
            Indicator.SetPropertyBlock(block);
        }

        public SharedFacilityValue ReadShared(int index) => new((ushort)(Open ? 1 : 0));
        public void ApplyShared(int index, SharedFacilityValue value) => SetOpen(value.State != 0);
        public void ReleaseOwner(ulong clientId) { }
    }
}
