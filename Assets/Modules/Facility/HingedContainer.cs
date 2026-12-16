using System.Collections.Generic;
using UnityEngine;

namespace NatureCalls.Facility
{
    public sealed class HingedContainer : InteractableComponent,ISharedState,IInteractableProvider
    {
        public Transform[] Hinges;
        public Collider Shape;
        public float OpenAngle = 105f;
        public bool ReverseOpenDirection;
        public bool IsOpen {get;private set;}
        public int SharedEntryCount=>1;
        // The coarse body collider must not intercept clicks on contents after opening.
        public override bool Owns(Transform hit)
        {
            if (!IsOpen) return base.Owns(hit);
            foreach (var hinge in Hinges)
                if (hinge != null && hit.IsChildOf(hinge)) return true;
            return false;
        }
        private void Start()
        {
            if (!Map.MapRules.Current.InteractionChoices) return;
            foreach (var hinge in Hinges)
            {
                if (hinge == null || hinge.GetComponent<Collider>() != null) continue;
                var meshes = hinge.GetComponentsInChildren<MeshFilter>();
                if (meshes.Length == 0) continue;
                // Cabinet door meshes are generated in their hinge-local coordinates.
                var bounds = meshes[0].sharedMesh.bounds;
                foreach (var mesh in meshes) bounds.Encapsulate(mesh.sharedMesh.bounds);
                var touch = hinge.gameObject.AddComponent<BoxCollider>();
                touch.center = bounds.center;
                touch.size = bounds.size;
                touch.isTrigger = true;
            }
        }
        public IEnumerable<IInteractable> Interactables {get{yield return this;}}
        public override bool CanInteract(InteractionContext c)=>c.Player!=null && !c.Busy && Vector3.Distance(c.Player.ViewOrigin,Shape.ClosestPoint(c.Player.ViewOrigin))<=Distance;
        public override string Prompt(InteractionContext c)=>IsOpen ? "E  关柜门" : "E  开柜门";
        public override bool Perform(InteractionContext c)
        {
            if(!CanInteract(c))return false;
            if(c.Online)return c.Requests!=null && c.Requests.RequestInteract(this);
            IsOpen=!IsOpen;Map.PalaceRound.Current?.RecordUse(this);return true;
        }
        private PalaceSpring left, right;
        private void Update()
        {
            if(Map.MapRules.Current.Palace)
            {
                float goal=IsOpen?1:0;
                if(left.Position==goal && right.Position==goal && left.Velocity==0 && right.Velocity==0) return;
                for(int i=0;i<Hinges.Length;i++)
                {
                    float sign=i==0?-1:1;
                    float speed=6+LastTouch.Force*4+LastTouch.Side*sign*2;
                    float amount=i==0?left.Advance(goal,Time.deltaTime,10,speed):right.Advance(goal,Time.deltaTime,10,speed);
                    Hinges[i].localRotation=Quaternion.Euler(0,OpenAngle*sign*(ReverseOpenDirection?-1:1)*Mathf.Clamp(amount,0,1.02f),0);
                }
                return;
            }
            for(int i=0;i<Hinges.Length;i++)Hinges[i].localRotation=Quaternion.RotateTowards(Hinges[i].localRotation,
                Quaternion.Euler(0,IsOpen ? (i==0 ? -OpenAngle : OpenAngle) * (ReverseOpenDirection ? -1 : 1) : 0,0),260*Time.deltaTime);
        }
        public SharedFacilityValue ReadShared(int index)=>new((ushort)(IsOpen?1:0));
        public void ApplyShared(int index,SharedFacilityValue v)=>IsOpen=v.State!=0;
        public void ReleaseOwner(ulong id){}
    }
}
