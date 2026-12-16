using System.Linq;
using NatureCalls.Core;
using NatureCalls.Facility;
using NatureCalls.Network;
using NatureCalls.Player;
using UnityEngine;

namespace NatureCalls.Map
{
    public sealed partial class Prison
    {
        bool CanAct(Cell c) => c != null && c.Player && State.Result == Escape.Playing && !c.Escaped &&
            !c.Player.GetComponent<Gait>().Falling && !c.Player.Immobile &&
            !c.Player.GetComponent<Posture>().IsResting &&
            c.Player.GetComponent<PlayerNeeds>() is { Toileting: false, Vomiting: false };

        float Range(Cell c, Component target) => Distance(c.Player.transform.position, target.transform.position);
        bool Facing(Cell c, Component target)
        {
            var t = c.Player.transform;
            var d = Vector3.ProjectOnPlane(target.transform.position - t.position, Vector3.up);
            return d.magnitude <= Config.Reach && (d.magnitude < .35f || Vector3.Dot(t.forward,d.normalized) > .5f);
        }
        Mess Nearest(Cell c, bool rubble) => world.Messes.Where(m => m && !m.Dry && (m.Kind == MessKind.Rubble) == rubble && Facing(c,m))
            .OrderBy(m => Range(c,m)).FirstOrDefault();

        public void Request(Movement player, bool interact, bool hold, bool? ground = null)
        {
            var c = Find(player);
            if (!authority || !CanAct(c)) return;
            c.HeldUntil = hold ? Time.time + .3f : 0;
            if (!interact) return;
            var toilet = toilets.FirstOrDefault(t => Facing(c,t));
            if (Driving(player))
            {
                if ((toilet && !cells.Any(x => x.Toilet == toilet)) || drains.Any(d => Facing(c,d))) State.Dirt = 0;
                else { driver = -1; c.Work = 0; }
                return;
            }
            if (driver < 0 && Facing(c,cart) && !Item.FindCarriedBy(player))
            {
                driver = Slot(player);
                c.Work = 0;
                return;
            }
            if (toilet && c.Pocket.Count > 0 && !toilet.IsOccupied)
            {
                if (toilet.Flush(.2f))
                {
                    c.Pocket.Drop(false,false);
                    Load(toilet,Config.StoneLoad);
                }
                return;
            }
            var wall = cells.FirstOrDefault(x => Facing(c,x.Poster));
            if (wall != null && !(ground ?? player.Pitch >= 25))
            {
                wall.Exposed = !wall.Exposed;
                wall.Poster.gameObject.SetActive(!wall.Exposed);
                return;
            }
            var stone = Nearest(c,true);
            if (stone && c.Pocket.Take(c.Body.Capacity)) { Remove(stone); return; }
            if (!c.Spoon && cells.Any(x => Facing(c,x.Mattress))) { c.Spoon = true; return; }
            if (toilet && !toilet.IsOccupied) toilet.Flush(.55f);
        }

        public void Load(Toilet toilet, float amount)
        {
            if (!authority) return;
            toilet.Plumbing.AddWaste(amount,true);
            toilet.Water.Load = toilet.Plumbing.Water.Load;
            if (toilet.Water.Blocked && !toilet.IsBackflow) toilet.Backflow();
        }

        void Work(Cell c, float seconds)
        {
            var player = c.Player;
            bool mop = Driving(player);
            ProgressPoint point = null;
            if (!mop && c.Spoon)
            {
                if (!Main.Open && Facing(c,Main)) point = Main;
                else point = cells.FirstOrDefault(x => x.Exposed && !x.Wall.Open && Facing(c,x.Wall))?.Wall;
            }
            Component target = point ? point : Nearest(c,false);
            if (target != c.Target) { c.Target = target; c.Work = 0; }
            if (!target) return;
            c.Work += seconds;
            float duration = point ? Config.Hit / c.Body.Dig : mop ? Config.Mop : Config.Brush;
            if (target is Mess deposit && deposit.Portion.Present)
                duration = deposit.CleaningSeconds * (mop ? 1f : Config.Brush / Config.Mop);
            if (c.Work + .00001f < duration) return;
            c.Work = Mathf.Max(0,c.Work-duration);
            if (point)
            {
                var pos = point.transform.position + point.transform.forward*.55f;
                pos.y = 0;
                if (point.Progress.Strike(point.Limit, point == Main ? 0 : Config.RubbleEvery))
                    world.AddMess(MessKind.Rubble,pos);
                if (point.Open)
                {
                    point.Refresh();
                    if (point == Main) world.AddMess(MessKind.Backflow,pos);
                }
            }
            else if (State.Clean(mop)) world.FinishCleaning((Mess)target, player);
            else world.AddMess(MessKind.LooseStool,target.transform.position - Vector3.up*.11f);
        }
        void Remove(Mess m)
        {
            if (Facilities.Current) Facilities.Current.RemoveMess(m.Index);
            else world.RemoveMess(m.Index);
        }
        void Kick(Cell c, Vector3 pos, Vector3 delta)
        {
            // Removing a mess clears its indexed slot, including during synchronous NGO callbacks.
            for (int i=world.Messes.Count-1;i>=0;i--)
            {
                var m = world.Messes[i];
                if (!m || m.Dry || m.Kind is not (MessKind.Rubble or MessKind.Dropping or MessKind.Accident or MessKind.LooseStool)) continue;
                var d = Vector3.ProjectOnPlane(m.transform.position-pos,Vector3.up);
                if (d.magnitude > .4f || Vector3.Dot(d,delta) <= 0) continue;
                var direction = d.normalized;
                if (Physics.Raycast(m.transform.position,direction,Config.Kick,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                var next = m.transform.position + direction*Config.Kick - Vector3.up*.11f;
                var drain = drains.FirstOrDefault(x => Distance(next,x.transform.position)<Config.DrainRadius && !x.Pipe.HasDownstreamBlock);
                if (drain)
                {
                    drain.Pipe.AddWaste(m.Kind == MessKind.Rubble ? Config.StoneLoad : Config.StoolLoad*c.Body.Load,true);
                    Remove(m);
                }
                else if (Facilities.Current)
                {
                    var list = Facilities.Current.SharedMesses;
                    var state = list[m.Index];
                    state.Position = next;
                    list[m.Index] = state;
                }
                else world.ShowMess(m.Index,m.Kind,next,m.ToiletIndex,m.SaboteurSource,m.Portion,m.DroppedAt);
            }
        }
    }
}
