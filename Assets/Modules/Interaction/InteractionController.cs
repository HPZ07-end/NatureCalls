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
                    if (owner.Focus is not IHoldInteractable) owner.TryInteract();
                }
                var hold = owner.Focus as IHoldInteractable;
                if (intent.HoldInteraction && hold != null)
                {
                    if (owner.heldInteract != hold) { owner.heldInteract = hold; owner.heldInteractSeconds = 0; owner.heldInteractDone = false; }
                    if (!owner.heldInteractDone) { owner.heldInteractSeconds += Time.deltaTime; if (owner.heldInteractSeconds >= hold.HoldSeconds) { owner.heldInteractDone = owner.Focus.Perform(owner.Context()); } }
                }
                else { owner.heldInteract = null; owner.heldInteractSeconds = 0; owner.heldInteractDone = false; }
                if (intent.Use) { owner.RefreshFocus(); if (!(owner.HeldItem is Wrench || owner.HeldItem is Plunger)) owner.TryAction(); }
                owner.ContinueToolAction(intent.HoldUse && (owner.HeldItem is Wrench || owner.HeldItem is Plunger));
                if (intent.Throw) owner.TryThrowCarriedItem();
            }
        }
    }
}
