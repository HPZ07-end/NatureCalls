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
            private LobbyMapDoor tapDoor;
            private float tapStarted;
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
                var hold = owner.Focus as IHoldInteractable;
                if (intent.Interact && hold is LobbyMapDoor { Selecting: true } door)
                {
                    tapDoor = door;
                    tapStarted = Time.unscaledTime;
                }
                if (tapDoor != null)
                {
                    var target = tapDoor;
                    if (hold != target || !target.Selecting || !intent.HoldInteraction || intent.InteractionReleased)
                    {
                        tapDoor = null;
                        if (intent.InteractionReleased && hold == target && target.Selecting)
                        {
                            if (Time.unscaledTime - tapStarted < target.HoldSeconds) target.Perform(owner.Context());
                            else LobbyRoom.PublishFeedback("请短按 E 选择地图");
                        }
                    }
                }
                // Only a fresh press in the confirmation phase can start the long hold.
                if (hold is LobbyMapDoor { Selecting: true }) hold = null;
                bool lobbyTarget = hold is LobbyMapDoor or LobbyMirrorStation;
                bool continueHold = intent.HoldInteraction && (!lobbyTarget || intent.Interact || owner.heldInteract == hold);
                if (owner.heldInteract is LobbyMapDoor or LobbyMirrorStation &&
                    (!continueHold || owner.heldInteract != hold) && !owner.heldInteractDone)
                    LobbyRoom.PublishFeedback("长按已取消 · 重新按住 E");
                owner.TickHeldInteraction(hold, continueHold, Time.deltaTime);
                if (owner.SpacePractice != null && owner.HeldItem is SpaceVacuum vacuum && intent.HoldUse) vacuum.TrySuction(owner.movement);
                if (intent.Use) { owner.RefreshFocus(); if (!(owner.HeldItem is Wrench || owner.HeldItem is Plunger || owner.SpacePractice != null && owner.HeldItem is SpaceVacuum)) owner.TryAction(); }
                owner.ContinueToolAction(intent.HoldUse && (owner.HeldItem is Wrench || owner.HeldItem is Plunger));
                if (owner.SpacePractice != null) owner.TickSpaceThrow(intent);
                else if (intent.Throw) owner.TryThrowCarriedItem();
            }
        }

        private void TickSpaceThrow(Intent intent)
        {
            if (HeldItem is not SpaceRepairItem item)
            {
                spaceThrowItem = null;
                if (intent.Throw) TryThrowCarriedItem();
                return;
            }
            if (intent.Throw) { spaceThrowItem = item; spaceThrowHeld = 0f; }
            if (spaceThrowItem != item) return;
            if (intent.HoldThrow) spaceThrowHeld += Time.deltaTime;
            if (!intent.ReleaseThrow) return;
            if (Online && MapRules.Current.Space)
                GetComponent<ItemSync>().ReleaseSpaceTool(item, spaceThrowHeld);
            else if (spaceThrowHeld < .25f) TryThrowCarriedItem();
            else
            {
                var forward = movement.ViewRotation * Vector3.forward;
                item.LaunchInZeroGravity(movement, movement.ViewOrigin + forward * .8f, forward, Mathf.Clamp01((spaceThrowHeld - .25f) / 1.25f));
            }
            spaceThrowItem = null;
            spaceThrowHeld = 0f;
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
