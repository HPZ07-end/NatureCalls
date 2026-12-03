using System.Linq;
using System.Collections.Generic;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Facility
{
    public sealed class FurnitureSeat : InteractableComponent, IInteractableProvider, ISharedFacilityState
    {
        public Transform Anchor;
        public bool LieDown;
        public Collider Shape;
        public Movement Occupant { get; private set; }
        private ulong sharedOwner;
        public int SharedEntryCount => 1;
        public IEnumerable<IInteractable> Interactables { get { yield return this; } }
        public override Vector3 AimPoint => Anchor.position;
        public override bool CanInteract(InteractionContext context) => context.Player != null &&
            (Occupant == context.Player || Occupant == null && sharedOwner == 0 && !context.Busy &&
            context.Player.GetComponent<Posture>().State == PostureState.Standing &&
            Vector3.Distance(context.Player.ViewOrigin,Shape.ClosestPoint(context.Player.ViewOrigin)) <= Distance);
        public override string Prompt(InteractionContext context) => Occupant == context.Player ? "E  起身" : LieDown ? "E  躺下" : "E  坐下";
        public override bool Perform(InteractionContext context)
        {
            if (!CanInteract(context)) return false;
            if(Occupant==context.Player && !context.Player.GetComponent<FurniturePose>().CanStand())return false;
            if (context.Online) return context.Requests != null && context.Requests.RequestInteract(this);
            if (Occupant == context.Player)
            {
                if (!context.Player.GetComponent<FurniturePose>().CanStand()) return false;
                SetOccupant(null); sharedOwner=0;
            }
            else { sharedOwner=context.ClientId+1; SetOccupant(context.Player); }
            return true;
        }
        private void SetOccupant(Movement value)
        {
            if (Occupant == value) return;
            if (Occupant != null) Occupant.GetComponent<FurniturePose>()?.Leave();
            Occupant=value;
            if(value!=null)
            {
                var pose=value.GetComponent<FurniturePose>() ?? value.gameObject.AddComponent<FurniturePose>();
                pose.Enter(this);
            }
        }
        private void LateUpdate()
        {
            if (sharedOwner==0 || Occupant!=null) return;
            var player=FindObjectsByType<Movement>(FindObjectsSortMode.None).FirstOrDefault(p=>
                p.GetComponents<MonoBehaviour>().OfType<IClientOwner>().Any(owner=>owner.ClientId+1==sharedOwner));
            if(player!=null)SetOccupant(player);
        }
        public SharedFacilityValue ReadShared(int index)=>new(0,sharedOwner);
        public void ApplyShared(int index,SharedFacilityValue value)
        {
            if(sharedOwner!=value.Owner)SetOccupant(null);
            sharedOwner=value.Owner;
            if(sharedOwner==0)SetOccupant(null);
        }
        public void ReleaseOwner(ulong clientId) { if(sharedOwner==clientId+1){sharedOwner=0;SetOccupant(null);} }
        protected override void OnDisable() { SetOccupant(null);base.OnDisable(); }
    }
}
