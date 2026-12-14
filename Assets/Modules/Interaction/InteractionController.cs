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
                if (intent.Interact && owner.SpacePractice != null && owner.GetComponent<SpaceHandrailFlight>()?.Holding == true) return;
                owner.TickHeldInteraction(owner.Focus as IHoldInteractable, intent.HoldInteraction, Time.deltaTime);
                if (intent.Use) { owner.RefreshFocus(); if (!(owner.HeldItem is Wrench || owner.HeldItem is Plunger)) owner.TryAction(); }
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
            if (spaceThrowHeld < .25f) TryThrowCarriedItem();
            else
            {
                var forward = movement.ViewRotation * Vector3.forward;
                item.LaunchInZeroGravity(movement, movement.ViewOrigin + forward * .8f, forward, Mathf.Clamp01((spaceThrowHeld - .25f) / 1.25f));
            }
            spaceThrowItem = null;
            spaceThrowHeld = 0f;
        }

        private void OnGUI()
        {
            if (SpacePractice == null || !movement.Controlled) return;
            if (Focus is SpaceWallRepair wall)
            {
                var label = wall.Prompt(Context());
                if (heldInteract == wall && heldInteractSeconds > 0f) label += "  " + Mathf.RoundToInt(Mathf.Clamp01(heldInteractSeconds / wall.HoldSeconds) * 100f) + "%";
                GUI.Box(new Rect(Screen.width * .5f - 160f, Screen.height * .5f + 35f, 320f, 28f), label);
            }
            if (HeldItem is SpaceRepairItem)
                GUI.Box(new Rect(Screen.width * .5f - 155f, Screen.height - 175f, 310f, 26f), "按 R 放下，长按 R 蓄力投掷");
            if (spaceThrowItem == null || spaceThrowHeld < .25f) return;
            var rect = new Rect(Screen.width * .5f - 100f, Screen.height - 135f, 200f, 22f);
            GUI.Box(rect, "投掷蓄力 · 松开 R 投出");
            GUI.Box(new Rect(rect.x, rect.y + 24f, 200f, 12f), "");
            GUI.Box(new Rect(rect.x, rect.y + 24f, 200f * Mathf.Clamp01((spaceThrowHeld - .25f) / 1.25f), 12f), "");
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
