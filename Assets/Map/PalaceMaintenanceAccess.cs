using System.Collections.Generic;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    public sealed class PalaceMaintenanceAccess : InteractableComponent, ITraversalFacility, IInteractableProvider, ISharedFacilityState, ISharedFacilityAuthority
    {
        public Transform Upper, Lower, Lid, Mouth, PanelGrip;
        public override Vector3 AimPoint=>PanelGrip!=null?PanelGrip.position:Upper!=null && Lower!=null?(Upper.position+Lower.position)/2:transform.position;
        public bool ManualPanel;
        public Collider ClosedPanel;
        public Vector3 OpenRotation=new(100,0,0);
        private bool NearUpper(Movement p)=>p!=null && Vector3.Distance(p.transform.position,Upper.position)<Vector3.Distance(p.transform.position,Lower.position);
        public Collider Platform;
        public Renderer[] UnfoldedVisuals=System.Array.Empty<Renderer>();
        public GameObject FoldedVisual;
        private bool authority, seenInside;
        private void Awake()=>authority=Match.Mode!=MatchMode.Networked;
        public void SetAuthority(bool value)=>authority=value;
        private void Update()
        {
            if(!authority || !ManualPanel || !Open)return;
            bool inside=false,traversing=false;
            foreach(var p in FindObjectsByType<Movement>(FindObjectsSortMode.None))
            {
                if(p.Profile.ReachHeight>=1.8f)continue;
                var position=p.transform.position;
                inside|=position.y<1.5f && position.x>=-2.5f && position.x<=9.3f && position.z>=19.5f && position.z<=26.7f;
                traversing|=p.IsTraversing;
            }
            seenInside|=inside;
            if(seenInside && !inside && !traversing)SetOpen(false);
        }
        public bool DwarfOnly=true;
        public bool Open { get; private set; }
        public int SharedEntryCount=>1;
        public IEnumerable<IInteractable> Interactables { get {yield return this;} }
        public override bool CanInteract(InteractionContext c)=>!c.Busy && Eligible(c.Player) && (!ManualPanel || !Open);
        public bool CanTraverse(Movement p)=>Eligible(p) && (!ManualPanel || Open);
        private bool Eligible(Movement p)=>p!=null && !p.IsTraversing && !p.GaitFalling && !p.Immobile &&
            p.GetComponent<PlayerNeeds>()?.Toileting!=true && p.GetComponent<PlayerNeeds>()?.Vomiting!=true && p.GetComponent<Posture>()?.IsResting!=true &&
            (!DwarfOnly || p.Profile.ReachHeight<1.8f) && Mathf.Min(Vector3.Distance(p.transform.position,Upper.position),Vector3.Distance(p.transform.position,Lower.position))<1.5f;
        public override string Prompt(InteractionContext c)=>ManualPanel ? !Open?"短点打开检修入口板":NearUpper(c.Player)?"进入封闭检修夹层":"返回厕所（穿越后关闭入口板）" : DwarfOnly?"进入／离开检修通道":"展开检修梯／上下梯";
        public override bool Perform(InteractionContext c)
        {
            if(!CanInteract(c))return false;
            if(ManualPanel && !Open){if(c.Online)return c.Requests!=null && c.Requests.RequestInteract(this);SetOpen(true);return true;}
            return c.Online?c.Requests!=null && c.Requests.RequestTraversal(this):TraverseGranted(c.Player);
        }
        public bool TraverseGranted(Movement p)
        {
            if(!CanTraverse(p))return false;
            bool entering=NearUpper(p);
            var to=entering?Lower.position:Upper.position;
            // Landing must fit the actual body. Never move into another player or a solid object.
            float height=to==Lower.position && DwarfOnly ? .50f:p.StandingHeight;
            float radius=DwarfOnly ? .18f:.3f;
            foreach(var hit in Physics.OverlapCapsule(to+Vector3.up*radius,to+Vector3.up*(height-radius),radius,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if(!hit.transform.IsChildOf(p.transform) && !hit.transform.IsChildOf(transform)){Debug.LogWarning("MAINTENANCE_EXIT_BLOCKED|"+hit.name+"|"+to);return false;}
            SetOpen(true);
            if(ManualPanel && entering){p.GetComponent<Posture>().Set(PostureState.Crawling);p.SetPitch(0);}
            var route=ManualPanel && Mouth!=null
                ? entering?new[]{p.transform.position,Mouth.position,Lower.position,to}:new[]{p.transform.position,Lower.position,Mouth.position,to}
                :new[]{p.transform.position,p.transform.position+Vector3.up*.1f,to+Vector3.up*.1f,to};
            bool moved=p.Traverse(route,DwarfOnly?1:4);
            if(moved && ManualPanel && !entering)StartCoroutine(CloseWhenClear(p));
            return moved;
        }
        private System.Collections.IEnumerator CloseWhenClear(Movement p)
        {
            while(p!=null && p.IsTraversing)yield return null;
            // Only the server/offline authority changes shared state.
            if(Map.Match.Mode!=Map.MatchMode.Networked || Network.Facilities.Current!=null && Network.Facilities.Current.IsServer)SetOpen(false);
        }
        public void SetOpen(bool value){if(Open!=value)seenInside=false;Open=value;if(Platform!=null)Platform.enabled=value;foreach(var r in UnfoldedVisuals)if(r!=null)r.enabled=value;if(FoldedVisual!=null)FoldedVisual.SetActive(!value);if(ClosedPanel!=null)ClosedPanel.enabled=!value;if(Lid!=null)Lid.localRotation=value?Quaternion.Euler(OpenRotation):Quaternion.identity;}
        public SharedFacilityValue ReadShared(int i)=>new((ushort)(Open?1:0));
        public void ApplyShared(int i,SharedFacilityValue v)=>SetOpen(v.State!=0);
        public void ReleaseOwner(ulong id){}
    }
}
