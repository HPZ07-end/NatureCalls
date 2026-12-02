using NatureCalls.Facility;
using UnityEngine;

namespace NatureCalls.Player
{
    [DefaultExecutionOrder(200)]
    public sealed class FurniturePose : MonoBehaviour
    {
        public FurnitureSeat Seat { get; private set; }
        private Movement movement;
        private Posture posture;
        private CharacterController controller;
        private PlayerAppearance appearance;
        private Vector3 returnPosition;
        private Quaternion returnRotation;
        private float blend;
        public Vector3 EyePosition => Seat.Anchor.position + (Seat.LieDown ? Seat.Anchor.forward*.6f+Vector3.up*.18f : Vector3.up*.6f);
        private void Awake() { movement=GetComponent<Movement>();posture=GetComponent<Posture>();controller=GetComponent<CharacterController>();appearance=GetComponent<PlayerAppearance>(); }
        public void Enter(FurnitureSeat seat)
        {
            if(Seat==seat)return;
            returnPosition=transform.position; returnRotation=transform.rotation; Seat=seat;
            blend=0;
            controller.enabled=false;
            if(movement.Controlled)transform.SetPositionAndRotation(new Vector3(seat.Anchor.position.x,returnPosition.y,seat.Anchor.position.z),seat.Anchor.rotation);
            posture.Set(seat.LieDown ? PostureState.Lying : PostureState.Seated);
        }
        public bool CanStand()
        {
            var radius=controller.radius;
            foreach(var hit in Physics.OverlapCapsule(returnPosition+Vector3.up*radius,returnPosition+Vector3.up*(movement.StandingHeight-radius),radius-.02f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if(!hit.transform.IsChildOf(transform))return false;
            return true;
        }
        public void Leave()
        {
            if(Seat==null)return;
            Seat=null;
            if(appearance!=null && appearance.Body!=null){appearance.Body.localRotation=Quaternion.identity;}
            controller.enabled=false;
            if(movement.Controlled)transform.SetPositionAndRotation(returnPosition,returnRotation);
            posture.Set(PostureState.Standing);
            controller.enabled=movement.Controlled;
        }
        private void LateUpdate()
        {
            if(Seat==null || appearance==null || appearance.ActiveAnimator==null)return;
            var animator=appearance.ActiveAnimator;
            var body=appearance.Body;
            blend=Mathf.MoveTowards(blend,1,Time.deltaTime/.4f);
            body.localRotation=Quaternion.Slerp(Quaternion.identity,Seat.LieDown ? Quaternion.Euler(90,0,0) : Quaternion.identity,blend);
            var hips=PlayerAppearance.FindBone(animator,HumanBodyBones.Hips);
            if(hips==null)return;
            body.position+=(Seat.Anchor.position-hips.position)*blend;
            if(!Seat.LieDown)
            {
                Bend(animator,HumanBodyBones.LeftUpperLeg,HumanBodyBones.LeftLowerLeg,transform.forward,blend);
                Bend(animator,HumanBodyBones.RightUpperLeg,HumanBodyBones.RightLowerLeg,transform.forward,blend);
                Bend(animator,HumanBodyBones.LeftLowerLeg,HumanBodyBones.LeftFoot,Vector3.down,blend);
                Bend(animator,HumanBodyBones.RightLowerLeg,HumanBodyBones.RightFoot,Vector3.down,blend);
            }
        }
        private static void Bend(Animator animator,HumanBodyBones from,HumanBodyBones to,Vector3 direction,float blend)
        {
            var a=PlayerAppearance.FindBone(animator,from);var b=PlayerAppearance.FindBone(animator,to);
            if(a!=null && b!=null)a.rotation=Quaternion.Slerp(a.rotation,Quaternion.FromToRotation(b.position-a.position,direction)*a.rotation,blend);
        }
    }
}
