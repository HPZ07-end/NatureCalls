using System.Collections.Generic;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Facility
{
    public sealed class PipeControl : InteractableComponent, IInteractableProvider
    {
        public PipeNode Pipe;
        public PipeAction Action;
        public float Duration=1;
        public bool Internal, NeedsCover;
        public Collider Shape;
        public Transform Lever;
        internal Transform ContactSurface { get; private set; }
        private void Start()
        {
            if (!Map.MapRules.Current.Palace || !Pipe || !Shape) return;
            if (Pipe.Level < 2 && Pipe.InteractionSurface && Action is PipeAction.Valve or PipeAction.Regulator)
            {
                // E isolates this riser. F with a wrench uses the same riser's regulator.
                ContactSurface = Pipe.InteractionSurface;
                var top = ContactSurface.position;
                top.y = transform.position.y;
                transform.position = top;
            }
            if (Pipe.Sink && Action is PipeAction.Valve or PipeAction.Inlet)
            {
                // Seat the two existing triggers against the pedestal, keeping their heights distinct.
                foreach (var part in Pipe.Sink.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!part.sharedMaterial || part.sharedMaterial.name != "Porcelain") continue;
                    ContactSurface = part.transform;
                    transform.position = part.bounds.ClosestPoint(transform.position);
                    break;
                }
            }
            if (Action == PipeAction.Handle && Pipe.Toilet)
            {
                foreach (var button in FindObjectsByType<ToiletFlushButton>(FindObjectsSortMode.None))
                    if (button.Toilet == Pipe.Toilet)
                    {
                        ContactSurface = button.transform;
                        transform.position = button.AimPoint;
                        if (Pipe.HandleRepair) Pipe.HandleRepair.BindHandle(button);
                        break;
                    }
            }
            if (Action != PipeAction.Float || !Pipe.Parent) return;
            // Both routes adjust the same float. Keep the triggers on their own side
            // of the floor, on the existing riser and the duct lining below it.
            if (Internal)
            {
                float best = .5f;
                Vector3 contact = transform.position;
                foreach (var wall in Pipe.transform.parent.GetComponentsInChildren<BoxCollider>())
                {
                    if (wall.name != "检修侧墙" || !wall.enabled) continue;
                    var point = wall.ClosestPoint(transform.position);
                    float distance = Vector3.Distance(point, transform.position);
                    if (distance >= best) continue;
                    best = distance;
                    ContactSurface = wall.transform;
                    contact = point;
                }
                transform.position = contact;
            }
            else if (Pipe.Parent.InteractionSurface)
            {
                ContactSurface = Pipe.Parent.InteractionSurface;
                var at = ContactSurface.position;
                at.y = transform.position.y;
                transform.position = at;
            }
        }
        public override int Priority => 120;
        public override bool Owns(Transform hit) => base.Owns(hit) || (Action switch
        {
            PipeAction.Float => false, // neither the entire wall nor the distant toilet
            PipeAction.Handle => ContactSurface && hit.IsChildOf(ContactSurface),
            PipeAction.Inlet or PipeAction.Valve or PipeAction.Regulator when ContactSurface => false,
            _ => Pipe.InteractionSurface && hit.IsChildOf(Pipe.InteractionSurface)
        });
        public IEnumerable<IInteractable> Interactables { get { yield return this; } }
        public override Vector3 AimPoint => Shape != null ? Shape.bounds.center : transform.position;
        private bool Reach(Movement p) => p!=null && Shape!=null && Vector3.Distance(p.ViewOrigin, Shape.ClosestPoint(p.ViewOrigin))<=1.5f &&
            AimPoint.y-p.transform.position.y<=p.Profile.ReachHeight && (!Internal || p.Profile.ReachHeight<1.8f) && Visible(p);
        private bool Visible(Movement p)
        {
            var delta=AimPoint-p.ViewOrigin;
            foreach(var hit in Physics.RaycastAll(p.ViewOrigin,delta.normalized,delta.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                if(!hit.transform.IsChildOf(p.transform) && !hit.transform.IsChildOf(transform) && hit.transform != ContactSurface && !(Pipe.InteractionSurface!=null && hit.transform.IsChildOf(Pipe.InteractionSurface)))return false;
            return true;
        }
        public bool CanWork(Movement p)
        {
            if (!Reach(p) || p.Immobile || p.GaitFalling || p.IsTraversing || p.GetComponent<Posture>()?.IsResting==true ||
                p.GetComponent<PlayerNeeds>()?.Toileting==true || p.GetComponent<PlayerNeeds>()?.Vomiting==true) return false;
            var held=Item.FindCarriedBy(p);
            return Action switch {
                PipeAction.Handle => held is Wrench && Pipe.HandleFault,
                PipeAction.Inlet => held is Wrench && !Pipe.Supplied && Pipe.InletFault,
                PipeAction.Regulator => held is Wrench && !Pipe.Supplied && Pipe.RegulatorRepair!=null && Pipe.RegulatorRepair.State!=RepairState.Normal,
                PipeAction.Float => Pipe.FloatFault && (Internal || held is Wrench),
                _ => true };
        }
        public override bool CanInteract(InteractionContext c)
        {
            if (c.Busy || !Reach(c.Player)) return false;
            if (!Pipe.Toilet) return true;
            if (Item.FindCarriedBy(c.Player) is PaperRoll) return false;
            // The duct cannot keep the remote toilet's inspection panel open.
            if (Action == PipeAction.Float) return Pipe.FloatFault;
            if (Action == PipeAction.Handle && !Pipe.HandleFault) return false;
            return Action == PipeAction.Inspect || !c.Player.Controlled ||
                Map.Match.Mode == Map.MatchMode.Networked && !c.Online || UI.ToiletDetails.IsSelected(Pipe.Toilet,c.Player);
        }
        public override string Prompt(InteractionContext c) => Pipe.Toilet!=null ? ActionLabel() : Pipe.Progress>0 ? $"维修中 {Pipe.Progress:P0}" :
            $"{ActionLabel()} · {Pipe.Diagnosis} · 存水 {Pipe.Water.Volume:0.0} L";
        public string MenuLabel=>ActionLabel();
        private string ActionLabel() => Action switch { PipeAction.Inspect=>"查看马桶状态", PipeAction.Valve => Pipe.ValveOpen?"关闭供水":"打开供水",
            PipeAction.Handle=>"修冲水把手（扳手）", PipeAction.Float=>"调整浮球", PipeAction.Inlet=>"修接头（需关水、扳手）", _=>"修调节器（需关水、扳手）" };
        public override bool Perform(InteractionContext c)
        {
            if (!CanInteract(c) || !CanWork(c.Player)) return false;
            if(Action==PipeAction.Inspect){UI.ToiletDetails.Show(Pipe.Toilet,c.Player);return true;}
            if(c.Online)return c.Requests!=null && c.Requests.RequestInteract(this);
            return Pipe.Begin(this,c);
        }
        public void Complete()
        {
            switch(Action) {
                case PipeAction.Valve:Pipe.ValveOpen=!Pipe.ValveOpen;break;
                case PipeAction.Handle:Repair(Pipe.HandleRepair);break;
                case PipeAction.Float:Repair(Pipe.FloatRepair);break;
                case PipeAction.Inlet:Repair(Pipe.InletRepair);break;
                case PipeAction.Regulator:Repair(Pipe.RegulatorRepair);break;
            }
        }
        private static void Repair(RepairPoint point) { if(point!=null)point.CompleteFromPipe(); }
        private void LateUpdate()
        {
            if(Lever==null)return;
            float progress=Pipe.Progress;
            Lever.localRotation=Quaternion.Euler(progress>0?Mathf.Sin(Time.time*14)*25:0,0,0);
        }
    }
}
