using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using NatureCalls.Core;
using NatureCalls.Player;
using NatureCalls.Facility;
using NatureCalls.Map;
using NatureCalls.Network;

namespace NatureCalls.Input
{
    public sealed partial class PlayerInput
    {
        private sealed class InteractionController
        {
            private readonly PlayerInput owner;
            internal InteractionController(PlayerInput owner) => this.owner = owner;

            internal void Tick(Intent intent)
            {
                if (MapRules.Current.Prison)
                {
                    if (owner.Online) owner.GetComponent<PrisonSync>().Send(intent.Interact,intent.HoldUse);
                    else Prison.Current.Request(owner.movement,intent.Interact,intent.HoldUse);
                    return;
                }
                if (intent.Interact)
                {
                    owner.RefreshFocus();
                    if (owner.SpacePractice != null && owner.Focus is SpaceWallRepair repair && repair.CarryingPlate(owner.movement)) repair.AlignPlate(owner.Context());
                    else if (owner.Focus is not IHoldInteractable) owner.TryInteract();
                }
                if (intent.Interact && owner.SpacePractice != null && owner.GetComponent<SpaceHandrailFlight>()?.Holding == true) return;
                owner.TickHeldInteraction(owner.Focus as IHoldInteractable, intent.HoldInteraction, Time.deltaTime);
                if (owner.SpacePractice != null && owner.HeldItem is SpaceVacuum vacuum && intent.HoldUse) vacuum.TrySuction(owner.movement);
                if (owner.SpacePractice != null && owner.HeldItem is SpaceBrush brush && intent.HoldUse) brush.TryClean(owner.movement, owner.movement.ViewRay, null);
                if (intent.Use) { owner.RefreshFocus(); if (!(owner.HeldItem is Wrench || owner.HeldItem is Plunger || owner.SpacePractice != null && (owner.HeldItem is SpaceVacuum || owner.HeldItem is SpaceBrush))) owner.TryAction(); }
                owner.ContinueToolAction(intent.HoldUse && (owner.HeldItem is Wrench || owner.HeldItem is Plunger));
                if (owner.SpacePractice == null && intent.Throw) owner.TryThrowCarriedItem();
            }
        }

        private void CancelSpaceThrow()
        {
            spaceThrowItem = null;
            spaceThrowHeld = 0;
        }

        // Only an E press that began in empty space owns the release.
        internal void TickSpaceThrow(ref Intent intent)
        {
            if (!spaceThrowItem)
            {
                if (!intent.Interact || Focus != null || RescueTarget) return;
                var active = Item.FindInSlot(movement, ActiveHand);
                if (active is not (SpaceRepairItem or SpaceAED)) return;
                spaceThrowItem = active;
                spaceThrowHeld = 0;
            }
            intent.Interact = false;
            bool held = intent.HoldInteraction;
            intent.HoldInteraction = false;
            var item = spaceThrowItem;
            if (item.PickedUpBy != movement || item.HeldSide != ActiveHand || intent.Release)
            {
                CancelSpaceThrow();
                return;
            }
            if (held && item is SpaceRepairItem) spaceThrowHeld += Time.deltaTime;
            if (!intent.InteractionReleased)
            {
                if (!held) CancelSpaceThrow();
                return;
            }
            float duration = spaceThrowHeld;
            CancelSpaceThrow();
            if (Online && MapRules.Current.Space)
                GetComponent<ItemSync>().ReleaseSpaceTool(item, duration);
            else if (duration < .25f) TryThrowCarriedItem();
            else if (item is SpaceRepairItem tool)
            {
                var forward = movement.ViewRotation * Vector3.forward;
                var start = movement.ViewOrigin + forward * .85f;
                if (!tool.CanRestAt(start, tool.transform.rotation) ||
                    Physics.Linecast(movement.ViewOrigin, start, ~0, QueryTriggerInteraction.Ignore))
                {
                    SpacePractice?.Notify("空间不足，请调整工具位置");
                    return;
                }
                tool.LaunchInZeroGravity(movement, start, forward, Mathf.Clamp01((duration - .25f) / 1.25f));
            }
        }

        private void TickHeldInteraction(IHoldInteractable hold, bool pressed, float deltaTime)
        {
            if (pressed && hold != null)
            {
                if (heldInteract != hold) { heldInteract = hold; heldInteractSeconds = 0; heldInteractDone = false; }
                if (!heldInteractDone) { heldInteractSeconds += deltaTime; if (heldInteractSeconds >= hold.HoldSeconds) heldInteractDone = Focus.Perform(Context()); }
            }
            else { heldInteract = null; heldInteractSeconds = 0; heldInteractDone = false; }
        }

    }
}
