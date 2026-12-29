using System.Collections.Generic;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>
    /// The only bucket. Anybody squats over it, only the Condemned carries it, and only the carrier can feel how much is in it.
    /// It lists itself as an interactable of its own so that emptying it can use the shared request path.
    /// </summary>
    public sealed class ChamberPot : Item, IInteractableProvider
    {
        internal readonly List<Portion> Portions = new();
        internal int ShownCount;
        /// <summary>Known to the carrier alone. Everybody else has to guess.</summary>
        public int Count => Portions.Count > 0 ? Portions.Count : ShownCount;
        public IEnumerable<IInteractable> Interactables { get { yield return this; } }

        // Out of the crosshair's way while carried.
        public override Vector3 AimPoint => IsPickedUp ? transform.position + Vector3.down * 1000 : base.AimPoint;
        bool Carried(Movement player) => player && PickedUpBy == player;
        public override bool CanPickupForHand(Movement player) => base.CanPickupForHand(player) &&
            Prison.Current && Prison.Current.Find(player)?.Rank == Rank.Condemned;
        public override bool CanInteract(InteractionContext context) => Carried(context.Player) ? !context.Busy && Count > 0 : base.CanInteract(context);
        public override string Prompt(InteractionContext context) => Carried(context.Player) ? $"F  倒桶 · {Count} 份" : base.Prompt(context);
        public override bool Perform(InteractionContext context)
        {
            if (!Carried(context.Player)) return base.Perform(context);
            if (!CanInteract(context)) return false;
            return context.Online ? context.Requests != null && context.Requests.RequestInteract(this) : Prison.Current.Dump(context.Player);
        }
    }
}
