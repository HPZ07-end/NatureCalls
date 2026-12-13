using NatureCalls.Player;
using UnityEngine;
namespace NatureCalls.Facility
{
    public sealed partial class Toilet
    {
        private ushort palaceSeatState;
        private float seatReadyAt, standAt;
        public bool PalaceSeated => palaceSeatState != 0;
        public bool SeatReady => palaceSeatState == 1 && Time.time >= seatReadyAt;
        public Vector3 SittingPosition => TargetCenter + SittingRotation * Vector3.forward * .12f + Vector3.up * .12f;
        public Quaternion SittingRotation
        {
            get { var front=Vector3.ProjectOnPlane(Anchor.position-TargetCenter,Vector3.up);return Quaternion.LookRotation(front.sqrMagnitude>.001f?front:transform.forward,Vector3.up); }
        }
        public bool CanSit(Movement player)
        {
            if (!Map.MapRules.Current.Full || Map.PalaceRound.Current?.Ended == true || !CanSeat(player) || IsOccupied || IsBroken || IsBackflow ||
                player.Airborne || player.IsTraversing || player.Immobile || player.GetComponent<Posture>().IsResting ||
                player.GetComponent<PlayerNeeds>() is { Vomiting:true } || player.GetComponent<PlayerNeeds>() is { Toileting:true }) return false;
            var delta=TargetCenter-player.ViewOrigin;float along=Vector3.Dot(delta,player.ViewRay.direction);
            return Vector3.ProjectOnPlane(player.transform.position-TargetCenter,Vector3.up).magnitude<=1.2f && along>0 &&
                Vector3.Angle(player.ViewRay.direction,delta)<=35 && FurniturePose.ClearRoute(player,SittingPosition,transform);
        }
        public bool Sit(Movement player)
        {
            if(!waterAuthority || !CanSit(player))return false;
            Occupant=player;palaceSeatState=1;seatReadyAt=Time.time+.75f;ShowSeat();return true;
        }
        public bool Stand(Movement player)
        {
            if(!waterAuthority || Occupant!=player || !SeatReady || player.GetComponent<PlayerNeeds>().Toileting)return false;
            var pose=player.GetComponent<FurniturePose>();
            if(pose==null || !pose.BeginLeave())return false;
            palaceSeatState=2;standAt=Time.time+.65f;return true;
        }
        private void ShowSeat()
        {
            if(Occupant==null)return;
            var pose=Occupant.GetComponent<FurniturePose>() ?? Occupant.gameObject.AddComponent<FurniturePose>();
            if(palaceSeatState==1)pose.Enter(this);
            else if(palaceSeatState==2 && !pose.Leaving)pose.BeginLeave();
        }
        private void TickSeat()
        {
            if(palaceSeatState==0)return;
            if(Occupant==null){palaceSeatState=0;return;}
            ShowSeat();
            if(waterAuthority && palaceSeatState==2 && Time.time>=standAt)ReleaseSeat();
        }
        private void ApplySeatState(ushort value)
        {
            if(value==palaceSeatState){ShowSeat();return;}
            if(value==0){ReleaseSeat();return;}
            palaceSeatState=value;seatReadyAt=Time.time+.75f;ShowSeat();
        }
        private void ReleaseSeat()
        {
            if(Occupant!=null && Occupant.GetComponent<FurniturePose>() is {} pose && pose.Toilet==this)pose.Leave();
            palaceSeatState=0;Occupant=null;
        }
    }
}
