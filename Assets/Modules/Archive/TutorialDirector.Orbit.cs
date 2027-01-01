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

        SpacePracticeRound orbit;
        SpacePracticeNeeds pilot,patient;
        SpaceOxygenStation station;
        SpaceWallRepair breach;
        SpaceHandrail rail;
        SpaceAED aed;
        SpaceVacuum vacuum;
        SpaceBrush brush;
        SpaceWasteBounce particle;
        Transform shelter;
        MeshCollider capsule;
        float oldAir,initialY;
        bool charged;
        void SetupOrbit()
        {
            pilot=actor.GetComponent<SpacePracticeNeeds>();orbit=world.GetComponent<SpacePracticeRound>();
            rail=Near<SpaceHandrail>(At,r=>r.Panel);
            station=FindFirstObjectByType<SpaceOxygenStation>();
            capsule=Near<MeshCollider>(At,c=>c.name.StartsWith("Capsule_HollowShell",StringComparison.Ordinal));
            shelter=GameObject.Find("Emergency shelter").transform;
            vacuum=FindFirstObjectByType<SpaceVacuum>();brush=FindFirstObjectByType<SpaceBrush>();
            if(Id=="patch")
            {
                breach=Near<SpaceWallRepair>(At,r=>r.Plate && r.Hammer);
                breach.Preview.SetBroken(true);
            }
            if(Id=="aed")
            {
                aed=FindFirstObjectByType<SpaceAED>();
                peer=Peer(At+actor.transform.forward*1.5f);
                patient=peer.gameObject.AddComponent<SpacePracticeNeeds>();
                patient.TrainingPatient=true;patient.SetHealth(0);
            }
            start=At;initialY=start.y;
        }
        void PrepareOrbit()
        {
            if(Id!="orbit")return;
            if(Step==1)
            {
                pilot.Advance(42);Ready();orbit.TrainingAir(72);oldAir=orbit.Air;
            }
            if(Step==3)orbit.StartRadiation();
        }
        bool Orbit()
        {
            if(Id=="aed")
            {
                if(!aed || !patient)return Missing();
                if(Step==0)return Guide("B 舱按 E 开壁柜，再按 E 拿 AED",input.HeldItem==aed,aed.AimPoint);
                if(Step==1)return Guide("E  对准伤员进入救援",input.Rescue!=null,patient.transform.position+Vector3.up);
                if(patient.Incapacitated && input.Rescue==null)
                {
                    Step=input.HeldItem==aed?1:0;
                    BeginStep();return false;
                }
                return Guide("鼠标拖动两片电极，确认电击后退出监护",!patient.Incapacitated && input.Rescue==null,patient.transform.position+Vector3.up);
            }
            if(Id=="patch")
            {
                if(!breach)return Missing();
                bool sheet=breach.Plate.PickedUpBy==actor,hammer=breach.Hammer.PickedUpBy==actor;
                if(Step==0)return Guide(!sheet && !breach.PlateAligned?"E  拿起钢板":"Tab  换空手  ·  E 拿锤子",hammer && (sheet||breach.PlateAligned),!sheet && !breach.PlateAligned?breach.Plate.AimPoint:breach.Hammer.AimPoint);
                if(Step==1)return Guide(input.HeldItem==breach.Plate?"F  安装钢板":"Tab  切换到钢板",breach.PlateAligned,breach.AimPoint);
                return Guide(input.HeldItem==breach.Hammer?"F  持续修理   "+input.SpaceRepairProgress.ToString("P0"):"Tab  切换到锤子",!breach.Leaking && facts.Contains("hammer"),breach.AimPoint);
            }
            switch(Step)
            {
                case 0:
                    if(!rail)return Missing();
                    var flight=actor.GetComponent<SpaceHandrailFlight>();
                    if(Part==0)Next("WASD  喷气移动，松键停下",Vector3.ProjectOnPlane(At-start,Vector3.up).magnitude>.38f,start+(actor.ViewOrigin-At)+actor.transform.forward*1.5f);
                    else if(Part==1)
                    {
                        if(Next("Space  上升",At.y>initialY+.4f,At+Vector3.up))initialY=At.y;
                    }
                    else if(Part==2)Next("Ctrl  下降",At.y<initialY-.32f,At+Vector3.down);
                    else if(Part==3)
                    {
                        if(Next("E  抓住扶手",flight && flight.Holding,rail.AimPoint))start=At;
                    }
                    else if(flight && flight.Holding)
                    {
                        charged|=flight.Charge>.12f;
                        return Guide("Space  蓄力松开，不耗气    "+flight.Charge.ToString("P0"),false,At+actor.ViewRay.direction*2);
                    }
                    else if(flight && charged && Vector3.Distance(At,start)>.2f)return true;
                    else if(!flight || !flight.Flying){Part=3;charged=false;}
                    return false;
                case 1:
                    if(!capsule || !station)return Missing();
                    var point=capsule.transform.TransformPoint(capsule.sharedMesh.bounds.center);
                    if(Part==0)Next("E  打开厕所胶囊  ·  移入内部",pilot.InsideCapsule(),point);
                    else if(Part==1)Next("V  胶囊内排尿   ·   储尿 "+orbit.CollectedUrine.ToString("0"),pilot.Bladder<1 && orbit.CollectedUrine>0,point);
                    else if(Part==2)Next("C  胶囊内直接排便",needs.Unwiped && pilot.InsideCapsule() && facts.Contains("capsule"),point);
                    else if (!orbit.Power.On(SpaceDevice.Oxygen))
                    {
                        var panel = SpacePowerConsole.Current;
                        if (!panel) return Missing();
                        string hint = !panel.IsOpenFor(actor) ? "E  打开 B 舱驾驶台配电箱" :
                            panel.Selected == SpaceDevice.None ? "E  选择空闲的绿灯厕所" : "E  在配电箱选橙灯制氧机";
                        return Guide(hint, false, panel.AimPoint);
                    }
                    else return Guide(orbit.OxygenProcessing?"制氧中   ·   "+orbit.OxygenProcessRemaining.ToString("0.0")+" s":station.Confirming?"E  确认制氧":"E  查看 D 舱制氧站",facts.Contains("oxygen") && orbit.Air>oldAir && !orbit.OxygenProcessing,station.AimPoint);
                    return false;
                case 2:
                    if(!vacuum||!brush)return Missing();
                    var tool=Part==0?(SpaceRepairItem)vacuum:Part==2?brush:null;
                    if(tool && tool.PickupContainer && !tool.PickupContainer.IsOpen &&
                        tool.transform.IsChildOf(tool.PickupContainer.transform))
                        return Guide("D 舱按 E 打开工具柜",false,tool.PickupContainer.Shape.bounds.center);
                    if(Part==0)
                    {
                        if(Next("E  拿起吸尘器，离开柜门再清理",input.HeldItem==vacuum,vacuum.AimPoint))Pollute(false);
                    }
                    else if(Part==1)
                    {
                        if(particle && particle.Attached)return Missing();
                        Next("F  吸取漂浮物   ·   "+Rate(),facts.Contains("SpaceVacuum"),particle?particle.transform.position:At);
                    }
                    else if(Part==2)
                    {
                        if(Next("Tab 换空手，按 E 取柜内清洁刷",input.HeldItem==brush,brush.AimPoint))Pollute(true);
                    }
                    else return Guide("F  持续刷洗附着物   ·   "+Rate(),facts.Contains("SpaceBrush"),particle?particle.transform.position:At);
                    return false;
                default:
                    if(orbit.IsSheltered(actor))return Guide("屏蔽生效  ·  等待辐射结束",orbit.Radiation==SpacePracticeRound.RadiationStage.Idle);
                    return Guide("E  进入 B 舱蓝盾区  ·  关闭屏蔽门",false,shelter.position);
            }
        }
        string Rate()=>SpacePracticeRound.AirRate(orbit.Pollution,orbit.LeakCount,input.Thrusting?1:0).ToString("F2")+" %/s";
        void Pollute(bool surface)
        {
            var waste=SpaceWaste.Spawn(actor,false,StoolKind.Soft,36);
            particle=waste.GetComponentInChildren<SpaceWasteBounce>();
            var body=particle.GetComponent<Rigidbody>();body.linearVelocity=Vector3.zero;
            if(!surface)return;
            var ray=new Ray(actor.ViewOrigin,Vector3.down);
            if(Physics.Raycast(ray,out var hit,30,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                particle.Attach(hit.point+hit.normal*.02f,hit.normal,Mess.Now);
            else particle.Attach(At,Vector3.up,Mess.Now);
        }
    }
}
