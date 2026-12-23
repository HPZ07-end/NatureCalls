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
            private NatureCalls.Tasks.PalaceTaskObject tapTask;
            private float taskTapStarted;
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
                    if (owner.Focus is not IHoldInteractable && !(owner.Focus is RepairPoint && owner.HeldItem != null)) owner.TryInteract();
                }
                // A task needs a long press. A short one still uses the furniture itself: lie on the bed, draw the curtain.
                if (intent.Interact) { tapTask = owner.HeldItem == null ? owner.Focus as NatureCalls.Tasks.PalaceTaskObject : null; taskTapStarted = Time.unscaledTime; }
                if (tapTask != null && (intent.InteractionReleased || !intent.HoldInteraction || owner.Focus != (IInteractable)tapTask))
                {
                    if (owner.Focus == (IInteractable)tapTask && Time.unscaledTime - taskTapStarted < .22f) owner.UseBehindTask();
                    tapTask = null;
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
                if (hold is LobbyMapDoor or LobbyMirrorStation &&
                    !intent.Interact && owner.heldInteract != hold)
                    intent.HoldInteraction = false;
                bool toolTask = owner.Focus is SpaceWallRepair ||
                    owner.Focus is NatureCalls.Tasks.PalaceTaskObject fixture && owner.HeldItem != null && fixture.ReadyFor(owner.HeldItem);
                if (intent.HoldUse && !toolTask && Mop.IsMop(owner.HeldItem))
                {
                    owner.TickHeldInteraction(null, false, 0);
                    if (owner.Phase != Stage.Cleaning) owner.TryMop();
                    return;
                }
                if (intent.Use && owner.Focus is SpaceWallRepair repair && repair.CarryingPlate(owner.movement))
                    repair.AlignPlate(owner.Context());
                owner.TickHeldInteraction(hold, toolTask ? intent.HoldUse : intent.HoldInteraction, Time.deltaTime);
                if (owner.SpacePractice != null && owner.HeldItem is SpaceVacuum vacuum && intent.HoldUse) vacuum.TrySuction(owner.movement);
                if (owner.SpacePractice != null && owner.HeldItem is SpaceBrush brush && intent.HoldUse) brush.TryClean(owner.movement, owner.movement.ViewRay, null);
                bool filling = MapRules.Current.Palace && owner.waterController.FillBucket(intent.HoldUse && !toolTask);
                if (intent.Use && owner.Focus is RepairPoint repairPoint && owner.HeldItem != null)
                    repairPoint.Perform(owner.Context());
                else if (intent.Use && !toolTask && !filling)
                {
                    owner.RefreshFocus();
                    if (owner.HeldItem is not (Wrench or Plunger) && (owner.SpacePractice == null || owner.HeldItem == null))
                        owner.TryAction();
                }
                owner.ContinueToolAction(intent.HoldUse && (owner.HeldItem is Wrench || owner.HeldItem is Plunger));
                if (!owner.UsesMapControls && intent.Throw) owner.TryThrowCarriedItem();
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
            if (heldInteract is LobbyMapDoor or LobbyMirrorStation &&
                (!pressed || heldInteract != hold) && !heldInteractDone)
                LobbyRoom.PublishFeedback("长按已取消 · 重新按住 E");

            if (pressed && hold != null)
            {
                if (heldInteract != hold) { heldInteract = hold; heldInteractSeconds = 0; heldInteractDone = false; }
                if (!heldInteractDone) { heldInteractSeconds += deltaTime; if (heldInteractSeconds >= hold.HoldSeconds) heldInteractDone = Focus.Perform(Context()); }
            }
            else { heldInteract = null; heldInteractSeconds = 0; heldInteractDone = false; }
        }

    }
}
