using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using NatureCalls.Map;
using NatureCalls.Player;
using NatureCalls.Facility;
using NatureCalls.Core;
using NatureCalls.Tasks;
using NatureCalls.UI;
using UnityEngine.InputSystem;
using PlayerInput=NatureCalls.Input.PlayerInput;

namespace NatureCalls.Archive
{
    internal sealed partial class TutorialDirector
    {

        Prison jail;
        PrisonDay day;
        Prison.Prisoner me;
        PrisonRope rope;
        PrisonDig dig;
        Movement peer;
        void SetupPrison()
        {
            jail=Prison.Current;day=jail.Day;
            jail.Practise(Id=="life"?Rank.Lifer:Id=="short"?Rank.Detained:Rank.Condemned);
            me=jail.Find(actor);mop=jail.Mop;
            if(Id=="life" && Step==0){photo=new ModelPreviewRenderer();photo.Show("portrait",actor.transform);}
            rope=FindFirstObjectByType<PrisonRope>();dig=FindFirstObjectByType<PrisonDig>();
        }
        void JumpDay(int period,float offset)
        {
            day.Show(day.Timetable[period].Start+offset,true,false);
            me.Inmate.GateAt=0;
            jail.Advance(.01f);
        }
        void PrisonPeer(Vector3 at)
        {
            peer=Peer(at);
            jail.Register(peer,1);
            var other=day.Inmates[1];other.Present=true;other.Cell=1;other.Rank=Rank.Lifer;
        }
        void PreparePrison()
        {
            if(Id=="short" && Step==2)stain=Drop(new Vector3(0,.025f,5),false,true);
            if(Id=="death")
            {
                if(Step==0)Ready();
                if(Step==4)PrisonPeer(new Vector3(0,.025f,6));
                return;
            }
            if(Id!="life")return;
            if(Step==2)
            {
                if(day.Index==0 && day.CheckIn<0)jail.Advance(day.Left+.2f);
                else JumpDay(1,.25f);
                Ready();
                seat=jail.Pits[0];
                PrisonPeer(new Vector3(-1.5f,.025f,13.55f));
                peer.LookAt(seat.TargetCenter);peer.SetPitch(67);
                seat.Sit(peer);
            }
            if(Step==3)
            {
                if(seat)seat.Eject(actor);
                if(peer){day.Leave(1);jail.At(1).Player=null;Destroy(peer.gameObject);}
                if(day.Index==1)jail.Advance(day.Left+.1f);else JumpDay(2,.1f);
                stain=Drop(new Vector3(0,.025f,6),true,true);
            }
            if(Step==4)
            {
                JumpDay(5,day.Timetable[5].Length-12);
                seat=jail.Pits[0];Ready();
            }
        }
        bool CheckedIn(Vector3 point)
        {
            if(Part==0)
            {
                if(Next("站在黄线内   ·   等待查人",jail.OnPost(0),point))jail.Advance(Mathf.Max(0,day.CheckIn-1.5f));
                return false;
            }
            if(jail.OnPost(0) && day.CheckIn>=0)jail.Advance(Time.deltaTime);
            return Guide("保持到位    ·    查人 "+Mathf.Max(day.CheckIn,0).ToString("F1")+" s",day.CheckIn<0 && !day.Locked(0),point);
        }
        bool Inside()
        {
            if(Id=="short")
            {
                if(Step==0)return CheckedIn(jail.Post.position);
                if(Step==1)return Guide("E  取拖把   ·   拘役可随时入厕",mop.PickedUpBy==actor,mop.AimPoint);
                feedback="本次已清扫  ·  失职可能与先交差者换级";
                if(stain && stain.Dry && !me.Inmate.Mopped)return Missing();
                return Guide("F  按住清理他人湿污",me.Inmate.Mopped && facts.Contains("Mop"),stain?stain.transform.position:At);
            }
            if(Id=="death")
            {
                var pot=jail.Pot;
                switch(Step)
                {
                    case 0:return Guide(input.IsToileting?"等待落入桶内":"C  站在桶口上方外排",pot.Count>0,pot.transform.position);
                    case 1:return Guide("E  提起便桶",pot.PickedUpBy==actor,pot.AimPoint);
                    case 2:return Guide("F  倒桶",pot.Count==0 && facts.Contains("ChamberPot"));
                    case 3:return Guide(input.HeldItem?"E  先放下便桶":"E  拉绳堵住二号坑",jail.Pits[1].Clogged && facts.Contains("rope"),rope.AimPoint);
                    default:
                        if(Part==0)
                        {
                            if(Next("E  按住挖地道   "+(day.Tunnel/jail.Config.Dig).ToString("P0"),day.TunnelOpen,dig.AimPoint))
                                jail.Advance(day.CheckIn+.05f);
                            return false;
                        }
                        return Guide("1  地道被发现  ·  供出同伴换级",me.Rank==Rank.Lifer && day.Informer<0);
                }
            }
            switch(Step)
            {
                case 0:return Guide("终身监禁   ·   "+(me.Inmate.Cell+1)+" 号牢房",me.Rank==Rank.Lifer && since>2.3f);
                case 1:return CheckedIn(jail.Line(me.Inmate.Cell).position);
                case 2:
                    if(Part==0)Next(seat.Occupant==peer?"E  空手挤下便意更低的占用者":seat.CanSit(actor)?"C  入座":"靠近并看向坑位",seat.Occupant==actor && seat.SeatReady,seat.TargetCenter);
                    else return Guide("E  起身   ·   进入劳务时段",!seat.IsOccupied);
                    return false;
                case 3:
                    if(Part==0)
                    {
                        if(Next(input.HeldItem?"Tab  换到空手":"F  空手按住刮除干污",me.Inmate.Served>0 && facts.Contains("labor"),stain?stain.transform.position:At))
                            jail.Advance(day.CheckIn+.05f);
                        return false;
                    }
                    return Guide("劳务已验收   ·   等待放行",day.CheckIn<0 && since>1 && idle>1.2f);
                default:
                    if(Part==0)Next(seat.CanSit(actor)?"C  入座":"熄灯前  ·  前往一号坑",seat.Occupant==actor && seat.SeatReady,seat.TargetCenter);
                    else if(Part==1)Next("C  排便   ·   未处理会追加到床上",!needs.CanRelease && !needs.Toileting && needs.Unwiped);
                    else
                    {
                        double area=Area();jail.Advance(day.Left+.1f);
                        feedback=$"熄灯   ·   床铺追加 {Math.Max(0,Area()-area):F3} m²";
                        return jail.Ended;
                    }
                    return false;
            }
        }
    }
}
