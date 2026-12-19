using System.Linq;
using NatureCalls.Player;
using NatureCalls.Core;
using UnityEngine;
namespace NatureCalls.Facility
{
    public sealed class Toolbox : InteractableComponent
    {
        public Mop Mop;
        public Wrench Wrench;
        public Plunger Plunger;
        public bool DiscoverTools = true;
        public bool StartWithToolsStored = true;
        public override int Priority => 50;
        private bool initialized;
        private void Start() => Initialize();

        // Store detaches tools from their prefab. Finish this before assigning shared item IDs.
        internal void Initialize()
        {
            if (initialized) return;
            initialized = true;
            if (DiscoverTools && Wrench == null) Wrench = FindObjectsByType<Wrench>(FindObjectsSortMode.None).OrderBy(item => Vector3.Distance(item.transform.position, transform.position)).FirstOrDefault();
            if (DiscoverTools && Plunger == null) Plunger = FindObjectsByType<Plunger>(FindObjectsSortMode.None).OrderBy(item => Vector3.Distance(item.transform.position, transform.position)).FirstOrDefault();
            if (!StartWithToolsStored) return;
            if (Mop != null && !Mop.IsPickedUp) Mop.Store(transform.position);
            if (Wrench != null && !Wrench.IsPickedUp) Wrench.Store(transform.position);
            if (Plunger != null && !Plunger.IsPickedUp) Plunger.Store(transform.position);
        }
        public bool CanInteract(Movement player) => player != null && CanInteract(player, player.ActiveHand);
        private bool CanInteract(Movement player, HandSide hand)
        {
            if (player == null || Vector3.Distance(player.transform.position, transform.position) > NeedsRules.InteractionDistance) return false;
            var carried = Item.FindInSlot(player, hand);
            if (Wrench == null && Plunger == null) return Mop != null && (carried == Mop || (carried == null && Mop.Stored));
            if (carried == null && FindObjectsByType<Item>(FindObjectsSortMode.None).Any(item => !item.Stored && item.CanPickup(player) &&
                Vector3.Distance(item.transform.position, player.transform.position) < .4f)) return false;
            return (carried != null && (carried == Mop || carried == Wrench || carried == Plunger)) || (carried == null && ((Mop != null && Mop.Stored) || (Wrench != null && Wrench.Stored) || (Plunger != null && Plunger.Stored)));
        }
        public override float Distance => NeedsRules.InteractionDistance;
        public override bool CanInteract(InteractionContext context) => CanInteract(context.Player, context.Hand);
        public bool IsTargetedBy(Movement player)
        {
            if (player == null) return false;
            var ray = player.ViewRay;
            var offset = AimPoint - ray.origin;
            if (Vector3.Dot(ray.direction, offset.normalized) >= .9945f && offset.magnitude <= Distance + Interaction.ReachHeightBand) // same ~6° as the crosshair
                return true;
            return Physics.RaycastAll(ray, Distance + Interaction.ReachHeightBand, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                .Any(hit => hit.transform == transform || hit.transform.IsChildOf(transform));
        }
        public override string Prompt(InteractionContext context)
        {
            var carried = Item.FindInSlot(context.Player, context.Hand);
            if (carried != null) return carried == Mop ? "E  放回拖把" : "E  放回工具";
            Item next = Mop != null && Mop.Stored ? Mop : Wrench != null && Wrench.Stored ? Wrench : Plunger != null && Plunger.Stored ? Plunger : null;
            return next is Mop ? "E  拿取拖把" : next is Wrench ? "E  拿取扳手" : next is Plunger ? "E  拿取疏通器" : "工具箱为空";
        }
        public override bool Perform(InteractionContext context) => context.Online ? context.Requests != null && context.Requests.RequestToolbox(this, context.Hand) : Interact(context.Player, context.Hand);

        public bool Interact(Movement player) => player != null && Interact(player, player.ActiveHand);

        public bool Interact(Movement player, HandSide hand)
        {
            if (!CanInteract(player, hand)) return false;
            var carried = Item.FindInSlot(player, hand);
            if (carried != null) { carried.Store(transform.position); return true; }
            Item next = Mop != null && Mop.Stored ? Mop : Wrench != null && Wrench.Stored ? Wrench : Plunger != null && Plunger.Stored ? Plunger : null;
            if (next == null) return false;
            next.Take(player, hand);
            return true;
        }
    }
}
