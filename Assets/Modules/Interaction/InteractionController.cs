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
        private readonly System.Collections.Generic.List<PipeControl> repairPorts = new();

        // An inspect button, valve and repair port can share one fixture collider.
        // Keep the E target, but resolve F against the matching part of that same fixture.
        internal IInteractable ToolTarget(Item held)
        {
            if (held is not (Wrench or Plunger or Bucket or Screwdriver)) return Focus;
            if (Focus is NatureCalls.Tasks.PalaceTaskObject task && task.ReadyFor(held)) return task;
            if (Focus is RepairPoint direct && direct.Config && direct.Config.Accepts(held) &&
                direct.Config.RequiredTool != RepairToolKind.None) return direct;
            var pipe = Focus switch
            {
                PipeControl control => control.Pipe,
                Toilet toilet => toilet.Plumbing,
                ToiletFlushButton button when button.Toilet => button.Toilet.Plumbing,
                Sink sink => sink.Plumbing,
                FixtureSwitch tap when tap.Sink => tap.Sink.Plumbing,
                RepairPoint repair => repair.Plumbing,
                _ => null
            };
            if (!pipe) return Focus;
            var context = Context();
            if (held is Bucket && pipe.Sink && pipe.Sink.CanInteract(context)) return pipe.Sink;
            if (held is Plunger or Bucket && pipe.Toilet && pipe.Toilet.CanInteract(context)) return pipe.Toilet;
            if (held is not Wrench) return Focus;
            if (Focus is PipeControl port && RepairPort(port, context)) return port;
            pipe.GetComponentsInChildren(false, repairPorts);
            foreach (var candidate in repairPorts)
                if (candidate.Pipe == pipe && RepairPort(candidate, context)) return candidate;
            return Focus;
        }

        private static bool RepairPort(PipeControl port, InteractionContext context) =>
            port.Action is not (PipeAction.Valve or PipeAction.Inspect) &&
            port.CanInteract(context) && port.CanWork(context.Player);

        private sealed class InteractionController
        {
            private readonly PlayerInput owner;
            private float nextStroke;
            private Toilet plunging;
            private LobbyMapDoor tapDoor;
            private float tapStarted;
            private NatureCalls.Tasks.PalaceTaskObject tapTask;
            private float taskTapStarted;
            internal InteractionController(PlayerInput owner) => this.owner = owner;

            internal void Tick(Intent intent)
            {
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
                if (intent.HoldUse && !toolTask && owner.HoldsCleaner)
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
                var held = owner.HeldItem;
                var useTarget = !toolTask && (intent.Use || intent.HoldUse) ? owner.ToolTarget(held) : null;
                bool filling = MapRules.Current.Palace && owner.waterController.FillBucket(intent.HoldUse && !toolTask, useTarget);
                bool networkPlunger = MapRules.Current.Network && held is Plunger;
                if (networkPlunger && useTarget is Toilet { Blocked: true } toilet && toilet.CanInteract(owner.Context()))
                {
                    if (plunging != toilet || intent.Use || Time.time >= nextStroke)
                    {
                        plunging = toilet;
                        nextStroke = Time.time + Toilet.StrokeInterval;
                        if (owner.Online) owner.facilities.GetComponent<WaterSync>().RequestWater(toilet, 3);
                        else toilet.Plunge(owner.movement);
                    }
                }
                else plunging = null;
                if (intent.Use && !toolTask && !filling)
                {
                    if (useTarget is RepairPoint point && held && point.Config &&
                        point.Config.RequiredTool != RepairToolKind.None && point.Config.Accepts(held))
                        point.Perform(owner.Context());
                    else if (held is Wrench && useTarget is PipeControl port && RepairPort(port, owner.Context()))
                        port.Perform(owner.Context());
                    else if (held is not (Wrench or Plunger or Screwdriver) && (owner.SpacePractice == null || held == null))
                        owner.TryAction();
                }
                owner.ContinueToolAction(intent.HoldUse && !toolTask && !networkPlunger &&
                    (held is Wrench && useTarget is Breakable || held is Plunger && useTarget is Toilet));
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
            if (pressed && hold != null)
            {
                if (heldInteract != hold) { heldInteract = hold; heldInteractSeconds = 0; heldInteractDone = false; }
                if (!heldInteractDone) { heldInteractSeconds += deltaTime; if (heldInteractSeconds >= hold.HoldSeconds) heldInteractDone = Focus.Perform(Context()); if (heldInteractDone && hold.Repeats) { heldInteractDone = false; heldInteractSeconds = 0; } }
            }
            else { heldInteract = null; heldInteractSeconds = 0; heldInteractDone = false; }
        }

    }
}
