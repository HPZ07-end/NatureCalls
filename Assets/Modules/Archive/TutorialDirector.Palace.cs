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

        Toilet seat;
        ToiletFlushButton button;
        Mop mop;
        PaperRoll roll;
        Mess stain;
        Vector3 start,look,walk;
        double before,finalArea;
        int flushes;
        Item tool;
        RepairPoint fault;
        PipeControl valve,inlet;
        Door door;
        PalaceTaskView journal;
        PalaceTaskManager tasks;
        PalaceRound clock;
        Spray spray;
        PalaceItem gift;
        bool spraying;
        const string Job="BA-03";
        static Vector3 Floor(Vector3 p){p.y=MessLook.FloorBelow(p).y+.04f;return p;}
        void SetupPalace()
        {
            clock=PalaceRound.Current;spray=actor.GetComponent<Spray>();
            journal=FindFirstObjectByType<PalaceTaskView>();tasks=PalaceTaskManager.Current;
            tasks.BeginRoundWithTasks(0,actor,new[]{"WG-01",Job,"BA-05","HA-07","DI-06"},55);
            if(journal){journal.Rebuild();journal.SelectRow(0);if(Id!="court")journal.Canvas.enabled=false;}
            if(Id=="pipe")
            {
                var wheel=Near<PalaceTaskObject>(At,t=>t.ObjectId=="ba05_valve");
                valve=Near<PipeControl>(wheel?wheel.transform.position:At,c=>c.Action==PipeAction.Valve && !c.Internal && c.Shape && c.Pipe &&
                    c.Pipe.Sink && c.Pipe.InletRepair && c.Pipe.InletRepair.HitArea && c.Pipe.InletRepair.Config &&
                    c.Pipe.InletRepair.Config.RequiredTool==RepairToolKind.Wrench);
                if(!valve)return;
                fault=valve.Pipe.InletRepair;
                // BA-05 overlays this same valve and faucet with independent task state.
                // Keep its models, but let the practice use the underlying plumbing.
                foreach(var fixture in FindObjectsByType<PalaceTaskObject>(FindObjectsSortMode.None))
                    if(fixture.ObjectId is "ba05_valve" or "ba05_faucet")fixture.enabled=false;
                // The inlet trigger sits above the valve on the same sightline.
                inlet=Near<PipeControl>(valve.AimPoint,c=>c.Pipe==valve.Pipe && c.Action==PipeAction.Inlet);
                if(inlet)inlet.enabled=false;
                var sink=valve.Pipe.Sink.transform;
                tool=Near<Item>(sink.position,t=>fault.Config.Accepts(t));
                if(!tool)return;
                fault.Break();
                var feet=sink.position+sink.forward*1.05f;
                Put(tool,feet-sink.forward*.54f+Vector3.up*.18f);
                Place(feet+Vector3.up*.05f,tool.AimPoint);
                return;
            }
            seat=FindObjectsByType<Toilet>(FindObjectsSortMode.None).Where(t=>t.Anchor && t.GetComponentInChildren<ToiletFlushButton>())
                .OrderByDescending(t=>t.GetComponentInChildren<PaperRoll>()!=null).ThenBy(t=>t.transform.position.x).FirstOrDefault();
            if(!seat)seat=Near<Toilet>(At,t=>t.Anchor);
            if(Id=="call")
            {
                foreach(var candidate in FindObjectsByType<Toilet>(FindObjectsSortMode.InstanceID))
                {
                    if(!candidate.Anchor)continue;
                    var spot=Floor(candidate.TargetCenter+candidate.SittingRotation*Vector3.forward*.85f);
                    Place(spot,candidate.TargetCenter);
                    if(!FurniturePose.ClearRoute(actor,candidate.SittingPosition,candidate.transform))continue;
                    seat=candidate;break;
                }
            }
            button=Near<ToiletFlushButton>(seat.TargetCenter,b=>b.Toilet==seat);
            var front=seat.SittingRotation*Vector3.forward;
            walk=Floor(seat.TargetCenter+front*.85f);
            roll=seat.GetComponentInChildren<PaperRoll>()??Near<PaperRoll>(walk);
            mop=Near<Mop>(walk);
            if(Id=="court")
            {
                var station=tasks.GetObject(tasks.GetDefinition(Job).Steps[0].ObjectId) as Component;
                Vector3 target=station?station.transform.position:seat.TargetCenter;
                var near=Near<Toilet>(target,t=>t.Anchor);
                var pos=Floor(near.TargetCenter+near.SittingRotation*Vector3.forward*.92f);
                Place(pos,target);return;
            }
            var right=Vector3.Cross(Vector3.up,front);
            start=Floor(seat.TargetCenter+front*1.52f);
            if(Physics.CheckCapsule(start+Vector3.up*.34f,start+Vector3.up*1.4f,.24f,~0,QueryTriggerInteraction.Ignore))
                start=walk+right*.34f;
            Place(Step==0?start:walk,seat.TargetCenter);
            look=actor.ViewRay.direction;
            Put(mop,walk+right*.35f+Vector3.up*.16f);
            if(Id=="clog"){seat.Clog();tool=Near<Plunger>(At);}
            if(Id=="drink" || Id=="key")
            {
                tool=Near<PalaceItem>(At,t=>t.Spec?.model==(Id=="drink"?"Coffee":"Key"));
                door=Near<Door>(At,d=>!d.Locked);
                if(Id=="key" && door)door.SetOpen(false);
            }
            if(tool)
            {
                Put(tool,walk-right*.3f+Vector3.up*.3f);
                actor.LookAt(tool.AimPoint);
            }
        }
        void PreparePalace()
        {
            if(Id=="call" && Step==3)
            {
                Ready();flushes=seat.FlushCount;
                if(mop && !mop.PickedUpBy)mop.ApplySharedRest(start+seat.SittingRotation*Vector3.right*.75f+Vector3.up*.12f,mop.transform.rotation);
                if(roll)
                {
                    roll.ApplyUses(8);
                    if(!roll.transform.IsChildOf(seat.transform))roll.ApplySharedRest(seat.TargetCenter+seat.SittingRotation*Vector3.right*.68f+Vector3.up*.24f,roll.transform.rotation);
                }
            }
            if(Id=="call" && Step==4)
            {
                var point=Floor(At+actor.transform.forward*.72f+Vector3.up*.3f);
                stain=Drop(point);before=Area();
                Put(mop,At+actor.transform.right*.36f+Vector3.up*.18f);
            }
            if(Id=="court" && Step==3)
            {
                if(trip.checkpoint==3 && lesson.Progress.done.Contains("court.job"))
                {
                    var prior=tasks.GetTask(Job);
                    prior.Completed=true;prior.Rewarded=true;
                    journal.Rebuild();
                }
                clock.Advance(clock.NextBellIn-4);
            }
            if(Id=="court" && Step==4)
            {
                var me=StoolOutput.AuthorOf(actor);
                stain=world.Messes.Where(t=>t && t.Portion.Present && t.Portion.Author.Equals(me)).OrderBy(t=>(t.transform.position-At).sqrMagnitude).FirstOrDefault();
                Put(mop,At+actor.transform.right*.4f+Vector3.up*.2f);
                before=Area();
            }
        }
        bool Call()
        {
            switch(Step)
            {
                case 0:return Guide("WASD  走近光圈  ·  移动鼠标转身",Vector3.Distance(At,start)>.2f && Vector3.Distance(At,walk)<.65f && Vector3.Angle(look,actor.ViewRay.direction)>3,walk);
                case 1:
                    if(!mop)return Missing();
                    if(Part==0)Next("E  对准拖把拿起",mop.PickedUpBy==actor,mop.AimPoint);
                    else if(Part==1)Next("Tab  切换到另一只手",mop.PickedUpBy==actor && input.ActiveHand!=mop.HeldSide);
                    else if(Part==2)Next("Tab  切回拖把",input.HeldItem==mop);
                    else return Guide("E  轻按放下拖把",!mop.PickedUpBy);
                    return false;
                case 2:
                    for(int n=0;n<Mathf.CeilToInt(Time.deltaTime*500)&& (!needs.Transit.Slowed||!needs.CanRelease)&&!needs.Transit.Pain;n++)needs.Advance(.05f);
                    return Guide($"肠道储量 ≠ 便意    ·    {needs.Urgency:0}    "+(needs.CanRelease?"可以主动排便":"等待收缩"),needs.CanRelease && since>3.5f);
                case 3:
                    if(Part==0)Next(seat.CanSit(actor)?"C  入座":"靠近马桶  ·  低头看向碗内",seat.Occupant==actor,seat.TargetCenter);
                    else if(Part==1)Next(input.IsToileting?"排便中…":PlayerInput.CanBeginToileting(actor,seat)?"C  坐稳后排便":"等待坐稳",needs.Unwiped && seat.BowlStools>0);
                    else if(Part==2)Next("E  取纸",input.HeldItem is PaperRoll || !needs.Unwiped,roll?roll.AimPoint:seat.TargetCenter);
                    else if(Part==3)Next("F  持纸按住擦拭    ·    "+needs.PaperRequired,!needs.Unwiped && !needs.HandsDirty);
                    else if(Part==4)Next("E  起身",seat.Occupant!=actor);
                    else return Guide(input.HeldItem?"E  放下卷纸":"E  按冲水按钮",seat.FlushCount!=flushes,button?button.AimPoint:seat.TargetCenter);
                    return false;
                default:return Clean();
            }
        }
        bool Missing()=>Guide("F2  重建本段练习",false);
        bool Clean()
        {
            if(!mop)return Missing();
            if(stain && stain.gameObject.activeInHierarchy && stain.Dry)return Missing();
            if(Part==0){Next(mop.PickedUpBy==actor?"Tab  切回拖把":input.HeldItem?"Tab  换空手或 E 放下物品":"E  拿起拖把",input.HeldItem==mop,mop.AimPoint);return false;}
            if((!stain || !stain.gameObject.activeInHierarchy) && facts.Contains("area"))
            {
                double area=Area();
                if(area<before)
                {
                    finalArea=area;
                    feedback=Id=="call"?"留下的越少，排名越高。":"皇家印记   /   清除 "+(before-area).ToString("F3")+" m²";
                    return true;
                }
            }
            return stain?Guide($"F  按住并来回擦    ·    个人 {before:F3} m²   {input.CleaningProgress:P0}",false,stain.transform.position):Missing();
        }
        bool Court()
        {
            if(Id!="court")
            {
                if(!tool)return Missing();
                if(Step==0)return Guide("E  "+lesson.labels[0],tool.PickedUpBy==actor,tool.AimPoint);
                if(Id=="pipe")
                {
                    if(!fault || !valve)return Missing();
                    if(fault.CompletionCount>0 && fault.State==RepairState.Normal)return true;
                    if(tool.PickedUpBy!=actor)return Guide("E  重新拿起扳手",false,tool.AimPoint);
                    var pipe=valve.Pipe;
                    if(pipe.Supplied)
                        return Guide(pipe.Repairer!=0?$"保持靠近  ·  正在关水 {pipe.Progress:P0}":"对准洗手台下方金圈，按 E 关闭供水阀",false,valve.AimPoint);
                    if(valve.enabled && inlet)
                    {
                        valve.enabled=false;
                        inlet.enabled=true;
                    }
                    if(input.HeldItem!=tool)return Guide("切换到拿扳手的手",false,fault.AimPoint);
                    if(pipe.Repairer!=0 || fault.State==RepairState.Repairing)
                        return Guide($"保持靠近  ·  维修中 {Mathf.Max(pipe.Progress,fault.Progress):P0}",false,fault.AimPoint);
                    return Guide("对准洗手台接头，按 F 用扳手维修",false,fault.AimPoint);
                }
                if(Id=="clog")return Guide("F  靠近马桶按住疏通   ·   "+seat.WaterPrompt,!seat.Blocked && (facts.Contains("Plunger") || input.HeldItem==tool),seat.TargetCenter);
                if(Id=="drink")return Guide("F  使用咖啡壶",facts.Contains("Coffee"));
                if(!door)return Missing();
                var key=(PalaceItem)tool;
                return Guide(Step==1?"F  对准关闭的门上锁":"F  对准锁住的门开锁",Step==1?!key.CanLock && door.Locked:!key.CanUnlock && !door.Locked,door.AimPoint);
            }
            switch(Step)
            {
                case 0:return Guide("2  选中「更换厕纸」",journal && journal.SelectedId==Job);
                case 1:return Guide("跟随金色标记    ·    空手拆芯  /  取卷  /  安装  /  调整",tasks.GetTask(Job).Completed);
                case 2:
                    if(!gift)gift=input.LastReward;
                    return gift?Guide("E  捡起落地的赏赐",gift.PickedUpBy==actor,gift.AimPoint):Missing();
                case 3:
                    if(spray.Phase==SprayPhase.None && !spraying && clock.BellsRung<PalaceRound.Bells)
                    {
                        if(clock.NextBellIn>10)clock.Advance(clock.NextBellIn-(clock.Owed(actor)>0?5:2));
                        else clock.Advance(Time.deltaTime);
                    }
                    if(spray.Phase==SprayPhase.Spraying)spraying=true;
                    if(!spraying && tasks.CompletedCount>=4)
                    {
                        if(clock.BellsRung==4)stain=Drop(Floor(At+actor.transform.forward*.8f));
                        return Guide("已达标  ·  本次无需喷射",clock.BellsRung==4);
                    }
                    return Guide(spray.Phase!=SprayPhase.None?"A / D  转向避障":$"钟声 {clock.BellsRung+1}   ·   尚欠 {clock.Owed(actor)} 项   {clock.NextBellIn:0} s",spraying && spray.Phase==SprayPhase.None);
                default:return Clean();
            }
        }
    }
}
