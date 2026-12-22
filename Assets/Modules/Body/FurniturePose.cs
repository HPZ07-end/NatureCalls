using NatureCalls.Facility;
using UnityEngine;

namespace NatureCalls.Player
{
    [DefaultExecutionOrder(200)]
    public sealed class FurniturePose : MonoBehaviour
    {
        public FurnitureSeat Seat { get; private set; }
        public Toilet Toilet { get; private set; }
        public bool Active => Seat != null || Toilet != null;
        public bool Leaving { get; private set; }
        public bool Settled => Active && !Leaving && Time.time - began >= .75f;
        public string ExitPrompt => Leaving ? "起身中" : !Settled ? "入座中" : CanStand() ? "短点起身" : "起身位置受阻";
        public bool FinishedLeaving => Leaving && Time.time - began >= .65f;
        private Movement movement;
        private Posture posture;
        private CharacterController controller;
        private PlayerAppearance appearance;
        private Vector3 returnPosition, startPosition, startEye, exitPosition;
        private Quaternion returnRotation, startRotation, seatRotation;
        private Vector3 hipsPosition;
        private float began;
        private bool lying, supine;
        public Vector3 EyePosition => Vector3.Lerp(startEye, Leaving ? exitPosition + Vector3.up * Movement.StandingEyeHeight :
            hipsPosition + (lying ? seatRotation * Vector3.forward * .6f + Vector3.up * .18f : Vector3.up * .6f),
            Mathf.SmoothStep(0, 1, (Time.time - began) / (Leaving ? .65f : .75f)));
        private void Awake() { movement=GetComponent<Movement>();posture=GetComponent<Posture>();controller=GetComponent<CharacterController>();appearance=GetComponent<PlayerAppearance>(); }
        public void Enter(FurnitureSeat seat)
        {
            if (Seat == seat && Active) return;
            Seat=seat; Toilet=null;
            Begin(seat.PoseAnchor.position, seat.PoseAnchor.rotation, seat.LieDown && !seat.EdgeSitting);
        }
        public void Enter(Toilet toilet)
        {
            if (Toilet == toilet) return;
            Toilet=toilet; Seat=null;
            Begin(toilet.SittingPosition, toilet.SittingRotation, false);
        }
        private void Begin(Vector3 hips, Quaternion rotation, bool lie)
        {
            returnPosition=transform.position;returnRotation=transform.rotation;
            startPosition=transform.position;startRotation=transform.rotation;
            // Do not query ViewOrigin after assigning Seat: it would recurse into this pose.
            startEye=transform.position+Vector3.up*Movement.StandingEyeHeight;
            hipsPosition=hips;seatRotation=rotation;lying=lie;Leaving=false;began=Time.time;
            supine=lie && Map.MapRules.Current.Palace;
            controller.enabled=false;
            posture.Set(lie ? PostureState.Lying : PostureState.Seated);
        }
        public static bool ClearRoute(Movement player, Vector3 destination, Transform seatRoot)
        {
            var from=player.transform.position+Vector3.up*1.05f;
            var to=new Vector3(destination.x,from.y,destination.z);
            var delta=to-from;
            if(delta.magnitude<.01f)return true;
            var capsule=player.GetComponent<CharacterController>();float radius=capsule.radius-.02f;
            var feet=player.transform.position;
            foreach(var hit in Physics.CapsuleCastAll(feet+Vector3.up*(radius+.04f),feet+Vector3.up*(player.StandingHeight-radius),radius,delta.normalized,delta.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if(!hit.transform.IsChildOf(player.transform) && !hit.collider.transform.IsChildOf(seatRoot))return false;
            return true;
        }
        private bool ClearStanding(Vector3 point)
        {
            float radius=controller.radius-.02f;
            if(!Physics.Raycast(point+Vector3.up*.3f,Vector3.down,out var floor,.7f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
            if(floor.normal.y<.7f || Mathf.Abs(floor.point.y-returnPosition.y)>.25f)return false;
            foreach(var hit in Physics.OverlapCapsule(point+Vector3.up*(radius+.03f),point+Vector3.up*(movement.StandingHeight-radius),radius,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if(!hit.transform.IsChildOf(transform))return false;
            return true;
        }
        public bool CanStand()
        {
            if(!Settled || GetComponent<PlayerNeeds>()?.Toileting==true)return false;
            var forward=seatRotation*Vector3.forward;
            var centre=new Vector3(hipsPosition.x,returnPosition.y,hipsPosition.z);
            foreach(var point in new[]{returnPosition,centre+forward*.8f,centre+seatRotation*Vector3.right*.8f,centre-seatRotation*Vector3.right*.8f})
                if(ClearStanding(point) && ClearRoute(movement,point,Toilet!=null ? Toilet.transform : Seat.EdgeSitting ? Seat.transform.parent : Seat.transform)){exitPosition=point;return true;}
            return false;
        }
        public bool BeginLeave()
        {
            if(!CanStand())return false;
            startEye=EyePosition;startPosition=transform.position;startRotation=transform.rotation;
            Leaving=true;began=Time.time;return true;
        }
        public void Leave()
        {
            if(!Active)return;
            bool leaving=Leaving;
            Seat=null;Toilet=null;Leaving=false;
            controller.enabled=false;
            if(movement.Controlled)transform.SetPositionAndRotation(leaving ? exitPosition : returnPosition,returnRotation);
            if(appearance!=null && appearance.Body!=null)appearance.Body.localRotation=Quaternion.identity;
            posture.Set(PostureState.Standing);controller.enabled=movement.Controlled;
        }
        private void LateUpdate()
        {
            if(!Active)return;
            float t=Mathf.Clamp01((Time.time-began)/(Leaving ? .65f : .75f));
            float blend=Leaving ? 1-Mathf.SmoothStep(0,1,t) : Mathf.SmoothStep(0,1,Mathf.InverseLerp(.45f,.75f,Time.time-began));
            if(movement.Controlled)
            {
                var destination=Leaving ? exitPosition : new Vector3(hipsPosition.x,returnPosition.y,hipsPosition.z);
                float move=Leaving ? Mathf.SmoothStep(0,1,t) : Mathf.SmoothStep(0,1,Mathf.InverseLerp(.25f,.45f,Time.time-began));
                transform.position=Vector3.Lerp(startPosition,destination,move);
                transform.rotation=Quaternion.Slerp(startRotation,Leaving?returnRotation:seatRotation,Mathf.SmoothStep(0,1,Leaving?t:Mathf.Clamp01((Time.time-began)/.25f)));
            }
            if(appearance==null || appearance.ActiveAnimator==null)return;
            var animator=appearance.ActiveAnimator;var body=appearance.Body;
            // The Palace anchor points toward the headboard. Turn to face the foot before reclining,
            // so the head still lands at the eye anchor and the face stays clear of the pillows.
            if(supine)
            {
                float turn=Leaving ? Mathf.SmoothStep(0,1,Mathf.Clamp01(blend*2)) :
                    Mathf.SmoothStep(0,1,Mathf.Clamp01((Time.time-began)/.35f));
                body.localRotation=Quaternion.Euler(-90*blend,180*turn,0);
            }
            else body.localRotation=Quaternion.Slerp(Quaternion.identity,lying?Quaternion.Euler(90,0,0):Quaternion.identity,blend);
            var hips=PlayerAppearance.FindBone(animator,HumanBodyBones.Hips);
            if(hips==null)return;
            var lean=Toilet!=null && appearance.PantsLowered ? seatRotation*Vector3.forward*.035f : Vector3.zero;
            body.position+=(hipsPosition+lean-hips.position)*blend;
            if(!lying)
            {
                SitLeg(animator,HumanBodyBones.LeftUpperLeg,HumanBodyBones.LeftLowerLeg,HumanBodyBones.LeftFoot,blend);
                SitLeg(animator,HumanBodyBones.RightUpperLeg,HumanBodyBones.RightLowerLeg,HumanBodyBones.RightFoot,blend);
                Bend(animator,HumanBodyBones.LeftLowerLeg,HumanBodyBones.LeftFoot,Vector3.down,blend);
                Bend(animator,HumanBodyBones.RightLowerLeg,HumanBodyBones.RightFoot,Vector3.down,blend);
            }
            appearance.RefreshSeatedHands();
        }
        private void SitLeg(Animator animator,HumanBodyBones upper,HumanBodyBones lower,HumanBodyBones foot,float blend)
        {
            var a=PlayerAppearance.FindBone(animator,upper);var b=PlayerAppearance.FindBone(animator,lower);var c=PlayerAppearance.FindBone(animator,foot);
            if(a==null || b==null || c==null)return;
            float thigh=Vector3.Distance(a.position,b.position),shin=Vector3.Distance(b.position,c.position);
            // A tall character raises the knee slightly instead of pushing a foot through the floor.
            float rise=Mathf.Clamp(returnPosition.y+.04f+shin-a.position.y,0,thigh*.6f);
            var direction=seatRotation*Vector3.forward*Mathf.Sqrt(Mathf.Max(.001f,thigh*thigh-rise*rise))+Vector3.up*rise;
            Bend(animator,upper,lower,direction,blend);
        }
        private static void Bend(Animator animator,HumanBodyBones from,HumanBodyBones to,Vector3 direction,float blend)
        {
            var a=PlayerAppearance.FindBone(animator,from);var b=PlayerAppearance.FindBone(animator,to);
            if(a!=null && b!=null)a.rotation=Quaternion.Slerp(a.rotation,Quaternion.FromToRotation(b.position-a.position,direction)*a.rotation,blend);
        }
    }
}
