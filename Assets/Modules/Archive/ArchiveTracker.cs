using System;
using System.Collections.Generic;
using System.Linq;
using NatureCalls.Core;
using NatureCalls.Map;
using NatureCalls.Network;
using NatureCalls.Player;
using NatureCalls.Facility;
using NatureCalls.Tasks;
using UnityEngine;

namespace NatureCalls.Archive
{
    public sealed class ArchiveTracker : MonoBehaviour
    {
        internal static ArchiveTracker Current;
        readonly Queue<ArchiveEntry> waiting=new();
        readonly HashSet<string> ranks=new(), tasks=new();
        readonly List<string> fresh=new();
        internal string Discoveries => string.Join(" · ",fresh);
        Playground world;
        Journey run;
        Movement local;
        bool maneuver, online, dirty, danger, low, down, leak, storm, impact, spray, sheltered;
        float saveAt, toastAt;
        ArchiveEntry toast;
        int chapter;
        string map;
        int toastCount, toastTotal;
        static ArchiveProgress Data=>ArchiveSaveService.Data;

        void Awake()
        {
            world=GetComponent<Playground>();
            map=gameObject.scene.name;
            chapter=map=="Palace"?1:map=="Prison"?2:3;
            Current=this;
        }
        internal static string Key(Item item)
        {
            if(!item) return "";
            if(item is PalaceItem royal) return royal.Spec?.model ?? "";
            if(item is PalaceTaskTool tool) return ArchiveCatalog.Tool(tool.ToolId);
            if(item is PlaceableItem && item.name=="Cookware") return "tool.pot";
            if(item is PlaceableItem && item.name=="Service" && PalaceTaskManager.Current?.LocalAssignment is { } assignment)
            {
                foreach(var task in assignment.Tasks)
                    foreach(string id in new[]{"crockery","tableware_set"})
                        if(PalaceTaskManager.Current.Supply(task.TaskId,id)==item) return ArchiveCatalog.Tool(id);
            }
            if(item.name=="Steel plate") return "plate";
            if(item.name=="Hammer") return "hammer";
            return item.GetType().Name;
        }
        // Authority-only successes travel over the player's reliable owner channel.
        internal static void Report(Movement actor,string id,float value=0)
        {
            if(TutorialJourney.Playing){TutorialDirector.Result(actor,id);return;}
            if(!actor || !Current) return;
            if(actor.TryGetComponent<ItemSync>(out var sync) && sync.IsSpawned)
            {
                if(sync.IsServer) sync.SendArchive(id,value);
                return;
            }
            if(actor==Current.world.OfflinePlayer) Local(actor,id,value);
        }
        internal static void Local(Movement actor,string id,float value=0)
        {
            var t=Current;
            if(!t || !actor || string.IsNullOrEmpty(id)) return;
            var room=LobbyRoom.Current;
            if(room && room.IsSpawned)
            {
                if(!actor.TryGetComponent<ItemSync>(out var sync) || !sync.IsOwner || !sync.IsSpawned) return;
            }
            else if(actor!=t.world.OfflinePlayer) return;
            t.Begin(actor);
            if(t.local==actor && t.run.finishes==0) t.Record(id,value);
        }
        void Begin(Movement actor)
        {
            if(run!=null) return;
            local=actor;
            online=LobbyRoom.Current && LobbyRoom.Current.IsSpawned;
            run=new Journey{map=map,online=online,starts=1,date=DateTime.Now.ToString("yyyy-MM-dd HH:mm")};
            Data.Start(run);
            Note("开始");
        }
        void Note(string text)
        {
            if(run.notes.Count>=120) run.notes.RemoveAt(1);
            run.notes.Add($"{(int)run.seconds/60:00}:{(int)run.seconds%60:00}   {text}");
            dirty=true;
        }
        void Medal(int n)
        {
            string id="medal"+n;
            if(Data.Get(id)==null) Unlock(id,true);
        }
        void Unlock(string id,bool used)
        {
            var e=ArchiveCatalog.Find(id);
            if(e==null || !e.collectible) return;
            dirty=true;
            if(!Data.Grant(id,used)) return;
            fresh.Add(e.title);
            if(!Data.mute) waiting.Enqueue(e);
        }
        void Record(string id,float value)
        {
            if(id.StartsWith("+")) { Unlock(id.Substring(1),false); return; }
            if(id.StartsWith("!")) { Note(id.Substring(1)); return; }
            if(id.StartsWith("rank:"))
            {
                string rank=id.Substring(5);
                if(run.lastRank==rank) return;
                if(!string.IsNullOrEmpty(run.lastRank)) run.swaps++;
                run.lastRank=rank;
                ranks.Add(rank);
                Unlock(rank,false);
                Note("刑级 · "+ArchiveCatalog.Find(rank)?.title);
                if(ranks.Count==3) Medal(6);
                return;
            }
            if(id.StartsWith("task:"))
            {
                string task=id.Substring(5);
                if(!tasks.Add(task) || ArchiveCatalog.Find(task)==null) return;
                Unlock(task,true);
                Note("完成 "+task);
                if(tasks.Count==5) Medal(2);
                return;
            }
            if(id=="area"){ run.removed+=value; dirty=true; return; }
            if(id=="turtleClean"){ Medal(4); return; }
            if(id=="spray"){ Medal(1); Note("欠差喷射"); return; }
            if(id=="Stamp" && online) Medal(3);
            if(id=="lock"){run.locks++;Medal(5);}
            if(id=="pit") run.seats++;
            if(id=="squeeze") Note("挤人入座");
            if(id=="seize"){ Unlock("Mop",false); Note("夺得拖把"); }
            if(id=="labor" && ++run.labor==2) Medal(7);
            if(id=="SpaceAED") run.rescued++;
            if(id=="hammer") run.repaired++;
            if(id=="oxygen"){run.oxygen+=value;Medal(8);}
            if(id=="SpaceVacuum" || id=="SpaceBrush")
            {
                run.removed+=value;
                if(++run.cleaned==5) Medal(9);
            }
            if(!string.IsNullOrEmpty(run.lastRank) && id is "labor" or "rope" or "dig" or "ChamberPot" or "seize" or "squeeze")
                Unlock(run.lastRank,true);
            Unlock(id,true);
            var e=ArchiveCatalog.Find(id);
            if(e!=null && id!="SpaceVacuum" && id!="SpaceBrush") Note(e.title);
        }
        void Update()
        {
            var room=LobbyRoom.Current;
            if(RuntimeMode.Dedicated) return;
            if(run==null)
            {
                var actor=world.OfflinePlayer;
                if(room && room.IsSpawned)
                {
                    if(room.Phase.Value!=LobbyPhase.InGame || room.RoundRemaining<=0) return;
                    actor=world.Camera?.Target;
                }
                if(!actor || (!room && !world.SpacePractice && !Match.IsPlaying &&
                    !(Prison.Current && Prison.Current.Day.Running) && Match.Mode==MatchMode.None)) return;
                Begin(actor);
            }
            if(run.finishes==0 && local)
            {
                run.seconds+=Time.deltaTime;
                danger=false;
                if(chapter==1 && local.TryGetComponent<Spray>(out var s))
                {
                    danger=s.Seconds>0 && s.Remaining>0 || s.Build>0;
                    Edge(ref spray,s.Remaining>0,"spray");
                }
                if(chapter==2 && Prison.Current)
                {
                    var day=Prison.Current.Day;
                    danger=day.CheckIn>=0 && day.CheckIn<6 || day.Now.Checked && Mathf.Abs(day.Elapsed-day.Now.Check)<3;
                }
                var practice=chapter==3 && !online?world.GetComponent<SpacePracticeRound>():null;
                var net=Facilities.Current;
                if(chapter==3)
                {
                    bool radiation=online ? net && net.CurrentHazard==Facilities.Hazard.Radiation :
                        practice && practice.Radiation!=SpacePracticeRound.RadiationStage.Idle;
                    bool meteor=online ? net && net.CurrentHazard==Facilities.Hazard.Meteor && !net.Warning :
                        practice && practice.Meteor==SpacePracticeRound.MeteorStage.Impact;
                    Edge(ref sheltered,online ? net && SpacePracticeRound.IsSheltered(local,net.ShelterDoor) :
                        practice && practice.IsSheltered(local),"shelter");
                    bool burning=online ? net && net.HasSpacePower && SpaceManeuver.At(room.RoundRemaining).Active :
                        practice && SpaceManeuver.At(practice.Remaining).Active;
                    Edge(ref maneuver,burning,"spaceBurn");
                    Edge(ref storm,radiation,"radiation");
                    Edge(ref impact,meteor,"meteor");
                    Edge(ref leak,online ? net && net.LeakingWall : practice && practice.LeakCount>0,"leak");
                    Edge(ref low,online ? net && net.SpaceAir<20 : practice && practice.Air<20,"!空气不足 20%");
                    Edge(ref down,local.TryGetComponent<SpacePracticeNeeds>(out var needs) && needs.Incapacitated,"!本人失去行动能力");
                    danger=radiation || meteor || low || down || (online ? net && net.Warning : practice && practice.Meteor!=SpacePracticeRound.MeteorStage.Idle);
                }
                if(online && room && room.Results.Count>0)
                {
                    for(int i=0;i<room.Results.Count;i++)
                    {
                        var row=room.Results[i];
                        if(row.Author.Id!=room.LocalClientId) continue;
                        int place=1;
                        foreach(var other in room.Results) if(other.Tiles<row.Tiles) place++;
                        if(chapter==3 && (!net || !net.Result.Ended)) break;
                        Finish(row.Tiles*(chapter==3?Standings.SpaceAreaUnit:Footprint.TileArea),place,
                            chapter==3?net.Result:default,room.Results.Count>1);
                        break;
                    }
                }
                else if(!online && chapter==3 && practice && practice.Result.Ended) Finish(practice.FinalArea,0,practice.Result,false);
                else if(!online && chapter!=3 && Match.Frozen)
                {
                    var rows=new List<Standing>{new Standing{Author=StoolOutput.AuthorOf(local)}};
                    Finish(Standings.Calculate(world.Messes,rows)[0].Tiles*Footprint.TileArea,0,default,false);
                }
            }
            if(Time.unscaledTime>saveAt)
            {
                if(dirty || run.finishes==0) ArchiveSaveService.Save();
                dirty=false; saveAt=Time.unscaledTime+10;
            }
            if(danger) { toastAt+=Time.unscaledDeltaTime; return; }
            if(toast!=null && Time.unscaledTime-toastAt>2.2f) toast=null;
            if(toast==null && waiting.Count>0){toast=waiting.Dequeue();toastAt=Time.unscaledTime;
                var collection=ArchiveCatalog.All.Where(e=>e.chapter==toast.chapter && e.Section==toast.Section && e.collectible);
                toastTotal=collection.Count();toastCount=collection.Count(e=>Data.Get(e.id)!=null);}
        }
        void Edge(ref bool previous,bool now,string id)
        {
            if(now && !previous) Record(id,0);
            previous=now;
        }
        void Finish(double area,int place,SpaceResult space,bool multiplayer)
        {
            run.finishes=1;run.area=area;run.place=place;
            run.result=chapter==3?space.Reason:chapter==2?"熄灯":"钟止";
            if(space.Outcome==SpaceOutcome.Survived)
            {
                if(!down) run.survived++;
                if(multiplayer && run.rescued>0) Medal(10);
            }
            if(multiplayer && place==1) run.wins++;
            if(online && area==0) Medal(0);
            var all=new[]{"Palace","Prison","SpaceMapV2Prototype"}.Select(m=>Data.Sum(m,true)).ToArray();
            if(all.All(x=>x.wins>0)) Medal(11);
            if(all.All(x=>x.area==0)) Medal(12);
            Note(run.result+" · "+run.Best+(place>0?" · 第 "+place+" 名":"")+(chapter==2?" · "+run.Verdict:""));
            ArchiveSaveService.Save();
        }
        void OnGUI()
        {
            if(run==null || danger || Data.mute || run.finishes>0 || toast==null) return;
            float t=Time.unscaledTime-toastAt;
            float a=Mathf.Clamp01(Mathf.Min(t/.45f,(2.2f-t)/.25f));
            float k=Screen.height/900f;
            var r=new Rect(Screen.width-340*k,Screen.height*.81f+(1-a)*12,300*k,70*k);
            var old=GUI.color;
            GUI.color=new Color(.08f,.09f,.12f,.88f*a);
            GUI.DrawTexture(r,Texture2D.whiteTexture);
            GUI.color=new Color(1,1,1,a);
            var style=new GUIStyle(GUI.skin.label){font=UI.HandwritingFont.Shared,fontSize=(int)(20*k),alignment=TextAnchor.MiddleCenter};
            style.normal.textColor=ArchiveController.Accent(chapter);
            GUI.Label(r,toast.Section+"  /  "+toast.State(Data.Get(toast.id))+"\n"+toast.title+"    "+toastCount+" / "+toastTotal,style);
            GUI.color=old;
        }
        void OnApplicationPause(bool pause){ if(pause && run!=null) ArchiveSaveService.Save(); }
        void OnDestroy()
        {
            if(Current==this) Current=null;
            if(run!=null) ArchiveSaveService.Save();
        }
    }
}
