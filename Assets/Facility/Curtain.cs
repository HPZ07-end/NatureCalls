using System.Collections.Generic;
using UnityEngine;

namespace NatureCalls.Facility
{
    public sealed class Curtain : InteractableComponent, ISharedFacilityState, IInteractableProvider
    {
        public GameObject OpenLeaves, DrawnLeaves, TieRibbon;
        public Transform TiePoint;
        public ScreenSlide Slide;
        public bool Drawn { get; private set; }
        private bool tied;
        private bool receivedSnapshot;
        public int SharedEntryCount => 1;
        public override float Distance => Interaction.ReachDistance;
        public IEnumerable<IInteractable> Interactables { get { yield return this; } }
        public override bool CanInteract(InteractionContext context) => Interaction.InReach(context, transform) &&
            (!tied || Item.CountCarriedBy(context.Player) == 0);

        public override string Prompt(InteractionContext context)
        {
            if (tied) return "E  解开并取回布条";
            if (!Drawn && TiePoint != null && Item.FindCarriedBy(context.Player) is ClothStrip) return "E  用布条固定帷幕";
            return Drawn ? "E  拉开帷幕" : "E  合拢帷幕";
        }

        public override bool Perform(InteractionContext context)
        {
            if (!CanInteract(context)) return false;
            if (context.Online) return context.Requests != null && context.Requests.RequestInteract(this);
            if (tied)
            {
                foreach (var strip in FindObjectsByType<ClothStrip>(FindObjectsSortMode.None))
                {
                    if (!strip.IsPickedUp && (strip.transform.position - TiePoint.position).sqrMagnitude < .002f)
                    {
                        strip.Take(context.Player);
                        SetTied(false);
                        return true;
                    }
                }
                return false;
            }
            if (!Drawn && TiePoint != null && Item.FindCarriedBy(context.Player) is ClothStrip carried)
            {
                carried.Store(TiePoint.position);
                SetTied(true);
            }
            else SetDrawn(!Drawn);
            return true;
        }

        private void SetDrawn(bool value, bool immediately = false)
        {
            Drawn = value;
            if (Slide != null)
            {
                Slide.SetOpen(!value, immediately);
                return;
            }
            OpenLeaves.SetActive(!value);
            DrawnLeaves.SetActive(value);
        }

        private void SetTied(bool value)
        {
            tied = value;
            if(TieRibbon!=null)TieRibbon.SetActive(value);
        }

        public SharedFacilityValue ReadShared(int index) => new((ushort)((Drawn ? 1 : 0) | (tied ? 2 : 0)));
        public void ApplyShared(int index, SharedFacilityValue value)
        {
            SetDrawn((value.State & 1) != 0, immediately: !receivedSnapshot);
            SetTied((value.State & 2) != 0);
            receivedSnapshot = true;
        }
        public void ReleaseOwner(ulong clientId) { }
    }
}
