using System.Collections.Generic;
using NatureCalls.Facility;
using UnityEngine;

namespace NatureCalls.Map
{
    // Separate reachable handles keep the opened, rotated panel from becoming the traversal target.
    public sealed class PalaceMaintenanceHandle : InteractableComponent, IInteractableProvider
    {
        public PalaceMaintenanceAccess Access;
        public IEnumerable<IInteractable> Interactables { get { yield return this; } }
        public override Vector3 AimPoint=>transform.position;
        public override bool CanInteract(InteractionContext c)=>!c.Busy && Access.Open && Access.CanTraverse(c.Player) &&
            Vector3.Distance(c.Player.ViewOrigin,transform.position)<1.5f;
        public override string Prompt(InteractionContext c)=>"短点进入／返回检修夹层";
        public override bool Perform(InteractionContext c)=>CanInteract(c) && (c.Online?c.Requests!=null && c.Requests.RequestTraversal(Access):Access.TraverseGranted(c.Player));
    }
}
