using System.Collections.Generic;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Facility
{
    public sealed class PalacePipeControl : InteractableComponent, IInteractableProvider
    {
        public PalacePipe Pipe;
        public PalacePipeAction Action;
        public float Duration=1;
        public bool Internal, NeedsCover;
        public Collider Shape;
        public Transform Lever;
        public override int Priority => 120;
        public override bool Owns(Transform hit)=>base.Owns(hit) || Pipe.InteractionSurface!=null && (hit==Pipe.InteractionSurface || hit.IsChildOf(Pipe.InteractionSurface));
        public IEnumerable<IInteractable> Interactables { get { yield return this; } }
        public override Vector3 AimPoint => Shape != null ? Shape.bounds.center : transform.position;
        private bool Reach(Movement p) => p!=null && Shape!=null && Vector3.Distance(p.ViewOrigin, Shape.ClosestPoint(p.ViewOrigin))<=1.5f &&
            AimPoint.y-p.transform.position.y<=p.Profile.ReachHeight && (!Internal || p.Profile.ReachHeight<1.8f) && Visible(p);
        private bool Visible(Movement p)
        {
            var delta=AimPoint-p.ViewOrigin;
            foreach(var hit in Physics.RaycastAll(p.ViewOrigin,delta.normalized,delta.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if(!hit.transform.IsChildOf(p.transform) && !hit.transform.IsChildOf(transform) && !(Pipe.InteractionSurface!=null && hit.transform.IsChildOf(Pipe.InteractionSurface)))return false;
            return true;
        }
        public bool CanWork(Movement p)
        {
            if (!Reach(p) || p.Immobile || p.GaitFalling || p.IsTraversing || p.GetComponent<Posture>()?.IsResting==true ||
                p.GetComponent<PlayerNeeds>()?.Toileting==true || p.GetComponent<PlayerNeeds>()?.Vomiting==true) return false;
            var held=Item.FindCarriedBy(p);
            if (NeedsCover && !Pipe.CoverOpen) return false;
            return Action switch {
                PalacePipeAction.Filter => Pipe.Water.Load>0,
                PalacePipeAction.Handle => held is Wrench && Pipe.HandleFault,
                PalacePipeAction.Clear => held is Plunger && !Pipe.Supplied && Pipe.Water.Load>0,
                PalacePipeAction.Inlet => held is Wrench && !Pipe.Supplied && Pipe.InletFault,
                PalacePipeAction.Regulator => held is Wrench && !Pipe.Supplied && Pipe.RegulatorRepair!=null && Pipe.RegulatorRepair.State!=RepairState.Normal,
                PalacePipeAction.Float => Pipe.FloatFault && (Internal || held is Wrench),
                PalacePipeAction.Cover => Internal || held is Wrench,
                _ => true };
        }
        public override bool CanInteract(InteractionContext c) => !c.Busy && Reach(c.Player) && (Pipe.Toilet==null || Item.FindCarriedBy(c.Player) is not PaperRoll && (Action==PalacePipeAction.Inspect || !c.Player.Controlled || Map.Match.Mode==Map.MatchMode.Networked && !c.Online || UI.PalaceToiletDetails.IsSelected(Pipe.Toilet,c.Player)));
        public override string Prompt(InteractionContext c) => Pipe.Toilet!=null ? ActionLabel() : Pipe.Progress>0 ? $"维修中 {Pipe.Progress:P0}" :
            $"{ActionLabel()} · {Pipe.Diagnosis} · {Pipe.DrainDiagnosis} · 存水 {Pipe.Water.Volume:0.0} L";
        public string MenuLabel=>ActionLabel();
        private string ActionLabel() => Action switch { PalacePipeAction.Inspect=>"查看马桶状态", PalacePipeAction.Valve => Pipe.ValveOpen?"关闭供水":"打开供水", PalacePipeAction.DrainStopper => Pipe.DrainOpen?"塞住排水口":"打开排水口",
            PalacePipeAction.Cover => Pipe.CoverOpen?"关闭检修盖":"打开检修盖", PalacePipeAction.Clear=>"疏通（需关水、疏通器）",
            PalacePipeAction.Handle=>"修冲水把手（扳手）", PalacePipeAction.Filter=>"清理滤网", PalacePipeAction.Float=>"调整浮球", PalacePipeAction.Inlet=>"修接头（需关水、扳手）", _=>"修调节器（需关水、扳手）" };
        public override bool Perform(InteractionContext c)
        {
            if (!CanInteract(c) || !CanWork(c.Player)) return false;
            if(Action==PalacePipeAction.Inspect){UI.PalaceToiletDetails.Show(Pipe.Toilet,c.Player);return true;}
            if(c.Online)return c.Requests!=null && c.Requests.RequestInteract(this);
            return Pipe.Begin(this,c);
        }
        public void Complete()
        {
            switch(Action) {
                case PalacePipeAction.Valve:Pipe.ValveOpen=!Pipe.ValveOpen;break;
                case PalacePipeAction.DrainStopper:Pipe.DrainOpen=!Pipe.DrainOpen;break;
                case PalacePipeAction.Cover:
                    Pipe.CoverOpen=!Pipe.CoverOpen;
                    if(Pipe.CoverOpen) Pipe.ReleaseCoverWater();break;
                case PalacePipeAction.Filter:Pipe.ClearLocalLoad();break;
                case PalacePipeAction.Handle:Repair(Pipe.HandleRepair);break;
                case PalacePipeAction.Clear:Pipe.ClearLocalLoad();Repair(Pipe.DrainRepair);break;
                case PalacePipeAction.Float:Repair(Pipe.FloatRepair);break;
                case PalacePipeAction.Inlet:Repair(Pipe.InletRepair);break;
                case PalacePipeAction.Regulator:Repair(Pipe.RegulatorRepair);break;
            }
        }
        private static void Repair(RepairPoint point) { if(point!=null)point.CompleteFromPipe(); }
        private void LateUpdate()
        {
            if(Lever==null)return;
            float progress=Pipe.Progress;
            Lever.localRotation=Quaternion.Euler(progress>0?Mathf.Sin(Time.time*14)*25:0,0,Pipe.CoverOpen?65:0);
        }
    }
}
