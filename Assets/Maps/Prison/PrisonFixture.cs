using System.Collections.Generic;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    /// <summary>A prison fixture with one action. Reach and rank are checked again on the server.</summary>
    public abstract class PrisonFixture : InteractableComponent, IInteractableProvider
    {
        public IEnumerable<IInteractable> Interactables { get { yield return this; } }
        protected virtual float Reach => 1.6f;
        protected abstract bool Allowed(Prison prison, Movement player);
        protected abstract bool Act(Prison prison, Movement player);
        public override bool CanInteract(InteractionContext context)
        {
            var player = context.Player;
            if (!player || context.Busy || !Prison.Current || Match.Frozen) return false;
            var way = Vector3.ProjectOnPlane(Target.position - player.transform.position, Vector3.up);
            return way.magnitude <= Reach && Allowed(Prison.Current, player);
        }
        public override bool Perform(InteractionContext context)
        {
            if (!CanInteract(context)) return false;
            return context.Online ? context.Requests != null && context.Requests.RequestInteract(this) : Act(Prison.Current, context.Player);
        }
    }
}
