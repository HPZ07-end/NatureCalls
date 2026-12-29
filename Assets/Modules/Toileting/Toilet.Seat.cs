using NatureCalls.Player;
using UnityEngine;
namespace NatureCalls.Facility
{
    public sealed partial class Toilet
    {
        private ushort seatState;
        private float seatReadyAt, standAt;
        public bool Seated => seatState != 0;
        public bool SeatReady => seatState == 1 && Time.time >= seatReadyAt;
        public Vector3 SittingPosition => TargetCenter + SittingRotation * Vector3.forward * .12f + Vector3.up * .12f;
        public Quaternion SittingRotation
        {
            get { var front=Vector3.ProjectOnPlane(Anchor.position-TargetCenter,Vector3.up);return Quaternion.LookRotation(front.sqrMagnitude>.001f?front:transform.forward,Vector3.up); }
        }
        public bool CanSit(Movement player)
        {
            if (!Map.MapRules.Current.Full || NatureCalls.Map.Match.Frozen || !CanSeat(player) || Map.MapRules.Current.Prison && !Map.Prison.Current.MaySit(player) || IsOccupied || IsBroken || IsBackflow ||
                player.Airborne || player.IsTraversing || player.Immobile || player.GetComponent<Posture>().IsResting ||
                player.GetComponent<PlayerNeeds>() is { Vomiting:true } || player.GetComponent<PlayerNeeds>() is { Toileting:true }) return false;
            var delta=TargetCenter-player.ViewOrigin;float along=Vector3.Dot(delta,player.ViewRay.direction);
            return Vector3.ProjectOnPlane(player.transform.position-TargetCenter,Vector3.up).magnitude<=1.2f && along>0 &&
                Vector3.Angle(player.ViewRay.direction,delta)<=35 && FurniturePose.ClearRoute(player,SittingPosition,transform);
        }
        public bool Sit(Movement player)
        {
            if(!waterAuthority || !CanSit(player))return false;
            if (Map.MapRules.Current.Prison) Archive.ArchiveTracker.Report(player, "pit");
            Occupant=player;seatState=1;seatReadyAt=Time.time+.75f;ShowSeat();return true;
        }
        public bool Stand(Movement player)
        {
            if(!waterAuthority || Occupant!=player || !SeatReady || player.GetComponent<PlayerNeeds>().Toileting)return false;
            var pose=player.GetComponent<FurniturePose>();
            if(pose==null || !pose.BeginLeave())return false;
            seatState=2;standAt=Time.time+.65f;return true;
        }
        /// <summary>Authority only: off the seat at once, in the middle of anything.</summary>
        internal void Eject(Movement player) { if (Occupant == player) ReleaseSeat(); }
        private void ShowSeat()
        {
            if(Occupant==null)return;
            var pose=Occupant.GetComponent<FurniturePose>() ?? Occupant.gameObject.AddComponent<FurniturePose>();
            if(seatState==1)pose.Enter(this);
            else if(seatState==2 && !pose.Leaving)pose.BeginLeave();
        }
        private void TickSeat()
        {
            if(seatState==0)return;
            if(Occupant==null){seatState=0;return;}
            ShowSeat();
            if(waterAuthority && seatState==2 && Time.time>=standAt)ReleaseSeat();
        }
        private void ApplySeatState(ushort value)
        {
            if(value==seatState){ShowSeat();return;}
            if(value==0){ReleaseSeat();return;}
            seatState=value;seatReadyAt=Time.time+.75f;ShowSeat();
        }
        private void ReleaseSeat()
        {
            if(Occupant!=null && Occupant.GetComponent<FurniturePose>() is {} pose && pose.Toilet==this)pose.Leave();
            seatState=0;Occupant=null;
        }
    }
}
