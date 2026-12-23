using System.Linq;
using System.Collections.Generic;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Facility
{
    public sealed class FurnitureSeat : InteractableComponent, IInteractableProvider, ISharedState, ISharedStateAuthority
    {
        public Transform Anchor;
        public PipeNode BathPipe;
        public bool LieDown;
        public Collider Shape;
        public Movement Occupant { get; private set; }
        private ulong sharedOwner;
        private bool leaving, authority=true;
        private FurnitureSeat bed, edge;
        public bool EdgeSitting => bed != null;
        public Transform PoseAnchor => Anchor;
        public void SetAuthority(bool value) => authority=value;
        private void Awake()
        {
            if (!LieDown || !Map.MapRules.Current.InteractionChoices) return;
            var target=new GameObject("Bed edge seat");target.transform.SetParent(transform,false);
            target.transform.position=Anchor.position+transform.right*(Shape.bounds.size.x*.42f);
            target.transform.rotation=Quaternion.LookRotation(transform.right,Vector3.up);
            var collider=target.AddComponent<BoxCollider>();collider.isTrigger=true;collider.size=new Vector3(.35f,.25f,.7f);
            edge=target.AddComponent<FurnitureSeat>();edge.Anchor=target.transform;edge.Shape=collider;edge.bed=this;
        }
        public int SharedEntryCount => 1;
        public IEnumerable<IInteractable> Interactables { get { yield return this; } }
        public override Vector3 AimPoint => Anchor.position;
        public override bool CanInteract(InteractionContext context) => context.Player != null &&
            (Occupant == context.Player || Shape.enabled && Occupant == null && sharedOwner == 0 && (bed == null || !bed.IsUsed) && (edge == null || !edge.IsUsed) && !context.Busy &&
            context.Player.GetComponent<Posture>().State == PostureState.Standing &&
            Vector3.Distance(context.Player.ViewOrigin,Shape.ClosestPoint(context.Player.ViewOrigin)) <= Distance && FurniturePose.ClearRoute(context.Player,Anchor.position,bed!=null?bed.transform:transform));
        internal bool IsUsed => Occupant != null || sharedOwner != 0;
        public override string Prompt(InteractionContext context) => Occupant == context.Player ? context.Player.GetComponent<FurniturePose>().ExitPrompt : LieDown ? "E  躺下" : "E  坐下";
        public override bool Perform(InteractionContext context)
        {
            if (!CanInteract(context)) return false;
            if(Occupant==context.Player && (leaving || !context.Player.GetComponent<FurniturePose>().CanStand()))return false;
            if (context.Online) return context.Requests != null && context.Requests.RequestInteract(this);
            if (Occupant == context.Player)
            {
                if (!context.Player.GetComponent<FurniturePose>().CanStand()) return false;
                if(!context.Player.GetComponent<FurniturePose>().BeginLeave())return false; leaving=true;
            }
            else { sharedOwner=context.ClientId+1; SetOccupant(context.Player); }
            return true;
        }
        /// <summary>Authority only: off the furniture at once.</summary>
        internal void Eject(Movement player)
        {
            if (Occupant != player) return;
            sharedOwner = 0;
            leaving = false;
            SetOccupant(null);
        }
        private void SetOccupant(Movement value)
        {
            if (Occupant == value) return;
            if (Occupant != null) { Occupant.GetComponent<FurniturePose>()?.Leave(); }
            Occupant=value;
            if(value!=null)
            {
                var pose=value.GetComponent<FurniturePose>() ?? value.gameObject.AddComponent<FurniturePose>();
                pose.Enter(this);
            }
        }
        private void LateUpdate()
        {
            if (leaving && authority && Occupant != null && Occupant.GetComponent<FurniturePose>().FinishedLeaving)
            { SetOccupant(null);sharedOwner=0;leaving=false; }
            if (sharedOwner==0 || Occupant!=null) return;
            var player=FindObjectsByType<Movement>(FindObjectsSortMode.None).FirstOrDefault(p=>
                p.GetComponents<MonoBehaviour>().OfType<IClientOwner>().Any(owner=>owner.ClientId+1==sharedOwner));
            if(player!=null)SetOccupant(player);
        }
        public SharedFacilityValue ReadShared(int index)=>new((ushort)(leaving?1:0),sharedOwner);
        public void ApplyShared(int index,SharedFacilityValue value)
        {
            if(sharedOwner!=value.Owner)SetOccupant(null);
            sharedOwner=value.Owner;
            if(sharedOwner==0){SetOccupant(null);leaving=false;}
            else if(value.State==1 && !leaving && Occupant!=null){Occupant.GetComponent<FurniturePose>().BeginLeave();leaving=true;}
        }
        public void ReleaseOwner(ulong clientId) { if(sharedOwner==clientId+1){sharedOwner=0;SetOccupant(null);} }
        protected override void OnDisable() { SetOccupant(null);base.OnDisable(); }
    }
}
