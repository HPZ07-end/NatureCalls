using System.Collections.Generic;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    public sealed class PalaceMaintenanceAccess : InteractableComponent, ITraversalFacility, IInteractableProvider, ISharedFacilityState
    {
        public Transform Upper, Lower, Lid;
        public Collider Platform;
        public bool DwarfOnly=true;
        public bool Open { get; private set; }
        public int SharedEntryCount=>1;
        public IEnumerable<IInteractable> Interactables { get {yield return this;} }
        public override bool CanInteract(InteractionContext c)=>!c.Busy && CanTraverse(c.Player);
        public bool CanTraverse(Movement p)=>p!=null && !p.IsTraversing && !p.GaitFalling && !p.Immobile &&
            p.GetComponent<PlayerNeeds>()?.Toileting!=true && p.GetComponent<PlayerNeeds>()?.Vomiting!=true && p.GetComponent<Posture>()?.IsResting!=true &&
            (!DwarfOnly || p.Profile.ReachHeight<1.8f) && Mathf.Min(Vector3.Distance(p.transform.position,Upper.position),Vector3.Distance(p.transform.position,Lower.position))<1.5f;
        public override string Prompt(InteractionContext c)=>DwarfOnly?"进入／离开检修通道":"展开检修梯／上下梯";
        public override bool Perform(InteractionContext c)=>CanInteract(c) && (c.Online?c.Requests!=null && c.Requests.RequestTraversal(this):TraverseGranted(c.Player));
        public bool TraverseGranted(Movement p)
        {
            if(!CanTraverse(p))return false;
            var to=Vector3.Distance(p.transform.position,Upper.position)<Vector3.Distance(p.transform.position,Lower.position)?Lower.position:Upper.position;
            // Landing must fit the actual body. Never move into another player or a solid object.
            float height=to==Lower.position && DwarfOnly ? .50f:p.StandingHeight;
            float radius=DwarfOnly ? .18f:.3f;
            foreach(var hit in Physics.OverlapCapsule(to+Vector3.up*radius,to+Vector3.up*(height-radius),radius,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if(!hit.transform.IsChildOf(p.transform) && !hit.transform.IsChildOf(transform)){Debug.LogWarning("MAINTENANCE_EXIT_BLOCKED|"+hit.name+"|"+to);return false;}
            SetOpen(true);
            return p.Traverse(new[]{p.transform.position,p.transform.position+Vector3.up*.1f,to+Vector3.up*.1f,to},DwarfOnly?1:4);
        }
        public void SetOpen(bool value){Open=value;if(Platform!=null)Platform.enabled=value;if(Lid!=null)Lid.localRotation=Quaternion.Euler(value?100:0,0,0);}
        public SharedFacilityValue ReadShared(int i)=>new((ushort)(Open?1:0));
        public void ApplyShared(int i,SharedFacilityValue v)=>SetOpen(v.State!=0);
        public void ReleaseOwner(ulong id){}
    }
}
